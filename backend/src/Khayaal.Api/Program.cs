using System.Diagnostics;
using System.Text.Json.Serialization;
using Khayaal.Api.Endpoints;
using Khayaal.Api.Http;
using Khayaal.Application;
using Khayaal.Infrastructure;
using Khayaal.Infrastructure.Identity;
using Khayaal.Infrastructure.Persistence;
using Khayaal.Infrastructure.Storage;
using Microsoft.AspNetCore.Antiforgery;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
var development = builder.Environment.IsDevelopment();
var logFolder = Path.GetFullPath(config["Logs:Folder"] ?? "logs", builder.Environment.ContentRootPath);
var storageFolder = Path.GetFullPath(config["FileStorage:RootPath"] is { Length: > 0 } root ? root : "App_Data", builder.Environment.ContentRootPath);

builder.Services.AddSerilog((_, log) =>
{
    log.MinimumLevel.Information()
        .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
        .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
        // It warns on every sign-in token that caching is off, which is what we want.
        .MinimumLevel.Override("Microsoft.AspNetCore.Antiforgery", LogEventLevel.Error)
        // The exception handler and the request log already cover these.
        .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Update", LogEventLevel.Fatal)
        .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Fatal)
        .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Model.Validation", LogEventLevel.Error)
        .Enrich.FromLogContext()
        .WriteTo.File(new RenderedCompactJsonFormatter(), Path.Combine(logFolder, "khayaal-.json"), rollingInterval: RollingInterval.Day, shared: true,
            fileSizeLimitBytes: config.GetValue("Logs:MaxFileMegabytes", 50) * 1024L * 1024, rollOnFileSizeLimit: true,
            retainedFileCountLimit: null, retainedFileTimeLimit: TimeSpan.FromDays(config.GetValue("Logs:RetainedDays", 30)));
    if (development) log.WriteTo.Console();
}, preserveStaticLogger: true);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(config.GetConnectionString("Khayaal") is { Length: > 0 } cs ? cs
    : throw new InvalidOperationException("Set ConnectionStrings:Khayaal."), logFolder, storageFolder, config.GetRequiredSection("Mail"), development);
builder.Services.AddCookieAuth(development);
builder.Services.AddAntiforgery(o =>
{
    o.HeaderName = "X-XSRF-TOKEN";
    o.Cookie.Name = "khayaal.csrf";
    o.Cookie.SameSite = SameSiteMode.Strict;
});
builder.Services.AddRateLimits(config);
builder.Services.AddRequestTimeouts();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = c =>
{
    var trace = Activity.Current?.TraceId.ToHexString();
    c.ProblemDetails.Extensions["traceId"] = trace;
    // Short enough to read aloud; searching it on the Logs page finds the full trace ID.
    c.ProblemDetails.Extensions["errorId"] = trace?[..8].ToUpperInvariant();
    c.ProblemDetails.Extensions.TryAdd("code", $"http.{c.ProblemDetails.Status}");
});

var app = builder.Build();

app.UseSerilogRequestLogging(o =>
{
    o.Logger = app.Services.GetRequiredService<Serilog.ILogger>();
    o.GetLevel = (http, elapsed, error) => error is not null || http.Response.StatusCode >= 500 ? LogEventLevel.Error : elapsed > 1000 ? LogEventLevel.Warning : LogEventLevel.Information;
    o.EnrichDiagnosticContext = (diagnostics, http) =>
    {
        diagnostics.Set("User", http.RequestServices.GetRequiredService<ICurrentUser>().Name);
        diagnostics.Set("Ip", http.Connection.RemoteIpAddress?.ToString());
    };
});
app.UseExceptionHandler(new ExceptionHandlerOptions { StatusCodeSelector = e => e switch { BadHttpRequestException b => b.StatusCode, OperationCanceledException => 499, _ => 500 } });
app.UseStatusCodePages();
if (!development) { app.UseHsts(); app.UseHttpsRedirection(); }

app.Use(async (http, next) =>
{
    var headers = http.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers["Referrer-Policy"] = "same-origin";
    headers.ContentSecurityPolicy = "default-src 'self'; img-src 'self' data: blob:; style-src 'self' 'unsafe-inline'; object-src 'none'; base-uri 'self'; frame-ancestors 'none'";
    if (http.Request.Path.StartsWithSegments("/api")) headers.CacheControl = "no-store";
    await next();
});

// The page and service worker must always be fresh; files with a hash in their name never change.
var staticFiles = new StaticFileOptions
{
    OnPrepareResponse = c => c.Context.Response.Headers.CacheControl =
        System.Text.RegularExpressions.Regex.IsMatch(c.File.Name, "-[A-Z0-9]{8}\\.") ? "public, max-age=31536000, immutable" : "no-cache",
};
app.UseStaticFiles(staticFiles);
app.UseRouting();
app.UseRequestTimeouts();
app.UseAuthentication();
app.Use(async (http, next) =>
{
    using (Serilog.Context.LogContext.PushProperty("User", http.RequestServices.GetRequiredService<ICurrentUser>().Name)) await next();
});
app.UseRateLimiter();
app.UseAuthorization();
app.Use(async (http, next) =>
{
    if (http.Request.Path.StartsWithSegments("/api") && !HttpMethods.IsGet(http.Request.Method) && !HttpMethods.IsHead(http.Request.Method)
        && !await http.RequestServices.GetRequiredService<IAntiforgery>().IsRequestValidAsync(http))
    {
        await Results.Problem(statusCode: 400, title: "auth.csrf", extensions: new Dictionary<string, object?> { ["code"] = "auth.csrf" }).ExecuteAsync(http);
        return;
    }
    await next();
});

var api = app.MapGroup("/api").AddEndpointFilter<ValidationFilter>().AddEndpointFilter<DeletedListFilter>();
api.MapAccount();
api.MapCatalog();
api.MapSales();
api.MapAdmin();
api.MapExports();
api.MapFallback("{**path}", () => Results.Problem(statusCode: 404)).AllowAnonymous();
app.MapHealthChecks("/health").AllowAnonymous();
if (development) app.MapOpenApi().AllowAnonymous();
app.MapFallbackToFile("index.html", staticFiles).AllowAnonymous();

app.Services.GetRequiredService<StorageRoot>().Prepare();
await using (var scope = app.Services.CreateAsyncScope())
    await scope.ServiceProvider.GetRequiredService<Seeder>().RunAsync(samples: development);

await app.RunAsync();

public partial class Program;

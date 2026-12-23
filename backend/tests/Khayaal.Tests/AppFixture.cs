using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Khayaal.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Khayaal.Tests;

public sealed class TestClock : TimeProvider
{
    public TimeSpan Offset { get; set; }
    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Offset;
}

/// <summary>The real API on its own real SQL Server database, which is dropped afterwards. Each test class gets one.</summary>
public class AppFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = Seeder.SamplePassword;
    private readonly string _name = $"Khayaal_Test_{Guid.NewGuid():N}";
    public TestClock Clock { get; } = new();
    public string LogFolder => Path.Combine(Path.GetTempPath(), _name);
    public string StorageFolder => Path.Combine(Path.GetTempPath(), _name + "_files");
    protected virtual int SignInsPerMinute => 10_000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Khayaal", $"Server=(localdb)\\MSSQLLocalDB;Database={_name};Trusted_Connection=True;TrustServerCertificate=True");
        builder.UseSetting("Logs:Folder", LogFolder);
        builder.UseSetting("FileStorage:RootPath", StorageFolder);
        builder.UseSetting("RateLimits:SignInsPerMinute", $"{SignInsPerMinute}");
        builder.UseSetting("RateLimits:EmailsPerMinute", $"{SignInsPerMinute}");
        builder.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(Clock));
    }

    public ValueTask InitializeAsync()
    {
        _ = Services;
        return ValueTask.CompletedTask;
    }

    public override async ValueTask DisposeAsync()
    {
        await Db(db => db.Database.EnsureDeletedAsync());
        await base.DisposeAsync();
        // Windows may hold a just-closed file for a moment.
        foreach (var folder in new[] { LogFolder, StorageFolder })
            for (var attempt = 1; Directory.Exists(folder); attempt++)
            {
                try { Directory.Delete(folder, true); }
                catch (IOException) when (attempt < 20) { await Task.Delay(100); }
            }
        GC.SuppressFinalize(this);
    }

    public async Task<T> Db<T>(Func<AppDbContext, Task<T>> read)
    {
        await using var scope = Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public async Task<Api> SignIn(string userName, string password = Password)
    {
        var api = new Api(CreateClient());
        await api.Get("auth/session");
        Assert.Equal(200, (await api.Post("auth/login", new { userName, password })).Status);
        return api;
    }

    public async Task<Api> Anonymous()
    {
        var api = new Api(CreateClient());
        await api.Get("auth/session");
        return api;
    }

    private static int _next;
    public static string Unique(string prefix) => $"{prefix} {Interlocked.Increment(ref _next)}";

    /// <summary>A new material with this much stock, and an item that uses <paramref name="needed"/> of it.</summary>
    public async Task<(int Material, int Item)> Sellable(Api manager, decimal stock, decimal needed, decimal price = 10)
    {
        var material = (await manager.Post("materials", new { name = Unique("Material"), category = "Test", unit = "kg", lowStockThreshold = 0 })).Id;
        if (stock > 0) Assert.Equal(200, (await manager.Post($"materials/{material}/adjust", new { newQuantity = stock, reason = "count" })).Status);
        var item = (await manager.Post("menu", new { name = Unique("Item"), category = "Test", price })).Id;
        Assert.Equal(200, (await manager.Post("recipes", new { menuItemId = item, rawMaterialId = material, quantityNeeded = needed })).Status);
        return (material, item);
    }

    public Task<decimal> Stock(int material) => Db(db => db.RawMaterials.Where(m => m.Id == material).Select(m => m.Quantity).SingleAsync());
}

public sealed record Reply(int Status, JsonNode? Body, HttpResponseMessage Raw)
{
    public int Id => Status == 200 ? (int)(Body as JsonObject is { } saved ? saved["id"]! : Body!) : throw new InvalidOperationException($"{Status}: {Body}");
    public string? Code => (string?)Body?["code"];
    public JsonArray Items => (Body!["items"] ?? Body["page"]!["items"])!.AsArray();
}

/// <summary>A signed-in browser: keeps cookies and sends the antiforgery header.</summary>
public sealed class Api(HttpClient http)
{
    private string? _token;
    public HttpClient Http => http;

    public Task<Reply> Get(string path) => Send(HttpMethod.Get, path);
    public Task<Reply> Post(string path, object? body = null) => Send(HttpMethod.Post, path, body);
    public Task<Reply> Put(string path, object? body = null) => Send(HttpMethod.Put, path, body);
    public Task<Reply> Delete(string path) => Send(HttpMethod.Delete, path);

    public async Task<Reply> Send(HttpMethod method, string path, object? body = null, bool csrf = true)
    {
        using var request = new HttpRequestMessage(method, "/api/" + path);
        if (csrf && _token is not null) request.Headers.Add("X-XSRF-TOKEN", _token);
        if (body is not null) request.Content = body as HttpContent ?? JsonContent.Create(body);
        var response = await http.SendAsync(request);
        if (response.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.LastOrDefault(c => c.StartsWith("XSRF-TOKEN=")) is { } cookie)
            _token = Uri.UnescapeDataString(cookie.Split(';')[0]["XSRF-TOKEN=".Length..]);
        var text = response.Content.Headers.ContentType?.MediaType?.Contains("json") == true ? await response.Content.ReadAsStringAsync() : "";
        return new((int)response.StatusCode, text.Length > 0 ? JsonNode.Parse(text) : null, response);
    }

    public static object Order(Guid key, params (int Item, int Quantity)[] lines) =>
        new { idempotencyKey = key, lines = lines.Select(l => new { menuItemId = l.Item, quantity = l.Quantity }) };

    public Task<Reply> Sell(int item, int quantity, decimal total, Guid? key = null, bool overrideStock = false, string? approvalToken = null, decimal? cash = null) =>
        Post("bills", new { order = Order(key ?? Guid.NewGuid(), (item, quantity)), expectedTotal = total, paymentMethod = "Cash", cashReceived = cash, overrideStock, approvalToken });
}

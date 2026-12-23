using System.Threading.RateLimiting;

namespace Khayaal.Api.Http;

public static class RateLimits
{
    public const string SignIn = "sign-in", Emails = "emails", ClientLogs = "client-logs";

    public static IServiceCollection AddRateLimits(this IServiceCollection services, IConfiguration config) => services.AddRateLimiter(o =>
    {
        o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        o.AddPolicy(SignIn, http => PerMinute(http, config.GetValue("RateLimits:SignInsPerMinute", 20)));
        o.AddPolicy(Emails, http => PerMinute(http, config.GetValue("RateLimits:EmailsPerMinute", 5)));
        o.AddPolicy(ClientLogs, http => PerMinute(http, config.GetValue("RateLimits:ClientLogsPerMinute", 30)));
    });

    private static RateLimitPartition<string> PerMinute(HttpContext http, int limit) =>
        RateLimitPartition.GetFixedWindowLimiter(http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = TimeSpan.FromMinutes(1) });
}

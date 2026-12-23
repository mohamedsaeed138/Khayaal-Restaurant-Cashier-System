using Khayaal.Api.Http;
using Khayaal.Application;
using Khayaal.Application.Features;

namespace Khayaal.Api.Endpoints;

public sealed record ClientLog(string Message, string? Stack, string? Page, string? Version);

public static class AdminEndpoints
{
    public static void MapAdmin(this RouteGroupBuilder api)
    {
        api.MapGet("/settings", (SettingsService s, CancellationToken ct) => s.GetAsync(ct)).RequirePermission(Permissions.MenuView);
        api.MapPut("/settings", async (UpdateSettings r, SettingsService s, CancellationToken ct) => (await s.UpdateAsync(r, ct)).ToHttp()).RequirePermission(Permissions.SettingsManage);
        api.MapGet("/audit", ([AsParameters] AuditQuery q, AuditService s, CancellationToken ct) => s.ListAsync(q, ct)).RequirePermission(Permissions.AuditView);
        api.MapGet("/logs", ([AsParameters] LogQuery q, ILogReader s, CancellationToken ct) => s.ReadAsync(q, ct)).RequirePermission(Permissions.LogsView);

        api.MapPost("/logs/client", (ClientLog r, ILoggerFactory loggers) =>
        {
            static string? Cut(string? s, int max) => s is null || s.Length <= max ? s : s[..max];
            loggers.CreateLogger("Khayaal.Browser").LogError("Browser error: {BrowserMessage} on {Page}, version {AppVersion}. {BrowserStack}",
                Cut(r.Message, 500), Cut(r.Page, 200), Cut(r.Version, 50), Cut(r.Stack, 4000));
            return Results.NoContent();
        }).RequirePermission(Permissions.Account).RequireRateLimiting(RateLimits.ClientLogs).WithRequestTimeout(TimeSpan.FromSeconds(5));
    }
}

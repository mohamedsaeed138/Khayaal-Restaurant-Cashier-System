using System.Diagnostics;
using System.Globalization;
using System.Security.Claims;
using Khayaal.Application;
using Microsoft.AspNetCore.Http;

namespace Khayaal.Infrastructure.Identity;

public sealed class HttpCurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    private (int Id, string Name, string? Ip, string? Trace)? _acting;
    private ClaimsPrincipal? Principal => http.HttpContext?.User is { Identity.IsAuthenticated: true } p ? p : null;

    public int? Id => _acting?.Id ?? (int.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), CultureInfo.InvariantCulture, out var id) ? id : null);
    public string? Name => _acting?.Name ?? Principal?.FindFirstValue(AppClaims.FullName);
    public string? Role => Principal?.FindFirstValue(ClaimTypes.Role);
    public string? IpAddress => _acting?.Ip ?? http.HttpContext?.Connection.RemoteIpAddress?.ToString();
    public string? TraceId => _acting?.Trace ?? Activity.Current?.TraceId.ToHexString();
    public int? ApprovedById { get; set; }

    /// <summary>
    /// Records what follows as done by this person: the system account while seeding, or someone who proved who they are with a link from their email.
    /// It grants no permissions. Work that runs after the request passes where the request came from.
    /// </summary>
    public void ActAs(int id, string name, string? ip = null, string? traceId = null) => _acting = (id, name, ip, traceId);
}

public static class AppClaims
{
    public const string FullName = "full_name", MustChangePassword = "must_change_password", Stamp = "AspNet.Identity.SecurityStamp";
}

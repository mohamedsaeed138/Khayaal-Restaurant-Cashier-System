using System.Diagnostics;
using System.Globalization;
using System.Security.Claims;
using Khayaal.Application;
using Microsoft.AspNetCore.Http;

namespace Khayaal.Infrastructure.Identity;

public sealed class HttpCurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    private (int Id, string Name)? _system;
    private ClaimsPrincipal? Principal => http.HttpContext?.User is { Identity.IsAuthenticated: true } p ? p : null;

    public int? Id => int.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), CultureInfo.InvariantCulture, out var id) ? id : _system?.Id;
    public string? Name => Principal?.FindFirstValue(AppClaims.FullName) ?? _system?.Name;
    public string? Role => Principal?.FindFirstValue(ClaimTypes.Role);
    public string? IpAddress => http.HttpContext?.Connection.RemoteIpAddress?.ToString();
    public string? TraceId => Activity.Current?.TraceId.ToHexString();
    public int? ApprovedById { get; set; }

    /// <summary>For startup seeding, where nobody is signed in.</summary>
    public void ActAsSystem(int id, string name) => _system = (id, name);
}

public static class AppClaims
{
    public const string FullName = "full_name", MustChangePassword = "must_change_password", Stamp = "AspNet.Identity.SecurityStamp";
}

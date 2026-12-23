using System.Security.Claims;
using Khayaal.Application;
using Khayaal.Infrastructure.Identity;
using Khayaal.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Khayaal.Api.Http;

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

public sealed class PermissionHandler(ILogger<PermissionHandler> logger) : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var user = context.User;
        // A temporary password lets someone in only far enough to replace it.
        var blocked = user.HasClaim(c => c.Type == AppClaims.MustChangePassword) && requirement.Permission != Permissions.Account;
        if (!blocked && Permissions.For(user.FindFirstValue(ClaimTypes.Role)).Contains(requirement.Permission)) context.Succeed(requirement);
        else if (user.Identity?.IsAuthenticated == true)
            logger.LogWarning("Refused {Permission} for user {RefusedUserId}", requirement.Permission, user.FindFirstValue(ClaimTypes.NameIdentifier));
        return Task.CompletedTask;
    }
}

public static class AuthorizationSetup
{
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string permission) where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(p => p.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(permission)));

    public static IServiceCollection AddCookieAuth(this IServiceCollection services, bool development)
    {
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddCookie(IdentityConstants.ApplicationScheme, o =>
        {
            o.Cookie.Name = "khayaal.session";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = development ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            o.ExpireTimeSpan = TimeSpan.FromHours(12);
            o.SlidingExpiration = true;
            o.Events = new CookieAuthenticationEvents
            {
                OnRedirectToLogin = c => { c.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; },
                OnRedirectToAccessDenied = c => { c.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; },
                OnValidatePrincipal = ValidateAsync,
            };
        });
        services.AddSingleton<IAuthorizationHandler, PermissionHandler>();
        services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return services;
    }

    /// <summary>Checked on every request, so deactivating someone or changing their role takes effect at once.</summary>
    private static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        _ = int.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id);
        var stamp = await db.Users.Where(u => u.Id == id && u.IsActive).Select(u => u.SecurityStamp).FirstOrDefaultAsync(context.HttpContext.RequestAborted);
        if (stamp is null || stamp != context.Principal!.FindFirstValue(AppClaims.Stamp)) context.RejectPrincipal();
    }
}

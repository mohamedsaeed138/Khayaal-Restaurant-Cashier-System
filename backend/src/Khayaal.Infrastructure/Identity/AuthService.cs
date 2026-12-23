using System.Security.Claims;
using Khayaal.Application;
using Khayaal.Application.Features;
using Khayaal.Domain;
using Khayaal.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Khayaal.Infrastructure.Identity;

public sealed class ClaimsFactory(UserManager<ApplicationUser> users, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser>(users, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new(ClaimTypes.Role, user.Role));
        identity.AddClaim(new(AppClaims.FullName, user.FullName));
        if (user.MustChangePassword) identity.AddClaim(new(AppClaims.MustChangePassword, "1"));
        return identity;
    }
}

public static class AccountExtensions
{
    /// <summary>By username or confirmed email. Usernames cannot contain "@", so the two never mix.</summary>
    public static Task<ApplicationUser?> FindByLoginAsync(this UserManager<ApplicationUser> users, string login) =>
        login.Contains('@') ? users.FindByEmailAsync(login.Trim()) : users.FindByNameAsync(login.Trim());

    public static async Task StartSessionAsync(this SignInManager<ApplicationUser> signIn, HttpContext http, ApplicationUser user)
    {
        await signIn.SignInAsync(user, isPersistent: false);
        // The antiforgery token issued with this response must belong to the new identity.
        http.User = await signIn.CreateUserPrincipalAsync(user);
    }
}

/// <summary>Records security events that are not changes to a record.</summary>
public sealed class SecurityAudit(AppDbContext db, ICurrentUser current, TimeProvider clock)
{
    public async Task WriteAsync(string action, ApplicationUser? user, int? approvedById = null, string? target = null, CancellationToken ct = default)
    {
        db.AuditLogs.Add(new AuditLog
        {
            AtUtc = clock.GetUtcNow().UtcDateTime, UserId = current.Id ?? user?.Id, UserName = current.Name ?? user?.FullName, ApprovedById = approvedById,
            Action = action, EntityType = target is null ? "User" : "Approval", EntityId = target ?? user?.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            TraceId = current.TraceId, IpAddress = current.IpAddress,
        });
        await db.SaveChangesAsync(ct);
    }
}

/// <summary>The one place passwords are checked, so lockout and logging apply to sign-in and approvals alike.</summary>
public sealed class CredentialChecker(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, SecurityAudit audit, ILogger<CredentialChecker> logger)
{
    private static readonly string DummyHash = new PasswordHasher<ApplicationUser>().HashPassword(null!, Guid.NewGuid().ToString());

    public async Task<Result<ApplicationUser>> CheckAsync(string userName, string password, CancellationToken ct)
    {
        var user = await users.FindByLoginAsync(userName);
        if (user is not { IsActive: true })
        {
            // Spend the same time as a real check, so response time does not reveal which names exist.
            new PasswordHasher<ApplicationUser>().VerifyHashedPassword(null!, DummyHash, password);
            logger.LogWarning("Failed sign-in for an unknown or inactive account");
            await audit.WriteAsync("SignInFailed", null, ct: ct);
            return new Error("auth.invalid");
        }
        var result = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (result.Succeeded) return user;
        logger.LogWarning("Failed sign-in for user {FailedUserId}, locked: {Locked}", user.Id, result.IsLockedOut);
        await audit.WriteAsync(result.IsLockedOut ? "LockedOut" : "SignInFailed", user, ct: ct);
        return new Error(result.IsLockedOut ? "auth.locked" : "auth.invalid");
    }
}

public sealed class AuthService(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, CredentialChecker credentials,
    SecurityAudit audit, ICurrentUser current, IHttpContextAccessor http) : IAuthService
{
    public async Task<Result<SessionDto>> LoginAsync(Login r, CancellationToken ct)
    {
        var user = await credentials.CheckAsync(r.UserName, r.Password, ct);
        if (!user.Ok) return user.Error!;
        await signIn.StartSessionAsync(http.HttpContext!, user.Value);
        await audit.WriteAsync("SignIn", user.Value, ct: ct);
        return ToSession(user.Value);
    }

    public async Task LogoutAsync(CancellationToken ct)
    {
        if (current.Id is not null) await audit.WriteAsync("SignOut", null, ct: ct);
        await signIn.SignOutAsync();
    }

    public async Task<SessionDto?> SessionAsync(CancellationToken ct) => await MeAsync() is { } user ? ToSession(user) : null;

    public async Task<Result<SessionDto>> ChangePasswordAsync(ChangePassword r, CancellationToken ct)
    {
        var user = (await MeAsync())!;
        var changed = await users.ChangePasswordAsync(user, r.CurrentPassword, r.NewPassword);
        if (!changed.Succeeded)
            return new Error(changed.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)) ? "auth.wrong_password" : "user.weak_password");
        user.MustChangePassword = false;
        await users.UpdateAsync(user);
        await signIn.StartSessionAsync(http.HttpContext!, user);
        return ToSession(user);
    }

    public async Task<Result> SetLanguageAsync(string language, CancellationToken ct)
    {
        var user = (await MeAsync())!;
        user.Language = language;
        await users.UpdateAsync(user);
        return Result.Success;
    }

    private async Task<ApplicationUser?> MeAsync() => http.HttpContext!.User.Identity?.IsAuthenticated == true ? await users.GetUserAsync(http.HttpContext.User) : null;

    // Someone who must change their password can do nothing else yet, so the UI is told exactly that.
    internal static SessionDto ToSession(ApplicationUser u) => new(u.Id, u.UserName!, u.FullName, u.Role, u.Language, u.MustChangePassword, u.Email, u.PendingEmail,
        u.MustChangePassword ? [Permissions.Account] : [.. Permissions.For(u.Role)]);
}

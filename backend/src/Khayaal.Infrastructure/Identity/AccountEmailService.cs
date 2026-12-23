using System.Collections.Concurrent;
using Khayaal.Application;
using Khayaal.Application.Features;
using Khayaal.Domain;
using Khayaal.Infrastructure.Mail;
using Khayaal.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Khayaal.Infrastructure.Identity;

/// <summary>Remembers who was just sent a reset email, so nobody can flood an inbox.</summary>
public sealed class ResetEmailLimit(TimeProvider clock)
{
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(2);
    private readonly ConcurrentDictionary<int, DateTimeOffset> _sent = new();

    public bool TryTake(int userId)
    {
        var now = clock.GetUtcNow();
        if (_sent.TryGetValue(userId, out var last) && now - last < Pause) return false;
        _sent[userId] = now;
        return true;
    }
}

public sealed class AccountEmailService(AppDbContext db, UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, CredentialChecker credentials,
    IEmailSender sender, EmailQueue queue, HttpCurrentUser current, IHttpContextAccessor http, IOptions<MailOptions> mail, ILogger<AccountEmailService> logger) : IAccountEmailService
{
    public bool Available => sender.Available;

    public Result ForgotPassword(ForgotPassword r)
    {
        if (!Available) return new Error("mail.not_set_up");
        var (login, ip, trace) = (r.Login, current.IpAddress, current.TraceId);
        // Even looking the account up happens later, so the time this answer takes gives nothing away.
        queue.Add((services, ct) => SendResetLinkAsync(services, login, ip, trace, ct));
        return Result.Success;
    }

    private static async Task SendResetLinkAsync(IServiceProvider services, string login, string? ip, string? trace, CancellationToken ct)
    {
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        if (await users.FindByLoginAsync(login) is not { IsActive: true, Email: { } address } user || !services.GetRequiredService<ResetEmailLimit>().TryTake(user.Id)) return;
        services.GetRequiredService<HttpCurrentUser>().ActAs(user.Id, user.FullName, ip, trace);
        await services.GetRequiredService<SecurityAudit>().WriteAsync("ResetRequested", user, ct: ct);
        var link = Link(services.GetRequiredService<IOptions<MailOptions>>().Value, "reset-password", ("user", $"{user.Id}"), ("token", await users.GeneratePasswordResetTokenAsync(user)));
        await services.GetRequiredService<IEmailSender>().SendAsync(EmailTexts.ResetPassword(address, user.FullName, user.Language, link), ct);
    }

    public Task<Result> ResetPasswordAsync(ResetPassword r, CancellationToken ct) => WithLinkAsync(r.UserId, async user =>
    {
        if (!await users.VerifyUserTokenAsync(user, users.Options.Tokens.PasswordResetTokenProvider, UserManager<ApplicationUser>.ResetPasswordTokenPurpose, r.Token)) return LinkInvalid;
        current.ActAs(user.Id, user.FullName);
        (user.MustChangePassword, user.LockoutEnd, user.AccessFailedCount) = (false, null, 0);
        // This also replaces the security stamp: the link stops working and every open session ends.
        var reset = await users.ResetPasswordAsync(user, r.Token, r.NewPassword);
        return reset.Succeeded ? Result.Success : reset.Errors.Any(e => e.Code.StartsWith("Password", StringComparison.Ordinal)) ? new Error("user.weak_password") : LinkInvalid;
    }, ct);

    public async Task<Result<SessionDto>> ChangeEmailAsync(ChangeEmail r, CancellationToken ct)
    {
        var user = (await users.GetUserAsync(http.HttpContext!.User))!;
        // Whoever knows a temporary password must not be able to keep a way in after it is replaced.
        if (user.MustChangePassword) return new Error("auth.password_first", ErrorKind.Forbidden);
        // Tills are shared, so an open session alone is not proof of who is asking.
        var proof = await credentials.CheckAsync(user.UserName!, r.CurrentPassword, ct);
        if (!proof.Ok) return new Error(proof.Error!.Code == "auth.invalid" ? "auth.wrong_password" : proof.Error.Code);
        var email = r.NewEmail.Trim();
        if (string.Equals(email, user.Email, StringComparison.OrdinalIgnoreCase)) return new Error("user.email_same");
        if (await TakenAsync(user, email, ct)) return Error.Conflict("user.email_taken");
        if (!Available) return new Error("mail.not_set_up");

        user.PendingEmail = email;
        await users.UpdateAsync(user);
        var link = Link(mail.Value, "confirm-email", ("user", $"{user.Id}"), ("email", email), ("token", await users.GenerateChangeEmailTokenAsync(user, email)));
        try { await sender.SendAsync(EmailTexts.ConfirmAddress(email, user.FullName, user.Language, link), ct); }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(e, "The confirmation email for user {UserId} could not be sent", user.Id);
            user.PendingEmail = null;
            await users.UpdateAsync(user);
            return new Error("mail.not_sent");
        }
        if (user.Email is { } old)
        {
            var notice = EmailTexts.AddressChanging(old, user.FullName, user.Language);
            queue.Add((services, stop) => services.GetRequiredService<IEmailSender>().SendAsync(notice, stop));
        }
        return AuthService.ToSession(user);
    }

    public Task<Result> ConfirmEmailAsync(ConfirmEmail r, CancellationToken ct) => WithLinkAsync(r.UserId, async user =>
    {
        // Only the address asked for last counts, so an older link to a mistyped address is worthless.
        if (!string.Equals(user.PendingEmail, r.Email, StringComparison.OrdinalIgnoreCase)
            || !await users.VerifyUserTokenAsync(user, users.Options.Tokens.ChangeEmailTokenProvider, UserManager<ApplicationUser>.GetChangeEmailTokenPurpose(r.Email), r.Token)) return LinkInvalid;
        if (await TakenAsync(user, r.Email, ct)) return Error.Conflict("user.email_taken");
        var here = current.Id == user.Id;
        current.ActAs(user.Id, user.FullName);
        user.PendingEmail = null;
        if (!(await users.ChangeEmailAsync(user, r.Email, r.Token)).Succeeded) return LinkInvalid;
        // The new security stamp ends every session. The browser that confirmed may stay signed in.
        if (here) await signIn.StartSessionAsync(http.HttpContext!, user);
        return Result.Success;
    }, ct);

    private static Result LinkInvalid => new Error("auth.link_invalid");

    private Task<bool> TakenAsync(ApplicationUser user, string email, CancellationToken ct)
    {
        var key = users.NormalizeEmail(email);
        return db.Users.AnyAsync(u => u.Id != user.Id && u.NormalizedEmail == key, ct);
    }

    private async Task<Result> WithLinkAsync(int userId, Func<ApplicationUser, Task<Result>> work, CancellationToken ct)
    {
        var result = await db.LockedAsync<bool>(DbLocks.Users, async () =>
        {
            var done = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct) is { } user ? await work(user) : LinkInvalid;
            return done.Ok ? true : done.Error!;
        }, ct);
        return result.Ok ? Result.Success : result.Error!;
    }

    /// <summary>The secret goes after "#", which browsers keep to themselves, so it reaches no server log.</summary>
    private static string Link(MailOptions o, string page, params (string Name, string Value)[] parts) =>
        $"{o.SiteAddress.TrimEnd('/')}/{page}#{string.Join('&', parts.Select(p => $"{p.Name}={Uri.EscapeDataString(p.Value)}"))}";
}

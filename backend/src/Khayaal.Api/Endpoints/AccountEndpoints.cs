using Khayaal.Api.Http;
using Khayaal.Application;
using Khayaal.Application.Features;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;

namespace Khayaal.Api.Endpoints;

public static class AccountEndpoints
{
    public static void MapAccount(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth");
        auth.MapGet("/session", async (IAuthService service, IAccountEmailService email, IAntiforgery csrf, HttpContext http, CancellationToken ct) =>
        {
            var session = await service.SessionAsync(ct);
            IssueToken(csrf, http);
            return Results.Ok(new { user = session, canEmail = email.Available });
        }).AllowAnonymous();

        auth.MapPost("/login", async (Login r, IAuthService service, IAntiforgery csrf, HttpContext http, CancellationToken ct) =>
        {
            var result = await service.LoginAsync(r, ct);
            if (result.Ok) IssueToken(csrf, http);
            return result.ToHttp();
        }).AllowAnonymous().RequireRateLimiting(RateLimits.SignIn);

        // A person with a temporary password must still be able to sign out.
        auth.MapPost("/logout", async (IAuthService service, IAntiforgery csrf, HttpContext http, CancellationToken ct) =>
        {
            await service.LogoutAsync(ct);
            http.User = new();
            IssueToken(csrf, http);
            return Results.NoContent();
        }).RequirePermission(Permissions.Account);

        auth.MapPost("/change-password", async (ChangePassword r, IAuthService service, IAntiforgery csrf, HttpContext http, CancellationToken ct) =>
        {
            var result = await service.ChangePasswordAsync(r, ct);
            if (result.Ok) IssueToken(csrf, http);
            return result.ToHttp();
        }).RequirePermission(Permissions.Account).RequireRateLimiting(RateLimits.SignIn);

        auth.MapPost("/forgot-password", (ForgotPassword r, IAccountEmailService s) => s.ForgotPassword(r).ToHttp()).AllowAnonymous().RequireRateLimiting(RateLimits.Emails);
        auth.MapPost("/reset-password", async (ResetPassword r, IAccountEmailService s, CancellationToken ct) => (await s.ResetPasswordAsync(r, ct)).ToHttp())
            .AllowAnonymous().RequireRateLimiting(RateLimits.SignIn);
        auth.MapPut("/email", async (ChangeEmail r, IAccountEmailService s, CancellationToken ct) => (await s.ChangeEmailAsync(r, ct)).ToHttp())
            .RequirePermission(Permissions.Account).RequireRateLimiting(RateLimits.Emails);
        auth.MapPost("/confirm-email", async (ConfirmEmail r, IAccountEmailService s, IAntiforgery csrf, HttpContext http, CancellationToken ct) =>
        {
            var result = await s.ConfirmEmailAsync(r, ct);
            if (result.Ok) IssueToken(csrf, http);
            return result.ToHttp();
        }).AllowAnonymous().RequireRateLimiting(RateLimits.SignIn);

        auth.MapPut("/language", async (SetLanguage r, IAuthService s, CancellationToken ct) => (await s.SetLanguageAsync(r.Language, ct)).ToHttp())
            .RequirePermission(Permissions.Account);

        api.MapPost("/approvals", async (ApprovalRequest r, IApprovals s, CancellationToken ct) => (await s.GrantAsync(r, ct)).ToHttp())
            .RequirePermission(Permissions.BillsRequestVoid).RequireRateLimiting(RateLimits.SignIn);

        var users = api.MapGroup("/users").RequirePermission(Permissions.UsersManage);
        users.MapGet("/", ([AsParameters] UserQuery q, IUserService s, CancellationToken ct) => s.ListAsync(q, ct));
        users.MapPost("/", async (CreateUser r, IUserService s, CancellationToken ct) => (await s.CreateAsync(r, ct)).ToHttp());
        users.MapPut("/{id:int}", async (int id, UpdateUser r, IUserService s, CancellationToken ct) => (await s.UpdateAsync(id, r, ct)).ToHttp());
        users.MapPost("/{id:int}/reset-password", async (int id, NewPassword r, IUserService s, CancellationToken ct) => (await s.ResetPasswordAsync(id, r.Password, ct)).ToHttp());
        users.MapPost("/{id:int}/activate", async (int id, IUserService s, CancellationToken ct) => (await s.SetActiveAsync(id, true, ct)).ToHttp());
        users.MapPost("/{id:int}/deactivate", async (int id, IUserService s, CancellationToken ct) => (await s.SetActiveAsync(id, false, ct)).ToHttp());
        users.MapDelete("/{id:int}", async (int id, IUserService s, CancellationToken ct) => (await s.DeleteAsync(id, ct)).ToHttp());
        users.MapPost("/{id:int}/restore", async (int id, IUserService s, CancellationToken ct) => (await s.RestoreAsync(id, ct)).ToHttp());
    }

    /// <summary>Gives the browser the token it must echo in a header. Other websites cannot read it, so they cannot forge requests.</summary>
    private static void IssueToken(IAntiforgery csrf, HttpContext http) =>
        http.Response.Cookies.Append("XSRF-TOKEN", csrf.GetAndStoreTokens(http).RequestToken!,
            new CookieOptions { HttpOnly = false, SameSite = SameSiteMode.Strict, Secure = http.Request.IsHttps });
}

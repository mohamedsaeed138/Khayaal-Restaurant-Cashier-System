using FluentValidation;
using Khayaal.Domain;

namespace Khayaal.Application.Features;

public sealed record ForgotPassword(string Login);
public sealed record ResetPassword(int UserId, string Token, string NewPassword);
public sealed record ChangeEmail(string NewEmail, string CurrentPassword);
public sealed record ConfirmEmail(int UserId, string Email, string Token);

public interface IAccountEmailService
{
    /// <summary>False when no mail server is set up. An owner then resets passwords by hand.</summary>
    bool Available { get; }
    /// <summary>Answers the same, and equally fast, whether or not the account exists.</summary>
    Result ForgotPassword(ForgotPassword r);
    Task<Result> ResetPasswordAsync(ResetPassword r, CancellationToken ct);
    Task<Result<SessionDto>> ChangeEmailAsync(ChangeEmail r, CancellationToken ct);
    Task<Result> ConfirmEmailAsync(ConfirmEmail r, CancellationToken ct);
}

public sealed class ForgotPasswordValidator : AbstractValidator<ForgotPassword>
{
    public ForgotPasswordValidator() => RuleFor(x => x.Login).NotEmpty().MaximumLength(256);
}

public sealed class ResetPasswordValidator : AbstractValidator<ResetPassword>
{
    public ResetPasswordValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.NewPassword).NotEmpty().Length(8, 128);
    }
}

public sealed class ChangeEmailValidator : AbstractValidator<ChangeEmail>
{
    public ChangeEmailValidator()
    {
        RuleFor(x => x.NewEmail).NotEmpty().MaximumLength(256).Matches(@"\A\s*[^@\s<>,;""]+@[^@\s<>,;""]+\.[^@\s<>,;"".]+\s*\z").WithErrorCode("Email");
        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(128);
    }
}

public sealed class ConfirmEmailValidator : AbstractValidator<ConfirmEmail>
{
    public ConfirmEmailValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Token).NotEmpty().MaximumLength(2000);
    }
}

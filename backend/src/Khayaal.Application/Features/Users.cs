using FluentValidation;
using Khayaal.Domain;

namespace Khayaal.Application.Features;

public sealed record UserDto(int Id, string UserName, string FullName, string? Email, string Role, bool IsActive, bool IsLocked, bool MustChangePassword, DateTime CreatedAtUtc, bool IsDeleted);
public sealed record CreateUser(string UserName, string FullName, string Role, string Password);
public sealed record UpdateUser(string FullName, string Role);
public sealed record NewPassword(string Password);
public sealed record ChangePassword(string CurrentPassword, string NewPassword);
public sealed record Login(string UserName, string Password);
public sealed record SetLanguage(string Language);
public sealed record SessionDto(int Id, string UserName, string FullName, string Role, string Language, bool MustChangePassword, string? Email, string? PendingEmail, IReadOnlyCollection<string> Permissions);

public sealed class UserQuery : ListQuery
{
    public string? Role { get; set; }
}

public interface IUserService
{
    Task<PagedResult<UserDto>> ListAsync(UserQuery q, CancellationToken ct);
    Task<Result<int>> CreateAsync(CreateUser r, CancellationToken ct);
    Task<Result<int>> UpdateAsync(int id, UpdateUser r, CancellationToken ct);
    Task<Result<int>> ResetPasswordAsync(int id, string password, CancellationToken ct);
    Task<Result<int>> SetActiveAsync(int id, bool active, CancellationToken ct);
    Task<Result<int>> DeleteAsync(int id, CancellationToken ct);
    Task<Result<int>> RestoreAsync(int id, CancellationToken ct);
}

public interface IAuthService
{
    Task<Result<SessionDto>> LoginAsync(Login r, CancellationToken ct);
    Task LogoutAsync(CancellationToken ct);
    Task<SessionDto?> SessionAsync(CancellationToken ct);
    Task<Result<SessionDto>> ChangePasswordAsync(ChangePassword r, CancellationToken ct);
    Task<Result> SetLanguageAsync(string language, CancellationToken ct);
}

public sealed class CreateUserValidator : AbstractValidator<CreateUser>
{
    public CreateUserValidator()
    {
        RuleFor(x => x.UserName).NotEmpty().Length(3, 30).Matches("^[A-Za-z0-9._-]+$").WithErrorCode("UserNameChars");
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Role).Must(Roles.All.Contains).WithErrorCode("UnknownRole");
        RuleFor(x => x.Password).NotEmpty().Length(8, 128);
    }
}

public sealed class UpdateUserValidator : AbstractValidator<UpdateUser>
{
    public UpdateUserValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Role).Must(Roles.All.Contains).WithErrorCode("UnknownRole");
    }
}

public sealed class NewPasswordValidator : AbstractValidator<NewPassword>
{
    public NewPasswordValidator() => RuleFor(x => x.Password).NotEmpty().Length(8, 128);
}

public sealed class ChangePasswordValidator : AbstractValidator<ChangePassword>
{
    public ChangePasswordValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(x => x.NewPassword).NotEmpty().Length(8, 128).NotEqual(x => x.CurrentPassword).WithErrorCode("SamePassword");
    }
}

public sealed class LoginValidator : AbstractValidator<Login>
{
    public LoginValidator()
    {
        RuleFor(x => x.UserName).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

public sealed class ApprovalRequestValidator : AbstractValidator<ApprovalRequest>
{
    public ApprovalRequestValidator()
    {
        RuleFor(x => x.UserName).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
        RuleFor(x => x.BillId).NotNull().When(x => x.Action == Permissions.BillsVoid);
        RuleFor(x => x.Order!).NotNull().SetValidator(new OrderDraftValidator()).When(x => x.Action == Permissions.StockOverride);
        RuleFor(x => x.Action).Must(a => a is Permissions.BillsVoid or Permissions.StockOverride).WithErrorCode("UnknownAction");
    }
}

public sealed class SetLanguageValidator : AbstractValidator<SetLanguage>
{
    public SetLanguageValidator() => RuleFor(x => x.Language).Must(l => l is "en" or "ar").WithErrorCode("UnknownLanguage");
}

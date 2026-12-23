using Khayaal.Application;
using Khayaal.Application.Features;
using Khayaal.Domain;
using Khayaal.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Khayaal.Infrastructure.Identity;

public sealed class UserService(AppDbContext db, UserManager<ApplicationUser> users, ICurrentUser current, TimeProvider clock) : IUserService
{
    public static readonly SortMap<ApplicationUser> Sort = new SortMap<ApplicationUser>("name", false, x => x.Id)
        .Add("name", x => x.FullName).Add("username", x => x.UserName).Add("role", x => x.Role).Add("created", x => x.CreatedAtUtc);

    public Task<PagedResult<UserDto>> ListAsync(UserQuery q, CancellationToken ct)
    {
        var rows = db.Users.AsNoTracking().Where(u => u.UserName != ApplicationUser.SystemUserName);
        if (q.Deleted == true) rows = rows.WithDeleted().Where(u => u.IsDeleted);
        if (!string.IsNullOrWhiteSpace(q.Search)) rows = rows.Where(u => u.FullName.Contains(q.Search.Trim()) || u.UserName!.Contains(q.Search.Trim()));
        if (Roles.All.Contains(q.Role)) rows = rows.Where(u => u.Role == q.Role);
        var now = clock.GetUtcNow();
        return rows.ToPageAsync(q, Sort, u => new UserDto(u.Id, u.UserName!, u.FullName, u.Email, u.Role, u.IsActive, u.LockoutEnd > now, u.MustChangePassword, u.CreatedAtUtc, u.IsDeleted), ct);
    }

    public Task<Result<int>> CreateAsync(CreateUser r, CancellationToken ct) => db.LockedAsync<int>(DbLocks.Users, async () =>
    {
        var user = new ApplicationUser { UserName = r.UserName.Trim(), FullName = Text.Clean(r.FullName), Role = r.Role, MustChangePassword = true };
        return Done(await users.CreateAsync(user, r.Password), user);
    }, ct);

    public Task<Result<int>> UpdateAsync(int id, UpdateUser r, CancellationToken ct) => ChangeAsync(id, async user =>
    {
        if (user.Role != r.Role)
        {
            if (id == current.Id) return new Error("user.own_role");
            if (await LastOwnerAsync(user, ct)) return Error.Conflict("user.last_owner");
            user.Role = r.Role;
            user.SecurityStamp = NewStamp();
        }
        user.FullName = Text.Clean(r.FullName);
        return Done(await users.UpdateAsync(user), user);
    }, ct);

    public Task<Result<int>> ResetPasswordAsync(int id, string password, CancellationToken ct) => ChangeAsync(id, async user =>
    {
        if (id == current.Id) return new Error("user.own_password");
        if (user.PasswordHash is not null) await users.RemovePasswordAsync(user);
        var added = await users.AddPasswordAsync(user, password);
        if (!added.Succeeded) return Done(added, user);
        (user.MustChangePassword, user.LockoutEnd, user.AccessFailedCount) = (true, null, 0);
        return Done(await users.UpdateAsync(user), user);
    }, ct);

    public Task<Result<int>> SetActiveAsync(int id, bool active, CancellationToken ct) => ChangeAsync(id, async user =>
    {
        if (!active && await RefuseLeavingAsync(user, ct) is { } error) return error;
        (user.IsActive, user.SecurityStamp) = (active, NewStamp());
        return Done(await users.UpdateAsync(user), user);
    }, ct);

    public Task<Result<int>> DeleteAsync(int id, CancellationToken ct) => ChangeAsync(id, async user =>
    {
        if (await RefuseLeavingAsync(user, ct) is { } error) return error;
        (user.IsActive, user.SecurityStamp) = (false, NewStamp());
        await users.UpdateAsync(user);
        return Done(await users.DeleteAsync(user), user);
    }, ct);

    /// <summary>Brings the account back but leaves it inactive, so an owner decides separately to let the person in.</summary>
    public Task<Result<int>> RestoreAsync(int id, CancellationToken ct) => db.LockedAsync<int>(DbLocks.Users, async () =>
    {
        var user = await db.Users.WithDeleted().FirstOrDefaultAsync(u => u.Id == id && u.IsDeleted, ct);
        if (user is null) return Error.NotFound("user");
        user.IsDeleted = false;
        // Someone else may use the address by now. The person can add another one.
        if (user.NormalizedEmail is { } email && await db.Users.AnyAsync(u => u.NormalizedEmail == email, ct)) (user.Email, user.NormalizedEmail, user.EmailConfirmed) = (null, null, false);
        var saved = await db.SaveAsync("user.name_taken", ct);
        return saved.Ok ? id : saved.Error!;
    }, ct);

    private Task<Result<int>> ChangeAsync(int id, Func<ApplicationUser, Task<Result<int>>> change, CancellationToken ct) => db.LockedAsync(DbLocks.Users, async () =>
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.UserName != ApplicationUser.SystemUserName, ct);
        return user is null ? Error.NotFound("user") : await change(user);
    }, ct);

    private async Task<Error?> RefuseLeavingAsync(ApplicationUser user, CancellationToken ct) =>
        user.Id == current.Id ? new Error("user.self") : await LastOwnerAsync(user, ct) ? Error.Conflict("user.last_owner") : null;

    private async Task<bool> LastOwnerAsync(ApplicationUser user, CancellationToken ct) =>
        user is { Role: Roles.Owner, IsActive: true } && !await db.Users.AnyAsync(u => u.Id != user.Id && u.Role == Roles.Owner && u.IsActive, ct);

    private static string NewStamp() => Guid.NewGuid().ToString("N");

    private static Result<int> Done(IdentityResult result, ApplicationUser user) => result.Succeeded ? user.Id
        : result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.DuplicateUserName)) ? Error.Conflict("user.name_taken")
        : result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure)) ? Error.Conflict("changed_by_other")
        : new Error("user.weak_password");
}

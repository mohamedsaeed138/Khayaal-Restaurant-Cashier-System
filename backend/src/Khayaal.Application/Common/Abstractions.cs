using Khayaal.Domain;
using Microsoft.EntityFrameworkCore;

namespace Khayaal.Application;

public interface ICurrentUser
{
    int? Id { get; }
    string? Name { get; }
    string? Role { get; }
    string? IpAddress { get; }
    string? TraceId { get; }
    /// <summary>The manager who approved this one request, if any. Written to every audit row of the request.</summary>
    int? ApprovedById { get; set; }
    bool Can(string permission) => Permissions.For(Role).Contains(permission);
}

public interface IAppDb
{
    DbSet<MenuItem> MenuItems { get; }
    DbSet<RecipeLine> RecipeLines { get; }
    DbSet<RawMaterial> RawMaterials { get; }
    DbSet<StockMovement> StockMovements { get; }
    DbSet<Purchase> Purchases { get; }
    DbSet<Bill> Bills { get; }
    DbSet<BillLine> BillLines { get; }
    DbSet<ApprovalGrant> ApprovalGrants { get; }
    DbSet<DiningTable> Tables { get; }
    DbSet<Booking> Bookings { get; }
    DbSet<RestaurantSettings> Settings { get; }
    DbSet<AuditLog> AuditLogs { get; }
    /// <summary>Names of all staff, including those who left. Reading it lifts the soft-delete filter for the whole query.</summary>
    IQueryable<StaffName> StaffNames { get; }

    /// <summary>Saves. A unique-index violation becomes <paramref name="duplicateCode"/>; a stale edit becomes "changed_by_other".</summary>
    Task<Result> SaveAsync(string? duplicateCode = null, CancellationToken ct = default);

    /// <summary>Makes the save fail if the record changed since the client read this version.</summary>
    void ExpectVersion(Entity entity, byte[] version);

    /// <summary>
    /// The next number of a <see cref="NumberCounter"/>. Only inside a transaction: if the work fails the number goes back, so none is skipped.
    /// </summary>
    Task<int> NextNumberAsync(string key, CancellationToken ct = default);

    /// <summary>Runs work in one transaction while holding a named database lock. A failed result rolls everything back.</summary>
    Task<Result<T>> LockedAsync<T>(string lockName, Func<Task<Result<T>>> work, CancellationToken ct = default);
}

public sealed class StaffName
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
}

public static class DbLocks
{
    public const string Stock = "khayaal:stock", Tables = "khayaal:tables", Users = "khayaal:users";
}

public static class QueryFilters
{
    public const string SoftDelete = "SoftDelete";

    public static IQueryable<T> WithDeleted<T>(this IQueryable<T> query) where T : class => query.IgnoreQueryFilters([SoftDelete]);

    /// <summary>Lists either live records or, for people allowed to restore, only the deleted ones.</summary>
    public static IQueryable<T> DeletedOnly<T>(this IQueryable<T> query, bool? deleted) where T : Entity =>
        deleted == true ? query.WithDeleted().Where(e => e.IsDeleted) : query;
}

/// <summary>Keeps menu photos outside the database. The names it gives are safe to store and to put in a URL.</summary>
public interface IMenuPhotoStorage
{
    Task<string> SaveAsync(int itemId, byte[] webp, CancellationToken ct);
    Stream? Open(int itemId, string name);
    void Delete(int itemId, string name);
}

public interface IImageProcessor
{
    /// <summary>Checks that the bytes really are an image, shrinks it, strips metadata and gives WebP. Null when it is not acceptable.</summary>
    byte[]? Process(byte[] upload);
}

public interface IApprovals
{
    Task<Result<ApprovalToken>> GrantAsync(ApprovalRequest request, CancellationToken ct);
    /// <summary>Uses a token once. Must be called inside a <see cref="IAppDb.LockedAsync"/> block.</summary>
    Task<Result<int>> ConsumeAsync(string token, string action, string target, CancellationToken ct);
}

public sealed record ApprovalRequest(string UserName, string Password, string Action, int? BillId, OrderDraft? Order);
public sealed record ApprovalToken(string Token, DateTime ExpiresAtUtc, string ApproverName);

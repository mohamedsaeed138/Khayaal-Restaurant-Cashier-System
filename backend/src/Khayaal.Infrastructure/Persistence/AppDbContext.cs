using System.Data;
using Khayaal.Application;
using Khayaal.Domain;
using Khayaal.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Khayaal.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser user, TimeProvider clock)
    : IdentityUserContext<ApplicationUser, int>(options), IAppDb
{
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<RecipeLine> RecipeLines => Set<RecipeLine>();
    public DbSet<RawMaterial> RawMaterials => Set<RawMaterial>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<Bill> Bills => Set<Bill>();
    public DbSet<BillLine> BillLines => Set<BillLine>();
    public DbSet<ApprovalGrant> ApprovalGrants => Set<ApprovalGrant>();
    public DbSet<DiningTable> Tables => Set<DiningTable>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<RestaurantSettings> Settings => Set<RestaurantSettings>();
    public DbSet<NumberCounter> NumberCounters => Set<NumberCounter>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public IQueryable<StaffName> StaffNames => Users.WithDeleted().Select(u => new StaffName { Id = u.Id, Name = u.FullName });

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        c.Properties<decimal>().HavePrecision(18, 3);
        c.Properties<DateTime>().HaveConversion<UtcConverter>();
        c.Properties<StockMovementType>().HaveConversion<string>().HaveMaxLength(20);
        c.Properties<PaymentMethod>().HaveConversion<string>().HaveMaxLength(10);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        const string live = "[IsDeleted] = 0";

        b.Entity<ApplicationUser>(e =>
        {
            e.ToTable("Users");
            e.Property(x => x.FullName).HasMaxLength(50);
            e.Property(x => x.Role).HasMaxLength(20);
            e.Property(x => x.PendingEmail).HasMaxLength(256);
            e.HasIndex(x => x.NormalizedEmail).IsUnique().HasFilter($"{live} AND [NormalizedEmail] IS NOT NULL").HasDatabaseName("EmailIndex");
            e.Property(x => x.Language).HasMaxLength(5);
            e.HasIndex(x => x.NormalizedUserName).IsUnique().HasFilter(live).HasDatabaseName("UserNameIndex");
        });
        b.Entity<IdentityUserClaim<int>>().ToTable("UserClaims");
        b.Entity<IdentityUserLogin<int>>().ToTable("UserLogins");
        b.Entity<IdentityUserToken<int>>().ToTable("UserTokens");

        b.Entity<MenuItem>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(50);
            e.Property(x => x.Category).HasMaxLength(50);
            e.Property(x => x.Description).HasMaxLength(200);
            e.HasIndex(x => x.Name).IsUnique().HasFilter(live);
            e.HasIndex(x => x.Category);
            e.Property(x => x.PhotoName).HasMaxLength(50);
        });
        b.Entity<RecipeLine>().HasIndex(x => new { x.MenuItemId, x.RawMaterialId }).IsUnique().HasFilter(live);
        b.Entity<RawMaterial>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(50);
            e.Property(x => x.Category).HasMaxLength(50);
            e.Property(x => x.Unit).HasMaxLength(20);
            e.HasIndex(x => x.Name).IsUnique().HasFilter(live);
        });
        b.Entity<StockMovement>(e =>
        {
            e.Property(x => x.Reason).HasMaxLength(200);
            e.HasIndex(x => new { x.RawMaterialId, x.CreatedAtUtc });
            e.HasIndex(x => x.CreatedAtUtc);
        });
        b.Entity<Purchase>(e =>
        {
            e.Property(x => x.MaterialName).HasMaxLength(50);
            e.Property(x => x.MaterialCategory).HasMaxLength(50);
            e.Property(x => x.CurrencyCode).HasMaxLength(3);
            e.Property(x => x.BuyerName).HasMaxLength(50);
            e.Property(x => x.Notes).HasMaxLength(200);
            e.Property(x => x.ReversalReason).HasMaxLength(200);
            e.HasIndex(x => x.CreatedAtUtc);
        });
        b.Entity<Bill>(e =>
        {
            e.Property(x => x.CashierName).HasMaxLength(50);
            e.Property(x => x.CurrencyCode).HasMaxLength(3);
            e.Property(x => x.VoidReason).HasMaxLength(200);
            e.Ignore(x => x.ChangeDue);
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.IdempotencyKey).IsUnique();
            e.HasIndex(x => x.CreatedAtUtc);
            e.HasIndex(x => new { x.CreatedById, x.CreatedAtUtc });
        });
        b.Entity<BillLine>(e =>
        {
            e.Property(x => x.ItemName).HasMaxLength(50);
            e.Property(x => x.Category).HasMaxLength(50);
            e.HasIndex(x => x.MenuItemId);
            // No navigation: a sold item may be archived later, but its row must stay.
            e.HasOne<MenuItem>().WithMany().HasForeignKey(x => x.MenuItemId);
        });
        b.Entity<ApprovalGrant>(e =>
        {
            e.Property(x => x.TokenHash).HasMaxLength(64);
            e.Property(x => x.Action).HasMaxLength(50);
            e.Property(x => x.Target).HasMaxLength(100);
            e.HasIndex(x => x.TokenHash).IsUnique();
        });
        b.Entity<DiningTable>(e => { e.ToTable("Tables"); e.HasIndex(x => x.Number).IsUnique().HasFilter(live); });
        b.Entity<Booking>(e =>
        {
            e.Property(x => x.CustomerName).HasMaxLength(50);
            e.Property(x => x.Notes).HasMaxLength(200);
            e.HasIndex(x => new { x.TableId, x.StartUtc });
            e.HasIndex(x => x.StartUtc);
        });
        b.Entity<NumberCounter>(e => { e.HasKey(x => x.Key); e.Property(x => x.Key).HasMaxLength(50); });
        b.Entity<RestaurantSettings>().Property(x => x.CurrencyCode).HasMaxLength(3);
        b.Entity<AuditLog>(e =>
        {
            e.Property(x => x.UserName).HasMaxLength(256);
            e.Property(x => x.Action).HasMaxLength(30);
            e.Property(x => x.EntityType).HasMaxLength(50);
            e.Property(x => x.EntityId).HasMaxLength(50);
            e.Property(x => x.TraceId).HasMaxLength(32);
            e.Property(x => x.IpAddress).HasMaxLength(45);
            e.HasIndex(x => x.AtUtc);
            e.HasIndex(x => new { x.EntityType, x.EntityId, x.AtUtc });
            e.HasIndex(x => new { x.UserId, x.AtUtc });
            e.HasIndex(x => x.TraceId);
            e.HasMany(x => x.Details).WithOne().HasForeignKey(d => d.AuditLogId);
        });
        b.Entity<AuditLogDetail>(e => { e.ToTable("AuditLogDetails"); e.Property(x => x.Field).HasMaxLength(50); });

        foreach (var type in b.Model.GetEntityTypes().ToList())
        {
            if (typeof(ISoftDeletable).IsAssignableFrom(type.ClrType))
                typeof(AppDbContext).GetMethod(nameof(AddSoftDeleteFilter), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                    .MakeGenericMethod(type.ClrType).Invoke(null, [b]);
            if (typeof(Entity).IsAssignableFrom(type.ClrType)) b.Entity(type.ClrType).Property(nameof(Entity.RowVersion)).IsRowVersion();
            // Rows are soft-deleted, so the database never needs to cascade; refusing protects history.
            foreach (var fk in type.GetForeignKeys()) fk.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }

    private static void AddSoftDeleteFilter<T>(ModelBuilder b) where T : class, ISoftDeletable =>
        b.Entity<T>().HasQueryFilter(QueryFilters.SoftDelete, e => !e.IsDeleted);

    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        throw new NotSupportedException("Use SaveChangesAsync, so tracking and audit always run.");

    /// <summary>
    /// Stamps who and when, turns deletes into soft deletes, and writes the audit rows in the same transaction.
    /// New rows only get an ID once saved, which is why the audit rows go in a second save.
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAll, CancellationToken ct = default)
    {
        ChangeTracker.DetectChanges();
        var changes = ChangeRecorder.StampAndRecord(ChangeTracker, user, clock.GetUtcNow().UtcDateTime);
        if (changes.Count == 0) return await base.SaveChangesAsync(acceptAll, ct);

        var own = Database.CurrentTransaction is null ? await Database.BeginTransactionAsync(ct) : null;
        await using (own)
        {
            var count = await base.SaveChangesAsync(acceptAll, ct);
            AuditLogs.AddRange(changes.Select(c => c.ToAuditLog()));
            await base.SaveChangesAsync(acceptAll, ct);
            if (own is not null) await own.CommitAsync(ct);
            return count;
        }
    }

    public async Task<Result> SaveAsync(string? duplicateCode = null, CancellationToken ct = default)
    {
        try
        {
            await SaveChangesAsync(ct);
            return Result.Success;
        }
        catch (DbUpdateConcurrencyException)
        {
            ChangeTracker.Clear();
            return Error.Conflict("changed_by_other");
        }
        catch (DbUpdateException e) when (duplicateCode is not null && e.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ChangeTracker.Clear();
            return Error.Conflict(duplicateCode);
        }
    }

    public void ExpectVersion(Entity entity, byte[] version) => Entry(entity).Property(e => e.RowVersion).OriginalValue = version;

    public async Task<int> NextNumberAsync(string key, CancellationToken ct = default)
    {
        if (Database.CurrentTransaction is null) throw new InvalidOperationException("Numbers are only given out inside a transaction.");
        // The row stays locked until the transaction ends, so two sales can never get the same number.
        var rows = await Database.SqlQuery<int>($"UPDATE NumberCounters SET LastValue = LastValue + 1 OUTPUT INSERTED.LastValue AS [Value] WHERE [Key] = {key}").ToListAsync(ct);
        return rows is [var next] ? next : throw new InvalidOperationException($"The number counter '{key}' is missing.");
    }

    public async Task<Result<T>> LockedAsync<T>(string lockName, Func<Task<Result<T>>> work, CancellationToken ct = default)
    {
        await using var tx = await Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await Database.ExecuteSqlAsync($"""
            DECLARE @r int;
            EXEC @r = sp_getapplock @Resource = {lockName}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
            IF @r < 0 THROW 51000, 'Could not get the lock in time.', 1;
            """, ct);
        var result = await work();
        if (result.Ok) await tx.CommitAsync(ct);
        else
        {
            await tx.RollbackAsync(ct);
            ChangeTracker.Clear();
        }
        return result;
    }

    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}

using System.Globalization;
using Khayaal.Application;
using Khayaal.Domain;
using Khayaal.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Khayaal.Infrastructure.Persistence;

/// <summary>Fills the tracking columns and works out what changed, for every save in the app.</summary>
internal static class ChangeRecorder
{
    private static readonly HashSet<string> Hidden =
    [
        nameof(ITracked.CreatedAtUtc), nameof(ITracked.CreatedById), nameof(ITracked.LastUpdatedAtUtc), nameof(ITracked.LastUpdatedById),
        nameof(ISoftDeletable.IsDeleted), nameof(ISoftDeletable.DeletedAtUtc), nameof(ISoftDeletable.DeletedById), nameof(Entity.RowVersion), "Id",
        nameof(IdentityUser.SecurityStamp), nameof(IdentityUser.ConcurrencyStamp), nameof(IdentityUser.AccessFailedCount), nameof(IdentityUser.LockoutEnd),
        nameof(IdentityUser.NormalizedUserName), nameof(IdentityUser.NormalizedEmail), nameof(Bill.IdempotencyKey),
    ];

    public sealed record Change(EntityEntry Entry, AuditLog Log)
    {
        public AuditLog ToAuditLog()
        {
            Log.EntityId = Convert.ToString(Entry.Property("Id").CurrentValue, CultureInfo.InvariantCulture);
            return Log;
        }
    }

    public static List<Change> StampAndRecord(ChangeTracker tracker, ICurrentUser user, DateTime now)
    {
        var changes = new List<Change>();
        foreach (var entry in tracker.Entries().ToList())
        {
            if (entry is { Entity: AuditLog or AuditLogDetail, State: EntityState.Modified or EntityState.Deleted })
                throw new InvalidOperationException("The audit log is append-only.");
            if (entry.State is EntityState.Unchanged or EntityState.Detached || entry.Entity is not ITracked) continue;

            var action = Stamp(entry, user.Id, now);
            if (entry.Entity is INotAudited) continue;
            var log = new AuditLog
            {
                AtUtc = now, UserId = user.Id, UserName = user.Name, ApprovedById = user.ApprovedById, Action = action,
                EntityType = entry.Entity is ApplicationUser ? "User" : entry.Metadata.ClrType.Name, TraceId = user.TraceId, IpAddress = user.IpAddress,
            };
            log.Details.AddRange(Details(entry));
            if (action != "Update" || log.Details.Count > 0) changes.Add(new(entry, log));
        }
        return changes;
    }

    private static string Stamp(EntityEntry entry, int? userId, DateTime now)
    {
        var tracked = (ITracked)entry.Entity;
        if (entry.State == EntityState.Added)
        {
            (tracked.CreatedAtUtc, tracked.CreatedById, tracked.LastUpdatedAtUtc, tracked.LastUpdatedById) = (now, userId, null, null);
            return "Create";
        }

        var action = "Update";
        if (entry.State == EntityState.Deleted)
        {
            if (entry.Entity is INeverDeleted) throw new InvalidOperationException($"{entry.Metadata.ClrType.Name} is history and cannot be deleted.");
            entry.State = EntityState.Unchanged;
            var deleted = (ISoftDeletable)entry.Entity;
            (deleted.IsDeleted, deleted.DeletedAtUtc, deleted.DeletedById) = (true, now, userId);
            entry.DetectChanges();
            action = "Delete";
        }
        else if (Changed(entry, nameof(ISoftDeletable.IsDeleted)))
        {
            var restored = (ISoftDeletable)entry.Entity;
            (restored.DeletedAtUtc, restored.DeletedById) = (null, null);
            action = "Restore";
        }
        else if (Changed(entry, nameof(Bill.IsVoided))) action = "Void";
        else if (Changed(entry, nameof(Purchase.IsReversed))) action = "Reverse";
        else if (Changed(entry, nameof(Booking.IsCancelled))) action = "Cancel";

        // Sign-in bookkeeping, such as the failed-attempt counter, is not an edit of the record.
        if (action != "Update" || Details(entry).Any()) (tracked.LastUpdatedAtUtc, tracked.LastUpdatedById) = (now, userId);
        entry.Property(nameof(ITracked.CreatedAtUtc)).CurrentValue = entry.Property(nameof(ITracked.CreatedAtUtc)).OriginalValue;
        entry.Property(nameof(ITracked.CreatedById)).CurrentValue = entry.Property(nameof(ITracked.CreatedById)).OriginalValue;
        return action;
    }

    private static bool Changed(EntityEntry entry, string property) =>
        entry.Metadata.FindProperty(property) is not null && entry.Property(property) is var p && !Equals(p.OriginalValue, p.CurrentValue);

    private static IEnumerable<AuditLogDetail> Details(EntityEntry entry)
    {
        var isNew = entry.State == EntityState.Added;
        foreach (var p in entry.Properties)
        {
            var name = p.Metadata.Name;
            if (Hidden.Contains(name) || (isNew ? p.CurrentValue is null : Equals(p.OriginalValue, p.CurrentValue))) continue;
            // New foreign keys hold a temporary number until saved; the parent row is audited on its own.
            if (p.IsTemporary) continue;
            if (name == nameof(IdentityUser.PasswordHash))
            {
                yield return new AuditLogDetail { Field = "Password", NewValue = isNew ? "set" : "changed" };
                continue;
            }
            yield return new AuditLogDetail { Field = name, OldValue = isNew ? null : Show(p.OriginalValue), NewValue = Show(p.CurrentValue) };
        }
    }

    private static string? Show(object? value) => value switch
    {
        null => null,
        DateTime d => d.ToString("O", CultureInfo.InvariantCulture),
        decimal d => d.ToString("0.###", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture),
    };
}

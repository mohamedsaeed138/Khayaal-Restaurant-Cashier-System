using System.Globalization;
using Khayaal.Domain;
using Microsoft.EntityFrameworkCore;

namespace Khayaal.Application.Features;

public sealed record AuditDto(long Id, DateTime AtUtc, int? UserId, string? UserName, string? ApprovedBy, string Action, string EntityType, string? EntityId, int? BillNumber,
    string? TraceId, string? IpAddress, IReadOnlyList<AuditDetailDto> Details);
public sealed record AuditDetailDto(string Field, string? OldValue, string? NewValue);

public sealed class AuditQuery : ListQuery
{
    public string? Action { get; set; }
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public int? UserId { get; set; }
    public string? TraceId { get; set; }
}

public sealed class AuditService(IAppDb db)
{
    public async Task<PagedResult<AuditDto>> ListAsync(AuditQuery q, CancellationToken ct)
    {
        var rows = db.AuditLogs.AsNoTracking();
        if (q.Text is { } text) rows = rows.Where(a => a.UserName!.Contains(text) || a.EntityId == text);
        if (!string.IsNullOrEmpty(q.Action)) rows = rows.Where(a => a.Action == q.Action);
        if (!string.IsNullOrEmpty(q.EntityType)) rows = rows.Where(a => a.EntityType == q.EntityType);
        if (!string.IsNullOrEmpty(q.EntityId)) rows = rows.Where(a => a.EntityId == q.EntityId);
        if (!string.IsNullOrEmpty(q.TraceId)) rows = rows.Where(a => a.TraceId == q.TraceId);
        if (q.UserId is { } user) rows = rows.Where(a => a.UserId == user);
        if (q.FromUtc is { } from) rows = rows.Where(a => a.AtUtc >= from);
        if (q.ToUtc is { } to) rows = rows.Where(a => a.AtUtc < to);
        var (page, size) = q.Window();
        var total = await rows.CountAsync(ct);
        var oldestFirst = q.SortBy == "date" && !q.Descending(true);
        var sorted = oldestFirst ? rows.OrderBy(a => a.AtUtc).ThenBy(a => a.Id) : rows.OrderByDescending(a => a.AtUtc).ThenByDescending(a => a.Id);
        var items = await sorted.Skip((page - 1) * size).Take(size).Select(a => new AuditDto(a.Id, a.AtUtc, a.UserId, a.UserName,
            db.StaffNames.Where(u => u.Id == a.ApprovedById).Select(u => u.Name).FirstOrDefault(), a.Action,
            a.EntityType, a.EntityId, null, a.TraceId, a.IpAddress, a.Details.OrderBy(d => d.Id).Select(d => new AuditDetailDto(d.Field, d.OldValue, d.NewValue)).ToList())).ToListAsync(ct);
        // People know a bill by its number, not by its internal ID.
        var ids = items.Where(a => a.EntityType == nameof(Bill)).Select(a => int.Parse(a.EntityId!, CultureInfo.InvariantCulture)).Distinct().ToList();
        if (ids.Count > 0)
        {
            var numbers = await db.Bills.Where(b => ids.Contains(b.Id)).ToDictionaryAsync(b => b.Id.ToString(CultureInfo.InvariantCulture), b => b.Number, ct);
            items = [.. items.Select(a => a.EntityType == nameof(Bill) ? a with { BillNumber = numbers.GetValueOrDefault(a.EntityId!) } : a)];
        }
        return new(items, total, page, size);
    }
}

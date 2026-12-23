using FluentValidation;
using Khayaal.Domain;
using Microsoft.EntityFrameworkCore;

namespace Khayaal.Application.Features;

public sealed record TableDto(int Id, int Number, bool IsDeleted);
public sealed record BookingDto(int Id, int TableId, int TableNumber, string CustomerName, DateTime StartUtc, DateTime EndUtc, string? Notes, bool IsCancelled, byte[] Version);
public sealed record SaveBooking(int TableId, string CustomerName, DateTimeOffset Start, DateTimeOffset End, string? Notes, byte[]? Version);

public sealed class BookingQuery : ListQuery
{
    public int? TableId { get; set; }
    public bool? Cancelled { get; set; }
}

public sealed class SaveBookingValidator : AbstractValidator<SaveBooking>
{
    public SaveBookingValidator()
    {
        RuleFor(x => x.TableId).GreaterThan(0);
        RuleFor(x => x.CustomerName).NotEmpty().MaximumLength(50);
        RuleFor(x => x.End).GreaterThan(x => x.Start).WithErrorCode("EndAfterStart");
        RuleFor(x => x.Notes).MaximumLength(200);
    }
}

public sealed class BookingService(IAppDb db, TimeProvider clock)
{
    public static readonly SortMap<Booking> Sort = new SortMap<Booking>("start", false, x => x.Id)
        .Add("start", x => x.StartUtc).Add("end", x => x.EndUtc).Add("table", x => x.Table.Number).Add("name", x => x.CustomerName);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<List<TableDto>> TablesAsync(bool? deleted, CancellationToken ct) =>
        db.Tables.AsNoTracking().DeletedOnly(deleted).OrderBy(t => t.Number).Select(t => new TableDto(t.Id, t.Number, t.IsDeleted)).ToListAsync(ct);

    /// <summary>Adds the lowest free number, as the original app did.</summary>
    public Task<Result<int>> AddTableAsync(CancellationToken ct) => db.LockedAsync<int>(DbLocks.Tables, async () =>
    {
        var used = (await db.Tables.Select(t => t.Number).ToListAsync(ct)).ToHashSet();
        var number = 1;
        while (used.Contains(number)) number++;
        var table = new DiningTable { Number = number };
        db.Tables.Add(table);
        var saved = await db.SaveAsync("table.number_taken", ct);
        return saved.Ok ? table.Id : saved.Error!;
    }, ct);

    public Task<Result<int>> DeleteTableAsync(int id, CancellationToken ct) => db.LockedAsync<int>(DbLocks.Tables, async () =>
    {
        var table = await db.Tables.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (table is null) return Error.NotFound("table");
        var upcoming = await db.Bookings.CountAsync(b => b.TableId == id && !b.IsCancelled && b.EndUtc > Now, ct);
        if (upcoming > 0) return Error.Conflict("table.has_bookings", new { count = upcoming });
        db.Tables.Remove(table);
        var saved = await db.SaveAsync(ct: ct);
        return saved.Ok ? id : saved.Error!;
    }, ct);

    public Task<Result<int>> RestoreTableAsync(int id, CancellationToken ct) => db.LockedAsync<int>(DbLocks.Tables, async () =>
    {
        var table = await db.Tables.WithDeleted().FirstOrDefaultAsync(t => t.Id == id && t.IsDeleted, ct);
        if (table is null) return Error.NotFound("table");
        table.IsDeleted = false;
        var saved = await db.SaveAsync("table.number_taken", ct);
        return saved.Ok ? id : saved.Error!;
    }, ct);

    public Task<PagedResult<BookingDto>> ListAsync(BookingQuery q, CancellationToken ct)
    {
        // Past bookings keep showing their table number after the table is archived.
        var rows = db.Bookings.AsNoTracking().WithDeleted().Where(b => !b.IsDeleted);
        if (q.Text is { } text) rows = rows.Where(b => b.CustomerName.Contains(text));
        if (q.TableId is { } table) rows = rows.Where(b => b.TableId == table);
        if (q.Cancelled is { } cancelled) rows = rows.Where(b => b.IsCancelled == cancelled);
        if (q.FromUtc is { } from) rows = rows.Where(b => b.EndUtc > from);
        if (q.ToUtc is { } to) rows = rows.Where(b => b.StartUtc < to);
        return rows.ToPageAsync(q, Sort, b => new BookingDto(b.Id, b.TableId, b.Table.Number, b.CustomerName, b.StartUtc, b.EndUtc, b.Notes, b.IsCancelled, b.RowVersion), ct);
    }

    public Task<Result<int>> CreateAsync(SaveBooking r, CancellationToken ct) => SaveAsync(null, r, ct);
    public Task<Result<int>> UpdateAsync(int id, SaveBooking r, CancellationToken ct) => SaveAsync(id, r, ct);

    public Task<Result<int>> CancelAsync(int id, CancellationToken ct) => db.LockedAsync<int>(DbLocks.Tables, async () =>
    {
        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (booking is null) return Error.NotFound("booking");
        if (booking.IsCancelled) return Error.Conflict("booking.cancelled");
        booking.IsCancelled = true;
        var saved = await db.SaveAsync(ct: ct);
        return saved.Ok ? id : saved.Error!;
    }, ct);

    private Task<Result<int>> SaveAsync(int? id, SaveBooking r, CancellationToken ct) => db.LockedAsync<int>(DbLocks.Tables, async () =>
    {
        DateTime start = r.Start.UtcDateTime, end = r.End.UtcDateTime;
        var booking = id is null ? null : await db.Bookings.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (id is not null && booking is null) return Error.NotFound("booking");
        if (booking?.IsCancelled == true) return Error.Conflict("booking.cancelled");
        if (booking?.StartUtc != start && start < Now) return new Error("booking.in_past");
        if (!await db.Tables.AnyAsync(t => t.Id == r.TableId, ct)) return Error.NotFound("table");

        var clashes = await db.Bookings.Where(b => b.Id != (id ?? 0) && b.TableId == r.TableId && !b.IsCancelled && b.StartUtc < end && start < b.EndUtc)
            .Select(b => new { b.CustomerName, b.StartUtc, b.EndUtc }).ToListAsync(ct);
        if (clashes.Count > 0) return Error.Conflict("booking.overlap", clashes);

        if (booking is null) db.Bookings.Add(booking = new Booking { CustomerName = "" });
        else if (r.Version is not null) db.ExpectVersion(booking, r.Version);
        (booking.TableId, booking.CustomerName, booking.StartUtc, booking.EndUtc, booking.Notes) =
            (r.TableId, Text.Clean(r.CustomerName), start, end, Text.CleanOrNull(r.Notes));
        var saved = await db.SaveAsync(ct: ct);
        return saved.Ok ? booking.Id : saved.Error!;
    }, ct);
}

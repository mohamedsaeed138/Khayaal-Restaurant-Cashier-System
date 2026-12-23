using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using Khayaal.Domain;
using Microsoft.EntityFrameworkCore;

namespace Khayaal.Application.Features;

public sealed record CreateBill(OrderDraft Order, decimal ExpectedTotal, PaymentMethod PaymentMethod, decimal? CashReceived, bool OverrideStock, string? ApprovalToken);
public sealed record VoidBill(string Reason, bool WasPrepared, string? ApprovalToken);
public sealed record Shortage(int MaterialId, string Material, string Unit, decimal Needed, decimal Available);
public sealed record SavedBill(int Id, int Number);
public sealed record BillDto(int Id, int Number, DateTime AtUtc, string CashierName, int? CashierId, decimal Total, string CurrencyCode, PaymentMethod PaymentMethod,
    bool IsVoided, DateTime? VoidedAtUtc, string? VoidReason, bool? WasPrepared, bool StockOverridden);
public sealed record BillLineDto(string ItemName, decimal UnitPrice, int Quantity, decimal LineTotal);
public sealed record BillDetailDto(BillDto Bill, decimal? CashReceived, decimal? ChangeDue, IReadOnlyList<BillLineDto> Lines);

public sealed class BillQuery : ListQuery
{
    public decimal? MinTotal { get; set; }
    public bool? Voided { get; set; }
}

public sealed class CreateBillValidator : AbstractValidator<CreateBill>
{
    public CreateBillValidator()
    {
        RuleFor(x => x.Order).NotNull().SetValidator(new OrderDraftValidator());
        RuleFor(x => x.PaymentMethod).IsInEnum();
        RuleFor(x => x.CashReceived).GreaterThanOrEqualTo(0).LessThan(1_000_000_000).PrecisionScale(18, 3, true);
    }
}

public sealed class VoidBillValidator : AbstractValidator<VoidBill>
{
    public VoidBillValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(200);
}

public static class ApprovalTargets
{
    public static string Bill(int id) => $"bill:{id}";

    /// <summary>Covers the exact contents, so an approval cannot be reused for a different order.</summary>
    public static string Order(OrderDraft order)
    {
        var text = $"{order.IdempotencyKey}|{string.Join(',', order.Merged().OrderBy(l => l.Key).Select(l => $"{l.Key}x{l.Value}"))}";
        return "order:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}

public sealed class BillService(IAppDb db, SettingsService settings, IApprovals approvals, ICurrentUser user, TimeProvider clock)
{
    public static readonly SortMap<Bill> Sort = new SortMap<Bill>("date", true, x => x.Id)
        .Add("date", x => x.CreatedAtUtc).Add("serial", x => x.Number).Add("total", x => x.Total).Add("user", x => x.CashierName);

    private IQueryable<Bill> Visible =>
        user.Can(Permissions.BillsViewAll) ? db.Bills.AsNoTracking() : db.Bills.AsNoTracking().Where(b => b.CreatedById == user.Id);

    private static readonly System.Linq.Expressions.Expression<Func<Bill, BillDto>> ToDto = b => new BillDto(b.Id, b.Number, b.CreatedAtUtc, b.CashierName, b.CreatedById,
        b.Total, b.CurrencyCode, b.PaymentMethod, b.IsVoided, b.VoidedAtUtc, b.VoidReason, b.WasPrepared, b.StockOverrideById != null);

    public async Task<PagedWithTotals<BillDto>> ListAsync(BillQuery q, CancellationToken ct)
    {
        var rows = Visible;
        if (q.Text is { } text) rows = int.TryParse(text, out var number) ? rows.Where(b => b.Number == number) : rows.Where(b => b.CashierName.Contains(text));
        if (q.MinTotal is { } min) rows = rows.Where(b => b.Total >= min);
        if (q.Voided is { } voided) rows = rows.Where(b => b.IsVoided == voided);
        if (q.FromUtc is { } from) rows = rows.Where(b => b.CreatedAtUtc >= from);
        if (q.ToUtc is { } to) rows = rows.Where(b => b.CreatedAtUtc < to);
        var totals = await rows.Where(b => !b.IsVoided).GroupBy(b => b.CurrencyCode)
            .Select(g => new MoneyTotal(g.Key, g.Sum(b => b.Total), g.Count())).ToListAsync(ct);
        return new(await rows.ToPageAsync(q, Sort, ToDto, ct), totals);
    }

    public async Task<Result<BillDetailDto>> GetAsync(int id, CancellationToken ct)
    {
        var bill = await Visible.Include(b => b.Lines).FirstOrDefaultAsync(b => b.Id == id, ct);
        if (bill is null) return Error.NotFound("bill");
        return new BillDetailDto(ToDto.Compile()(bill), bill.CashReceived, bill.ChangeDue,
            [.. bill.Lines.OrderBy(l => l.Id).Select(l => new BillLineDto(l.ItemName, l.UnitPrice, l.Quantity, l.LineTotal))]);
    }

    public async Task<Result<IReadOnlyList<Shortage>>> CheckAsync(OrderDraft order, CancellationToken ct)
    {
        var plan = await PlanAsync(order, track: false, ct);
        return plan.Ok ? plan.Value.Shortages : plan.Error!;
    }

    public async Task<Result<SavedBill>> CreateAsync(CreateBill r, CancellationToken ct)
    {
        var currency = await settings.CurrencyAsync(ct);
        return await db.LockedAsync<SavedBill>(DbLocks.Stock, async () =>
        {
            // A retry after a lost connection or a double click finds the first bill instead of making another.
            var existing = await db.Bills.AsNoTracking().Include(b => b.Lines).FirstOrDefaultAsync(b => b.IdempotencyKey == r.Order.IdempotencyKey, ct);
            if (existing is not null)
            {
                if (existing.CreatedById != user.Id) return Error.Conflict("order.key_used");
                // The first save went through unseen and the order was edited since: say so instead of dropping the edits.
                var same = existing.Lines.ToDictionary(l => l.MenuItemId, l => l.Quantity) is var sold && r.Order.Merged() is var wanted
                    && sold.Count == wanted.Count && sold.All(l => wanted.GetValueOrDefault(l.Key) == l.Value);
                var first = new SavedBill(existing.Id, existing.Number);
                return same ? first : Error.Conflict("order.already_saved", first);
            }

            var planned = await PlanAsync(r.Order, track: true, ct);
            if (!planned.Ok) return planned.Error!;
            var plan = planned.Value;

            var bill = new Bill
            {
                IdempotencyKey = r.Order.IdempotencyKey, CashierName = user.Name ?? "", CurrencyCode = currency.Code,
                PaymentMethod = r.PaymentMethod, CashReceived = r.PaymentMethod == PaymentMethod.Cash ? r.CashReceived : null,
            };
            foreach (var (item, quantity) in plan.Items) bill.AddLine(item, currency.Round(item.Price), quantity);
            if (bill.Total != r.ExpectedTotal) return Error.Conflict("order.price_changed", new { bill.Total });
            if (bill.CashReceived < bill.Total) return new Error("order.cash_too_low");

            if (plan.Shortages.Count > 0)
            {
                if (r.OverrideStock && user.Can(Permissions.StockOverride)) bill.StockOverrideById = user.Id;
                else if (r.ApprovalToken is { Length: > 0 } token)
                {
                    var approver = await approvals.ConsumeAsync(token, Permissions.StockOverride, ApprovalTargets.Order(r.Order), ct);
                    if (!approver.Ok) return approver.Error!;
                    bill.StockOverrideById = approver.Value;
                }
                else return Error.Conflict("order.not_enough_stock", plan.Shortages);
            }

            db.Bills.Add(bill);
            foreach (var (material, needed) in plan.Materials)
            {
                bill.Ingredients.Add(new BillIngredient { RawMaterialId = material.Id, Quantity = needed });
                db.StockMovements.Add(material.Move(-needed, StockMovementType.Sale, bill: bill));
            }
            bill.Number = await db.NextNumberAsync(NumberCounter.Bill, ct);
            var saved = await db.SaveAsync("order.key_used", ct);
            return saved.Ok ? new SavedBill(bill.Id, bill.Number) : saved.Error!;
        }, ct);
    }

    public Task<Result<int>> VoidAsync(int id, VoidBill r, CancellationToken ct) => db.LockedAsync<int>(DbLocks.Stock, async () =>
    {
        var seeAll = user.Can(Permissions.BillsViewAll);
        var bill = await db.Bills.Include(b => b.Ingredients).ThenInclude(i => i.RawMaterial).WithDeleted()
            .FirstOrDefaultAsync(b => b.Id == id && (seeAll || b.CreatedById == user.Id), ct);
        if (bill is null) return Error.NotFound("bill");
        if (bill.IsVoided) return Error.Conflict("bill.already_voided");

        int? approvedBy = null;
        if (!user.Can(Permissions.BillsVoid))
        {
            if (string.IsNullOrEmpty(r.ApprovalToken)) return new Error("approval.required", ErrorKind.Forbidden);
            var approver = await approvals.ConsumeAsync(r.ApprovalToken, Permissions.BillsVoid, ApprovalTargets.Bill(id), ct);
            if (!approver.Ok) return approver.Error!;
            approvedBy = approver.Value;
        }

        var voided = bill.Void(r.Reason.Trim(), r.WasPrepared, user.Id!.Value, approvedBy, clock.GetUtcNow().UtcDateTime);
        if (!voided.Ok) return voided.Error!;
        foreach (var used in bill.Ingredients)
        {
            db.StockMovements.Add(used.RawMaterial.Move(used.Quantity, StockMovementType.VoidReturn, r.Reason.Trim(), bill));
            // Cooked food cannot go back on the shelf: record it as returned, then wasted, so waste can be reported.
            if (r.WasPrepared) db.StockMovements.Add(used.RawMaterial.Move(-used.Quantity, StockMovementType.Waste, r.Reason.Trim(), bill));
        }
        var saved = await db.SaveAsync(ct: ct);
        return saved.Ok ? id : saved.Error!;
    }, ct);

    private sealed record Plan(List<(MenuItem Item, int Quantity)> Items, List<(RawMaterial Material, decimal Needed)> Materials, List<Shortage> Shortages);

    private async Task<Result<Plan>> PlanAsync(OrderDraft order, bool track, CancellationToken ct)
    {
        var wanted = order.Merged();
        var ids = wanted.Keys.ToList();
        var query = db.MenuItems.Include(i => i.Recipe).ThenInclude(r => r.RawMaterial).Where(i => ids.Contains(i.Id));
        var items = await (track ? query : query.AsNoTrackingWithIdentityResolution()).ToListAsync(ct);
        var missing = ids.Except(items.Select(i => i.Id)).ToList();
        if (missing.Count > 0) return Error.Conflict("order.item_unavailable", missing);

        var materials = items.SelectMany(i => i.Recipe.Select(r => (r.RawMaterial, Needed: r.QuantityNeeded * wanted[i.Id])))
            .GroupBy(x => x.RawMaterial.Id).Select(g => (g.First().RawMaterial, g.Sum(x => x.Needed))).OrderBy(x => x.RawMaterial.Id).ToList();
        var shortages = materials.Where(m => m.RawMaterial.Quantity < m.Item2)
            .Select(m => new Shortage(m.RawMaterial.Id, m.RawMaterial.Name, m.RawMaterial.Unit, m.Item2, m.RawMaterial.Quantity)).ToList();
        return new Plan([.. ids.Select(id => (items.First(i => i.Id == id), wanted[id]))], materials, shortages);
    }
}

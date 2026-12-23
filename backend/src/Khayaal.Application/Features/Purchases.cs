using FluentValidation;
using Khayaal.Domain;
using Microsoft.EntityFrameworkCore;

namespace Khayaal.Application.Features;

public sealed record PurchaseDto(int Id, DateTime AtUtc, string Material, string Category, decimal Quantity, string Unit, decimal UnitPrice, decimal Total,
    string CurrencyCode, string BuyerName, string? Notes, bool IsReversed, DateTime? ReversedAtUtc, string? ReversalReason);
public sealed record CreatePurchase(int RawMaterialId, decimal Quantity, decimal UnitPrice, string? Notes);
public sealed record ReasonRequest(string Reason);
public sealed record MoneyTotal(string CurrencyCode, decimal Total, int Count);
public sealed record PagedWithTotals<T>(PagedResult<T> Page, IReadOnlyList<MoneyTotal> Totals);

public sealed class CreatePurchaseValidator : AbstractValidator<CreatePurchase>
{
    public CreatePurchaseValidator()
    {
        RuleFor(x => x.RawMaterialId).GreaterThan(0);
        RuleFor(x => x.Quantity).GreaterThan(0).LessThan(1_000_000).PrecisionScale(18, 3, true);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0).LessThan(1_000_000).PrecisionScale(18, 3, true);
        RuleFor(x => x.Notes).MaximumLength(200);
    }
}

public sealed class ReasonRequestValidator : AbstractValidator<ReasonRequest>
{
    public ReasonRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(200);
}

public sealed class PurchaseService(IAppDb db, SettingsService settings, ICurrentUser user, TimeProvider clock)
{
    public static readonly SortMap<Purchase> Sort = new SortMap<Purchase>("date", true, x => x.Id)
        .Add("date", x => x.CreatedAtUtc).Add("material", x => x.MaterialName).Add("quantity", x => x.Quantity).Add("total", x => x.Total);

    public async Task<PagedWithTotals<PurchaseDto>> ListAsync(ListQuery q, CancellationToken ct)
    {
        var rows = db.Purchases.AsNoTracking().WithDeleted();
        if (q.Text is { } text) rows = rows.Where(p => p.MaterialName.Contains(text));
        if (q.CategoryFilter is { } category) rows = rows.Where(p => p.MaterialCategory == category);
        if (q.FromUtc is { } from) rows = rows.Where(p => p.CreatedAtUtc >= from);
        if (q.ToUtc is { } to) rows = rows.Where(p => p.CreatedAtUtc < to);
        var totals = await rows.Where(p => !p.IsReversed).GroupBy(p => p.CurrencyCode)
            .Select(g => new MoneyTotal(g.Key, g.Sum(p => p.Total), g.Count())).ToListAsync(ct);
        var page = await rows.ToPageAsync(q, Sort, p => new PurchaseDto(p.Id, p.CreatedAtUtc, p.MaterialName, p.MaterialCategory, p.Quantity, p.RawMaterial.Unit,
            p.UnitPrice, p.Total, p.CurrencyCode, p.BuyerName, p.Notes, p.IsReversed, p.ReversedAtUtc, p.ReversalReason), ct);
        return new(page, totals);
    }

    public async Task<Result<int>> CreateAsync(CreatePurchase r, CancellationToken ct)
    {
        var currency = await settings.CurrencyAsync(ct);
        return await db.LockedAsync<int>(DbLocks.Stock, async () =>
        {
            var material = await db.RawMaterials.FirstOrDefaultAsync(m => m.Id == r.RawMaterialId, ct);
            if (material is null) return Error.NotFound("material");
            var purchase = new Purchase
            {
                RawMaterialId = material.Id, MaterialName = material.Name, MaterialCategory = material.Category,
                Quantity = r.Quantity, UnitPrice = r.UnitPrice, Total = currency.Round(r.Quantity * r.UnitPrice),
                CurrencyCode = currency.Code, BuyerName = user.Name ?? "", Notes = Text.CleanOrNull(r.Notes),
            };
            db.Purchases.Add(purchase);
            db.StockMovements.Add(material.Move(r.Quantity, StockMovementType.Purchase, purchase: purchase));
            var saved = await db.SaveAsync(ct: ct);
            return saved.Ok ? purchase.Id : saved.Error!;
        }, ct);
    }

    public Task<Result<int>> ReverseAsync(int id, string reason, CancellationToken ct) => db.LockedAsync<int>(DbLocks.Stock, async () =>
    {
        var purchase = await db.Purchases.WithDeleted().Include(p => p.RawMaterial).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (purchase is null) return Error.NotFound("purchase");
        if (purchase.IsReversed) return Error.Conflict("purchase.already_reversed");
        if (purchase.RawMaterial.Quantity < purchase.Quantity)
            return Error.Conflict("purchase.stock_used", new { available = purchase.RawMaterial.Quantity, purchase.Quantity });
        (purchase.IsReversed, purchase.ReversedAtUtc, purchase.ReversedById, purchase.ReversalReason) =
            (true, clock.GetUtcNow().UtcDateTime, user.Id, reason.Trim());
        db.StockMovements.Add(purchase.RawMaterial.Move(-purchase.Quantity, StockMovementType.PurchaseReversal, reason.Trim(), purchase: purchase));
        var saved = await db.SaveAsync(ct: ct);
        return saved.Ok ? id : saved.Error!;
    }, ct);
}

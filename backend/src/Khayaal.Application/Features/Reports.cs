using Khayaal.Domain;
using Microsoft.EntityFrameworkCore;

namespace Khayaal.Application.Features;

public sealed class BestSaleDto
{
    public int MenuItemId { get; init; }
    public string Item { get; init; } = "";
    public string Category { get; init; } = "";
    public string? PhotoName { get; init; }
    public int Quantity { get; init; }
    public decimal Total { get; init; }
    public DateTime FirstSaleUtc { get; init; }
    public DateTime LastSaleUtc { get; init; }
    public bool IsDeleted { get; init; }
}

public sealed record BestSalesReport(PagedResult<BestSaleDto> Page, string CurrencyCode, int TotalQuantity, decimal Total, IReadOnlyList<string> Currencies);

public sealed class BestSalesQuery : ListQuery
{
    public string? Currency { get; set; }
}

public sealed class ReportService(IAppDb db, SettingsService settings)
{
    public static readonly SortMap<BestSaleDto> Sort = new SortMap<BestSaleDto>("total", true, x => x.MenuItemId)
        .Add("total", x => x.Total).Add("quantity", x => x.Quantity).Add("item", x => x.Item).Add("category", x => x.Category)
        .Add("firstSale", x => x.FirstSaleUtc).Add("lastSale", x => x.LastSaleUtc);

    public async Task<BestSalesReport> BestSalesAsync(BestSalesQuery q, CancellationToken ct)
    {
        var currency = Currency.Find(q.Currency ?? "")?.Code ?? (await settings.CurrencyAsync(ct)).Code;
        var lines = db.BillLines.AsNoTracking().Where(l => !l.Bill.IsVoided && l.Bill.CurrencyCode == currency);
        if (q.FromUtc is { } from) lines = lines.Where(l => l.Bill.CreatedAtUtc >= from);
        if (q.ToUtc is { } to) lines = lines.Where(l => l.Bill.CreatedAtUtc < to);

        var sales = lines.Select(l => new { l.MenuItemId, l.Quantity, l.LineTotal, l.Bill.CreatedAtUtc }).GroupBy(l => l.MenuItemId)
            .Select(g => new { Id = g.Key, Quantity = g.Sum(x => x.Quantity), Total = g.Sum(x => x.LineTotal), First = g.Min(x => x.CreatedAtUtc), Last = g.Max(x => x.CreatedAtUtc) });
        var items = db.MenuItems.WithDeleted();
        if (q.Text is { } text) items = items.Where(i => i.Name.Contains(text));
        if (q.CategoryFilter is { } category) items = items.Where(i => i.Category == category);
        var rows = sales.Join(items, s => s.Id, i => i.Id, (s, i) => new BestSaleDto
        {
            MenuItemId = i.Id, Item = i.Name, Category = i.Category, PhotoName = i.PhotoName, Quantity = s.Quantity, Total = s.Total,
            FirstSaleUtc = s.First, LastSaleUtc = s.Last, IsDeleted = i.IsDeleted,
        });

        var page = await rows.ToPageAsync(q, Sort, r => r, ct);
        var quantity = await rows.SumAsync(r => r.Quantity, ct);
        var total = await rows.SumAsync(r => r.Total, ct);
        var used = await db.Bills.Select(b => b.CurrencyCode).Distinct().OrderBy(c => c).ToListAsync(ct);
        return new(page, currency, quantity, total, used);
    }
}

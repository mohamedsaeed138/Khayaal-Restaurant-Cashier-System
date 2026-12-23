using System.Globalization;
using Khayaal.Api.Http;
using Khayaal.Application;
using Khayaal.Application.Features;

namespace Khayaal.Api.Endpoints;

/// <summary>The same filters as the matching list, without paging. "lang" picks the headers, "offset" is the browser's time zone in minutes.</summary>
public static class ExportEndpoints
{
    private static readonly Dictionary<string, string> Ar = new()
    {
        ["Raw Materials"] = "المواد الخام", ["Relations"] = "العلاقات", ["Bills"] = "الفواتير", ["Purchases"] = "المشتريات", ["Bookings"] = "الحجوزات", ["Best Sales"] = "الأكثر مبيعا",
        ["Name"] = "الاسم", ["Category"] = "القسم", ["Quantity"] = "الكمية", ["Unit"] = "الوحدة", ["Low stock limit"] = "حد التنبيه", ["Item"] = "الصنف", ["Material"] = "المادة الخام",
        ["Quantity needed"] = "الكمية المطلوبة", ["Serial"] = "الرقم التسلسلي", ["User"] = "المستخدم", ["Total"] = "المجموع", ["Currency"] = "العملة", ["Payment"] = "الدفع", ["Date"] = "التاريخ",
        ["Status"] = "الحالة", ["Reason"] = "السبب", ["Unit price"] = "سعر الوحدة", ["Notes"] = "ملاحظات", ["Table"] = "الطاولة", ["Customer"] = "العميل", ["From"] = "من", ["To"] = "إلى",
        ["First sale"] = "أول بيع", ["Last sale"] = "آخر بيع", ["Cash"] = "نقدا", ["Card"] = "بطاقة", ["Voided"] = "ملغاة", ["Active"] = "سارية", ["Reversed"] = "معكوسة", ["Cancelled"] = "ملغى",
    };

    public static void MapExports(this RouteGroupBuilder api)
    {
        var export = api.MapGroup("/export").RequirePermission(Permissions.Export);
        export.MapGet("/materials", async ([AsParameters] MaterialQuery q, [AsParameters] Format f, MaterialService s, IExcelExporter x, CancellationToken ct) =>
            f.File(x, "Raw Materials", ["Name", "Category", "Quantity", "Unit", "Low stock limit"],
                await s.ListAsync((MaterialQuery)q.ForExport(), ct), m => [m.Name, m.Category, m.Quantity, m.Unit, m.LowStockThreshold]));
        export.MapGet("/recipes", async ([AsParameters] RecipeQuery q, [AsParameters] Format f, RecipeService s, IExcelExporter x, CancellationToken ct) =>
            f.File(x, "Relations", ["Item", "Material", "Quantity needed", "Unit"],
                await s.ListAsync((RecipeQuery)q.ForExport(), ct), r => [r.Item, r.Material, r.QuantityNeeded, r.Unit]));
        export.MapGet("/bills", async ([AsParameters] BillQuery q, [AsParameters] Format f, BillService s, IExcelExporter x, CancellationToken ct) =>
            f.File(x, "Bills", ["Serial", "User", "Total", "Currency", "Payment", "Date", "Status", "Reason"],
                (await s.ListAsync((BillQuery)q.ForExport(), ct)).Page, b => [b.Number, b.CashierName, b.Total, b.CurrencyCode, f.T(b.PaymentMethod.ToString()), f.Local(b.AtUtc), f.T(b.IsVoided ? "Voided" : "Active"), b.VoidReason]));
        export.MapGet("/purchases", async ([AsParameters] ListQuery q, [AsParameters] Format f, PurchaseService s, IExcelExporter x, CancellationToken ct) =>
            f.File(x, "Purchases", ["Material", "Category", "Quantity", "Unit", "Unit price", "Total", "Currency", "User", "Date", "Notes", "Status"],
                (await s.ListAsync(q.ForExport(), ct)).Page, p => [p.Material, p.Category, p.Quantity, p.Unit, p.UnitPrice, p.Total, p.CurrencyCode, p.BuyerName, f.Local(p.AtUtc), p.Notes, f.T(p.IsReversed ? "Reversed" : "Active")]));
        export.MapGet("/bookings", async ([AsParameters] BookingQuery q, [AsParameters] Format f, BookingService s, IExcelExporter x, CancellationToken ct) =>
            f.File(x, "Bookings", ["Table", "Customer", "From", "To", "Notes", "Status"],
                await s.ListAsync((BookingQuery)q.ForExport(), ct), b => [b.TableNumber, b.CustomerName, f.Local(b.StartUtc), f.Local(b.EndUtc), b.Notes, f.T(b.IsCancelled ? "Cancelled" : "Active")]));
        export.MapGet("/best-sales", async ([AsParameters] BestSalesQuery q, [AsParameters] Format f, ReportService s, IExcelExporter x, CancellationToken ct) =>
        {
            var report = await s.BestSalesAsync((BestSalesQuery)q.ForExport(), ct);
            return f.File(x, "Best Sales", ["Item", "Category", "Quantity", "Total", "Currency", "First sale", "Last sale"],
                report.Page, r => [r.Item, r.Category, r.Quantity, r.Total, report.CurrencyCode, f.Local(r.FirstSaleUtc), f.Local(r.LastSaleUtc)]);
        });
    }

    public sealed class Format
    {
        public string? Lang { get; set; }
        public int? Offset { get; set; }

        internal string T(string text) => Lang == "ar" ? Ar[text] : text;
        internal DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc.AddMinutes(-Math.Clamp(Offset ?? 0, -900, 900)), DateTimeKind.Unspecified);
        internal IResult File<TRow>(IExcelExporter exporter, string name, string[] headers, PagedResult<TRow> page, Func<TRow, object?[]> row) =>
            // An incomplete file that looks complete is worse than none.
            page.TotalCount > page.Items.Count ? ((Domain.Result)new Domain.Error("export.too_many", Data: new { page.TotalCount, limit = ListQuery.ExportSize })).ToHttp()
            : Results.File(exporter.Export(T(name), Lang == "ar", [.. headers.Select(T)], page.Items.Select(row)), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"{name.Replace(' ', '-').ToLowerInvariant()}-{Local(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.xlsx");
    }
}

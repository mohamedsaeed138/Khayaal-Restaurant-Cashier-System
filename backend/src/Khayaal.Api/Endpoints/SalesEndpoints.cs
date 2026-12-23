using Khayaal.Api.Http;
using Khayaal.Application;
using Khayaal.Application.Features;

namespace Khayaal.Api.Endpoints;

public static class SalesEndpoints
{
    public static void MapSales(this RouteGroupBuilder api)
    {
        api.MapPost("/orders/check", async (OrderDraft r, BillService s, CancellationToken ct) => (await s.CheckAsync(r, ct)).ToHttp()).RequirePermission(Permissions.BillsCreate);

        var bills = api.MapGroup("/bills");
        bills.MapGet("/", ([AsParameters] BillQuery q, BillService s, CancellationToken ct) => s.ListAsync(q, ct)).RequirePermission(Permissions.BillsViewOwn);
        bills.MapGet("/{id:int}", async (int id, BillService s, CancellationToken ct) => (await s.GetAsync(id, ct)).ToHttp()).RequirePermission(Permissions.BillsViewOwn);
        bills.MapPost("/", async (CreateBill r, BillService s, CancellationToken ct) => (await s.CreateAsync(r, ct)).ToHttp()).RequirePermission(Permissions.BillsCreate);
        // Everyone may ask; the service demands either the void permission or a manager's approval.
        bills.MapPost("/{id:int}/void", async (int id, VoidBill r, BillService s, CancellationToken ct) => (await s.VoidAsync(id, r, ct)).ToHttp()).RequirePermission(Permissions.BillsRequestVoid);

        var purchases = api.MapGroup("/purchases").RequirePermission(Permissions.PurchasesManage);
        purchases.MapGet("/", ([AsParameters] ListQuery q, PurchaseService s, CancellationToken ct) => s.ListAsync(q, ct));
        purchases.MapPost("/", async (CreatePurchase r, PurchaseService s, CancellationToken ct) => (await s.CreateAsync(r, ct)).ToHttp());
        purchases.MapPost("/{id:int}/reverse", async (int id, ReasonRequest r, PurchaseService s, CancellationToken ct) => (await s.ReverseAsync(id, r.Reason, ct)).ToHttp());

        var tables = api.MapGroup("/tables");
        tables.MapGet("/", (bool? deleted, BookingService s, CancellationToken ct) => s.TablesAsync(deleted, ct)).RequirePermission(Permissions.BookingsManage);
        tables.MapPost("/", async (BookingService s, CancellationToken ct) => (await s.AddTableAsync(ct)).ToHttp()).RequirePermission(Permissions.TablesManage);
        tables.MapDelete("/{id:int}", async (int id, BookingService s, CancellationToken ct) => (await s.DeleteTableAsync(id, ct)).ToHttp()).RequirePermission(Permissions.TablesManage);
        tables.MapPost("/{id:int}/restore", async (int id, BookingService s, CancellationToken ct) => (await s.RestoreTableAsync(id, ct)).ToHttp()).RequirePermission(Permissions.Restore);

        var bookings = api.MapGroup("/bookings").RequirePermission(Permissions.BookingsManage);
        bookings.MapGet("/", ([AsParameters] BookingQuery q, BookingService s, CancellationToken ct) => s.ListAsync(q, ct));
        bookings.MapPost("/", async (SaveBooking r, BookingService s, CancellationToken ct) => (await s.CreateAsync(r, ct)).ToHttp());
        bookings.MapPut("/{id:int}", async (int id, SaveBooking r, BookingService s, CancellationToken ct) => (await s.UpdateAsync(id, r, ct)).ToHttp());
        bookings.MapPost("/{id:int}/cancel", async (int id, BookingService s, CancellationToken ct) => (await s.CancelAsync(id, ct)).ToHttp());

        api.MapGet("/reports/best-sales", ([AsParameters] BestSalesQuery q, ReportService s, CancellationToken ct) => s.BestSalesAsync(q, ct)).RequirePermission(Permissions.ReportsView);
    }
}

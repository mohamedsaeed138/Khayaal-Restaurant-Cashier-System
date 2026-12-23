using Khayaal.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Khayaal.Tests;

public class SalesTests(AppFixture app) : IClassFixture<AppFixture>
{
    private Task<int> Number(int bill) => app.Db(db => db.Bills.Where(b => b.Id == bill).Select(b => b.Number).SingleAsync());

    [Fact]
    public async Task A_sale_takes_stock_and_keeps_its_own_names_and_prices()
    {
        var manager = await app.SignIn("manager");
        var (material, item) = await app.Sellable(manager, 5, 0.5m, 20);
        var bill = (await manager.Sell(item, 2, 40, cash: 50)).Id;
        Assert.Equal(4, await app.Stock(material));

        Assert.Equal(204, (await manager.Put($"menu/{item}", new { name = AppFixture.Unique("Renamed"), category = "Test", price = 99 })).Status);
        var detail = (await manager.Get($"bills/{bill}")).Body!;
        Assert.StartsWith("Item", (string)detail["lines"]![0]!["itemName"]!);
        Assert.Equal((20m, 40m, 10m), ((decimal)detail["lines"]![0]!["unitPrice"]!, (decimal)detail["bill"]!["total"]!, (decimal)detail["changeDue"]!));
    }

    [Fact]
    public async Task Two_tills_selling_the_last_stock_make_one_bill()
    {
        var manager = await app.SignIn("manager");
        var (material, item) = await app.Sellable(manager, 1, 1);
        var tills = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => app.SignIn("cashier")));
        var replies = await Task.WhenAll(tills.Select(t => t.Sell(item, 1, 10)));
        Assert.Single(replies, r => r.Status == 200);
        Assert.All(replies.Where(r => r.Status != 200), r => Assert.Equal("order.not_enough_stock", r.Code));
        Assert.Equal(0, await app.Stock(material));
    }

    [Fact]
    public async Task Saving_the_same_order_many_times_makes_one_bill()
    {
        var manager = await app.SignIn("manager");
        var (material, item) = await app.Sellable(manager, 10, 1);
        var key = Guid.NewGuid();
        var replies = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => manager.Sell(item, 1, 10, key)));
        Assert.Single(replies.Select(r => r.Id).Distinct());
        Assert.Equal(9, await app.Stock(material));

        var edited = await manager.Sell(item, 2, 20, key);
        Assert.Equal(("order.already_saved", replies[0].Id), (edited.Code, (int)edited.Body!["data"]!["id"]!));
        Assert.Equal(9, await app.Stock(material));

        var other = await app.SignIn("cashier");
        Assert.Equal("order.key_used", (await other.Sell(item, 1, 10, key)).Code);
    }

    [Fact]
    public async Task The_server_decides_the_price()
    {
        var manager = await app.SignIn("manager");
        var (material, item) = await app.Sellable(manager, 10, 1, 30);
        var reply = await manager.Sell(item, 1, 1);
        Assert.Equal((409, "order.price_changed", 30m), (reply.Status, reply.Code, (decimal)reply.Body!["data"]!["total"]!));
        Assert.Equal("order.cash_too_low", (await manager.Sell(item, 1, 30, cash: 29)).Code);
        Assert.Equal(10, await app.Stock(material));
    }

    [Theory]
    [InlineData(false, 5, 5)]
    [InlineData(true, 3, 5)]
    public async Task A_void_returns_what_the_sale_used_unless_the_food_was_made(bool prepared, decimal stockAfter, decimal stockBefore)
    {
        var manager = await app.SignIn("manager");
        var (material, item) = await app.Sellable(manager, stockBefore, 1);
        var bill = (await manager.Sell(item, 2, 20)).Id;
        // Changing the recipe afterwards must not change what comes back.
        var recipe = (await manager.Get($"recipes?menuItemId={item}")).Items[0]!;
        Assert.Equal(200, (await manager.Put($"recipes/{(int)recipe["id"]!}", new { menuItemId = item, rawMaterialId = material, quantityNeeded = 3 })).Status);

        Assert.Equal(200, (await manager.Post($"bills/{bill}/void", new { reason = "Mistake", wasPrepared = prepared })).Status);
        Assert.Equal(stockAfter, await app.Stock(material));
        Assert.Equal("bill.already_voided", (await manager.Post($"bills/{bill}/void", new { reason = "Again", wasPrepared = false })).Code);
        Assert.Equal(stockAfter, await app.Stock(material));

        var waste = await app.Db(db => db.StockMovements.Where(m => m.BillId == bill && m.Type == StockMovementType.Waste).SumAsync(m => m.Change));
        Assert.Equal(prepared ? -2 : 0, waste);
        Assert.Empty((await manager.Get($"reports/best-sales?search={Uri.EscapeDataString((string)recipe["item"]!)}")).Items);
        var listed = (await manager.Get($"bills?search={await Number(bill)}")).Body!;
        Assert.True((bool)listed["page"]!["items"]![0]!["isVoided"]!);
        Assert.Empty(listed["totals"]!.AsArray());
    }

    [Fact]
    public async Task Two_people_voiding_one_bill_return_stock_once()
    {
        var manager = await app.SignIn("manager");
        var owner = await app.SignIn("owner");
        var (material, item) = await app.Sellable(manager, 5, 1);
        var bill = (await manager.Sell(item, 1, 10)).Id;
        var body = new { reason = "Mistake", wasPrepared = false };
        var replies = await Task.WhenAll(manager.Post($"bills/{bill}/void", body), owner.Post($"bills/{bill}/void", body));
        Assert.Equal([200, 409], replies.Select(r => r.Status).Order());
        Assert.Equal(5, await app.Stock(material));
    }

    [Fact]
    public async Task A_cashier_needs_an_approval_for_that_exact_bill_and_only_once()
    {
        var manager = await app.SignIn("manager");
        var cashier = await app.SignIn("cashier");
        var (_, item) = await app.Sellable(manager, 9, 1);
        int first = (await cashier.Sell(item, 1, 10)).Id, second = (await cashier.Sell(item, 1, 10)).Id;
        object Ask(string user, string password, int bill) => new { userName = user, password, action = "Bills.Void", billId = bill };
        Task<Reply> Void(int bill, string? token) => cashier.Post($"bills/{bill}/void", new { reason = "Mistake", wasPrepared = false, approvalToken = token });

        Assert.Equal((403, "approval.required"), (await Void(first, null)) is var r ? (r.Status, r.Code) : default);
        Assert.Equal("auth.invalid", (await cashier.Post("approvals", Ask("manager", "wrong-password", first))).Code);
        Assert.Equal("approval.not_allowed", (await cashier.Post("approvals", Ask("cashier", AppFixture.Password, first))).Code);

        var token = (string)(await cashier.Post("approvals", Ask("manager", AppFixture.Password, first))).Body!["token"]!;
        Assert.Equal("approval.invalid", (await Void(second, token)).Code);
        Assert.Equal(200, (await Void(first, token)).Status);
        Assert.Equal("approval.invalid", (await Void(second, token)).Code);

        var log = await app.Db(db => db.AuditLogs.SingleAsync(a => a.Action == "Void" && a.EntityId == first.ToString()));
        Assert.Equal("Karim Cashier", log.UserName);
        Assert.NotNull(log.ApprovedById);
        // The cashier is still the one signed in.
        Assert.Equal("cashier", (string?)(await cashier.Get("auth/session")).Body!["user"]!["userName"]);
    }

    [Fact]
    public async Task Selling_without_enough_stock_needs_a_manager_and_is_recorded()
    {
        var manager = await app.SignIn("manager");
        var cashier = await app.SignIn("cashier");
        var (material, item) = await app.Sellable(manager, 1, 1);
        var key = Guid.NewGuid();
        var refused = await cashier.Sell(item, 3, 30, key, overrideStock: true);
        Assert.Equal("order.not_enough_stock", refused.Code);
        Assert.Equal((3m, 1m), ((decimal)refused.Body!["data"]![0]!["needed"]!, (decimal)refused.Body["data"]![0]!["available"]!));

        var token = (string)(await cashier.Post("approvals", new { userName = "owner", password = AppFixture.Password, action = "Bills.StockOverride", order = Api.Order(key, (item, 3)) })).Body!["token"]!;
        Assert.Equal("approval.invalid", (await cashier.Sell(item, 4, 40, key, approvalToken: token)).Code);
        var bill = (await cashier.Sell(item, 3, 30, key, approvalToken: token)).Id;
        Assert.Equal(-2, await app.Stock(material));
        Assert.True((bool)(await cashier.Get($"bills/{bill}")).Body!["bill"]!["stockOverridden"]!);
        Assert.Equal(200, (await manager.Sell(item, 1, 10, overrideStock: true)).Status);
    }

    [Fact]
    public async Task Archived_items_cannot_be_sold_but_stay_on_bills_and_reports()
    {
        var manager = await app.SignIn("manager");
        var (_, item) = await app.Sellable(manager, 5, 1);
        var bill = (await manager.Sell(item, 1, 10)).Id;
        Assert.Equal(204, (await manager.Delete($"menu/{item}")).Status);
        Assert.Equal("order.item_unavailable", (await manager.Sell(item, 1, 10)).Code);
        Assert.Single((await manager.Get($"bills/{bill}")).Body!["lines"]!.AsArray());
        Assert.Contains((await manager.Get("reports/best-sales?pageSize=100")).Items, i => (int)i!["menuItemId"]! == item && (bool)i["isDeleted"]!);
    }

    [Fact]
    public async Task Best_sales_counts_pieces_and_puts_the_highest_first()
    {
        var manager = await app.SignIn("manager");
        var (_, small) = await app.Sellable(manager, 50, 1, 1);
        var (_, big) = await app.Sellable(manager, 50, 1, 500);
        await manager.Sell(small, 7, 7);
        await manager.Sell(big, 2, 1000);
        var rows = (await manager.Get("reports/best-sales?category=Test&pageSize=100")).Items;
        Assert.Equal(big, (int)rows[0]!["menuItemId"]!);
        Assert.Equal(7, (int)rows.Single(r => (int)r!["menuItemId"]! == small)!["quantity"]!);
    }
}

public class ApprovalExpiryTests(AppFixture app) : IClassFixture<AppFixture>
{
    [Fact]
    public async Task An_approval_expires_after_two_minutes()
    {
        var cashier = await app.SignIn("cashier");
        var bill = (await cashier.Sell(1, 1, 35)).Id;
        var token = (string)(await cashier.Post("approvals", new { userName = "manager", password = AppFixture.Password, action = "Bills.Void", billId = bill })).Body!["token"]!;
        app.Clock.Offset = TimeSpan.FromSeconds(121);
        Assert.Equal("approval.invalid", (await cashier.Post($"bills/{bill}/void", new { reason = "Late", wasPrepared = false, approvalToken = token })).Code);
    }

    [Fact]
    public async Task Changing_the_currency_converts_nothing_and_never_mixes_totals()
    {
        var owner = await app.SignIn("owner");
        await owner.Sell(1, 1, 35);
        Assert.Equal("validation", (await owner.Put("settings", new { currencyCode = "XXX" })).Code);
        Assert.Equal(204, (await owner.Put("settings", new { currencyCode = "KWD" })).Status);
        await owner.Sell(1, 2, 70);
        var totals = (await owner.Get("bills")).Body!["totals"]!.AsArray();
        Assert.Equal(["EGP", "KWD"], totals.Select(t => (string)t!["currencyCode"]!).Order());
        var report = (await owner.Get("reports/best-sales")).Body!;
        Assert.Equal(("KWD", 70m), ((string)report["currencyCode"]!, (decimal)report["total"]!));
        Assert.Equal(204, (await owner.Put("settings", new { currencyCode = "EGP" })).Status);
    }
}

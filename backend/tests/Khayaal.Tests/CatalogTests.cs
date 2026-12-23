using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using Xunit;

namespace Khayaal.Tests;

public class CatalogTests(AppFixture app) : IClassFixture<AppFixture>
{
    [Fact]
    public async Task A_material_in_a_recipe_cannot_be_archived()
    {
        var manager = await app.SignIn("manager");
        var (material, item) = await app.Sellable(manager, 1, 1);
        Assert.Equal("material.in_recipe", (await manager.Delete($"materials/{material}")).Code);
        var recipe = (int)(await manager.Get($"recipes?menuItemId={item}")).Items[0]!["id"]!;
        Assert.Equal(200, (await manager.Delete($"recipes/{recipe}")).Status);
        Assert.Equal(200, (await manager.Delete($"materials/{material}")).Status);
        Assert.Equal("material.not_found", (await manager.Post($"recipes/{recipe}/restore")).Code);
    }

    [Fact]
    public async Task An_archived_name_can_be_reused_and_then_blocks_the_restore()
    {
        var manager = await app.SignIn("manager");
        var name = AppFixture.Unique("Reuse");
        var body = new { name, category = "Test", price = 5 };
        var first = (await manager.Post("menu", body)).Id;
        Assert.Equal("menu.name_taken", (await manager.Post("menu", body with { name = $"  {name.Replace(" ", "   ")} " })).Code);
        await manager.Delete($"menu/{first}");
        Assert.DoesNotContain((await manager.Get("menu?pageSize=100")).Items, i => (int)i!["id"]! == first);
        Assert.Contains((await manager.Get("menu?pageSize=100&deleted=true")).Items, i => (int)i!["id"]! == first);
        var second = (await manager.Post("menu", body)).Id;
        Assert.Equal("menu.name_taken", (await manager.Post($"menu/{first}/restore")).Code);
        await manager.Delete($"menu/{second}");
        Assert.Equal(204, (await manager.Post($"menu/{first}/restore")).Status);
    }

    [Fact]
    public async Task A_stale_edit_is_refused()
    {
        var manager = await app.SignIn("manager");
        var name = AppFixture.Unique("Stale");
        var id = (await manager.Post("menu", new { name, category = "Test", price = 5 })).Id;
        var version = (string)(await manager.Get($"menu?search={Uri.EscapeDataString(name)}")).Items[0]!["version"]!;
        Assert.Equal(204, (await manager.Put($"menu/{id}", new { name, category = "Test", price = 6, version })).Status);
        Assert.Equal("changed_by_other", (await manager.Put($"menu/{id}", new { name, category = "Test", price = 7, version })).Code);
    }

    [Fact]
    public async Task A_purchase_adds_stock_and_can_be_reversed_only_while_it_is_unused()
    {
        var manager = await app.SignIn("manager");
        var (material, item) = await app.Sellable(manager, 0, 1);
        var bought = (await manager.Post("purchases", new { rawMaterialId = material, quantity = 4, unitPrice = 2.5 })).Id;
        Assert.Equal(4, await app.Stock(material));
        await manager.Sell(item, 1, 10);
        Assert.Equal("purchase.stock_used", (await manager.Post($"purchases/{bought}/reverse", new { reason = "Wrong" })).Code);

        var extra = (await manager.Post("purchases", new { rawMaterialId = material, quantity = 2, unitPrice = 3 })).Id;
        Assert.Equal(200, (await manager.Post($"purchases/{extra}/reverse", new { reason = "Wrong" })).Status);
        Assert.Equal("purchase.already_reversed", (await manager.Post($"purchases/{extra}/reverse", new { reason = "Wrong" })).Code);
        Assert.Equal(3, await app.Stock(material));
        // Stock always equals the sum of its movements.
        Assert.Equal(3, await app.Db(db => db.StockMovements.Where(m => m.RawMaterialId == material).SumAsync(m => m.Change)));
        Assert.Equal(10, (decimal)(await manager.Get("purchases")).Body!["totals"]![0]!["total"]!);
    }

    [Fact]
    public async Task All_material_filters_work_together()
    {
        var manager = await app.SignIn("manager");
        foreach (var (name, category, stock) in new[] { ("Zed A", "One", 5), ("Zed B", "Two", 5), ("Zed C", "One", 50) })
        {
            var id = (await manager.Post("materials", new { name, category, unit = "kg", lowStockThreshold = 6 })).Id;
            await manager.Post($"materials/{id}/adjust", new { newQuantity = stock, reason = "count" });
        }
        var rows = (await manager.Get("materials?search=zed&category=One&maxQuantity=10&sortBy=quantity&sortDir=desc")).Items;
        Assert.Equal("Zed A", (string)Assert.Single(rows)!["name"]!);
        Assert.Equal(2, (await manager.Get("materials?search=zed&lowOnly=true")).Items.Count);
    }

    [Fact]
    public async Task Pictures_are_checked_and_shrunk()
    {
        var manager = await app.SignIn("manager");
        var id = (await manager.Post("menu", new { name = AppFixture.Unique("Photo"), category = "Pics", price = 5 })).Id;
        async Task<Reply> Upload(byte[] bytes)
        {
            var part = new ByteArrayContent(bytes);
            part.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            return await manager.Put($"menu/{id}/image", new MultipartFormDataContent { { part, "file", "a.png" } });
        }
        Assert.Equal("menu.bad_image", (await Upload("<script>alert(1)</script>"u8.ToArray())).Code);
        using var bitmap = new SKBitmap(2000, 1000);
        Assert.Equal(204, (await Upload(bitmap.Encode(SKEncodedImageFormat.Png, 90).ToArray())).Status);

        var image = (int)(await manager.Get("menu?category=Pics")).Items[0]!["imageId"]!;
        var file = await manager.Http.GetAsync($"/api/menu/images/{image}");
        using var saved = SKBitmap.Decode(await file.Content.ReadAsByteArrayAsync());
        Assert.InRange(saved.Width, 1, 1000);
    }

    [Fact]
    public async Task Bookings_cannot_clash_but_may_touch()
    {
        var cashier = await app.SignIn("cashier");
        var day = DateTimeOffset.UtcNow.Date.AddDays(3);
        object At(int table, double from, double to) => new { tableId = table, customerName = "Sara", start = new DateTimeOffset(day.AddHours(from), default), end = new DateTimeOffset(day.AddHours(to), default) };
        var first = (await cashier.Post("bookings", At(1, 10, 12))).Id;
        Assert.Equal("booking.overlap", (await cashier.Post("bookings", At(1, 11, 13))).Code);
        Assert.Equal("booking.overlap", (await cashier.Post("bookings", At(1, 10.5, 11))).Code);
        Assert.Equal("validation", (await cashier.Post("bookings", At(1, 14, 14))).Code);
        Assert.Equal("booking.in_past", (await cashier.Post("bookings", At(1, -200, -199))).Code);
        var next = (await cashier.Post("bookings", At(1, 12, 13))).Id;

        // The old app checked the new table but never saved it.
        Assert.Equal(200, (await cashier.Put($"bookings/{first}", At(2, 10, 12))).Status);
        Assert.Equal(2, (int)(await cashier.Get("bookings?tableId=2")).Items[0]!["tableId"]!);

        var manager = await app.SignIn("manager");
        Assert.Equal("table.has_bookings", (await manager.Delete("tables/1")).Code);
        Assert.Equal(200, (await cashier.Post($"bookings/{next}/cancel")).Status);
        Assert.Equal(200, (await manager.Delete("tables/1")).Status);
        Assert.Contains((await manager.Get("bookings?cancelled=true")).Items, b => (int)b!["tableNumber"]! == 1);
        // The lowest free number is reused, so restoring the old one is refused.
        Assert.Equal(200, (await manager.Post("tables")).Status);
        Assert.Equal("table.number_taken", (await manager.Post("tables/1/restore")).Code);
    }

    [Fact]
    public async Task Two_people_booking_the_same_table_get_one_booking()
    {
        var cashiers = await Task.WhenAll(app.SignIn("cashier"), app.SignIn("manager"));
        var start = DateTimeOffset.UtcNow.AddDays(9);
        var replies = await Task.WhenAll(cashiers.Select(c => c.Post("bookings", new { tableId = 5, customerName = "Ali", start, end = start.AddHours(1) })));
        Assert.Equal([200, 409], replies.Select(r => r.Status).Order());
    }
}

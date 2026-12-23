using Khayaal.Application;
using Khayaal.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Khayaal.Tests;

public class HistoryTests(AppFixture app) : IClassFixture<AppFixture>
{
    private Task<List<AuditLog>> Audit(string type, int id) =>
        app.Db(db => db.AuditLogs.Include(a => a.Details).Where(a => a.EntityType == type && a.EntityId == id.ToString()).OrderBy(a => a.Id).ToListAsync());

    [Fact]
    public async Task Records_say_who_and_when_and_ignore_what_the_browser_claims()
    {
        var owner = await app.SignIn("owner");
        var manager = await app.SignIn("manager");
        var before = DateTime.UtcNow.AddSeconds(-1);
        var name = AppFixture.Unique("Tracked");
        var id = (await owner.Post("menu", new { name, category = "T", price = 5, createdById = 999, createdAtUtc = "2001-01-01", isDeleted = true })).Id;
        var created = await app.Db(db => db.MenuItems.SingleAsync(i => i.Id == id));
        Assert.InRange(created.CreatedAtUtc, before, DateTime.UtcNow.AddSeconds(1));
        Assert.Null(created.LastUpdatedAtUtc);

        await manager.Put($"menu/{id}", new { name, category = "T", price = 6, createdById = 999 });
        var updated = await app.Db(db => db.MenuItems.SingleAsync(i => i.Id == id));
        Assert.Equal((created.CreatedAtUtc, created.CreatedById), (updated.CreatedAtUtc, updated.CreatedById));
        Assert.NotNull(updated.LastUpdatedAtUtc);
        Assert.NotEqual(created.CreatedById, updated.LastUpdatedById);

        await manager.Delete($"menu/{id}");
        var deleted = await app.Db(db => db.MenuItems.WithDeleted().SingleAsync(i => i.Id == id));
        Assert.Equal((true, updated.LastUpdatedById), (deleted.IsDeleted, deleted.DeletedById));
        Assert.NotNull(deleted.DeletedAtUtc);
        await manager.Post($"menu/{id}/restore");

        var log = await Audit("MenuItem", id);
        Assert.Equal(["Create", "Update", "Delete", "Restore"], log.Select(a => a.Action));
        var price = Assert.Single(log[1].Details);
        Assert.Equal(("Price", "5", "6"), (price.Field, price.OldValue, price.NewValue));
        Assert.Equal("Mona Manager", log[1].UserName);
        Assert.NotNull(log[1].TraceId);
    }

    [Fact]
    public async Task Saving_without_a_change_leaves_no_trace()
    {
        var manager = await app.SignIn("manager");
        var body = new { name = AppFixture.Unique("Same"), category = "T", price = 5 };
        var id = (await manager.Post("menu", body)).Id;
        await manager.Put($"menu/{id}", body);
        Assert.Single(await Audit("MenuItem", id));
    }

    [Fact]
    public async Task A_refused_sale_leaves_nothing_behind()
    {
        var manager = await app.SignIn("manager");
        var (material, item) = await app.Sellable(manager, 1, 1);
        Task<int> Count() => app.Db(async db => await db.AuditLogs.CountAsync(a => a.EntityType == "Bill" || a.EntityId == material.ToString()) + await db.Bills.CountAsync() + await db.StockMovements.CountAsync());
        var before = await Count();
        Assert.Equal(409, (await manager.Sell(item, 2, 20)).Status);
        Assert.Equal(before, await Count());
    }

    [Fact]
    public async Task History_cannot_be_deleted_or_rewritten()
    {
        var manager = await app.SignIn("manager");
        var bill = (await manager.Sell(1, 1, 35)).Id;
        await Assert.ThrowsAsync<InvalidOperationException>(() => app.Db(async db =>
        {
            db.Bills.Remove(await db.Bills.SingleAsync(b => b.Id == bill));
            return await db.SaveChangesAsync();
        }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => app.Db(async db =>
        {
            (await db.AuditLogs.FirstAsync()).UserName = "Nobody";
            return await db.SaveChangesAsync();
        }));
    }

    [Fact]
    public async Task Secrets_reach_neither_the_audit_nor_the_logs()
    {
        var owner = await app.SignIn("owner");
        const string secret = "Very-Secret-Pass-77";
        var id = (await owner.Post("users", new { userName = "quiet", fullName = "Quiet", role = "Cashier", password = secret })).Id;
        var api = await app.Anonymous();
        await api.Post("auth/login", new { userName = "quiet", password = secret + "x" });
        await owner.Post($"users/{id}/reset-password", new { password = secret + "2" });
        Assert.Contains((await Audit("User", id)).SelectMany(a => a.Details), d => d is { Field: "Password", NewValue: "changed" });

        var values = await app.Db(db => db.Set<AuditLogDetail>().Select(d => d.Field + "=" + d.OldValue + d.NewValue).ToListAsync());
        var hash = await app.Db(db => db.Users.Where(u => u.Id == id).Select(u => u.PasswordHash!).SingleAsync());
        Assert.DoesNotContain(values, v => v.Contains(secret) || v.Contains(hash) || v.Contains("Stamp") || v.Contains("PasswordHash"));
        Assert.DoesNotContain(secret, await Logs());
    }

    private async Task<string> Logs()
    {
        var text = "";
        foreach (var file in Directory.GetFiles(app.LogFolder))
        {
            using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
            text += await reader.ReadToEndAsync();
        }
        return text;
    }

    [Fact]
    public async Task An_error_code_finds_the_log_entry()
    {
        var owner = await app.SignIn("owner");
        var failed = await owner.Send(HttpMethod.Post, "menu", new StringContent("{ not json", null, "application/json"));
        Assert.Equal(400, failed.Status);
        var code = (string)failed.Body!["errorId"]!;
        Assert.Contains((await owner.Get($"logs?search={code}")).Items, e => ((string)e!["traceId"]!).StartsWith(code, StringComparison.OrdinalIgnoreCase));

        await owner.Post("logs/client", new { message = "Oops in browser", page = "/bills", version = "1" });
        var entry = Assert.Single((await owner.Get("logs?level=Error&search=Oops")).Items)!;
        Assert.Equal("Omar Owner", (string)entry["user"]!);
    }
}

public sealed class StrictFixture : AppFixture { protected override int SignInsPerMinute => 3; }

public class RateLimitTests(StrictFixture app) : IClassFixture<StrictFixture>
{
    [Fact]
    public async Task Guessing_passwords_quickly_is_slowed_down()
    {
        var api = await app.Anonymous();
        var statuses = new List<int>();
        for (var i = 0; i < 5; i++) statuses.Add((await api.Post("auth/login", new { userName = $"guess{i}", password = "x" })).Status);
        Assert.Equal([400, 400, 400, 429, 429], statuses);
    }
}

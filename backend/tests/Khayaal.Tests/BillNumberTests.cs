using Khayaal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace Khayaal.Tests;

public class BillNumberTests(AppFixture app) : IClassFixture<AppFixture>
{
    [Fact]
    public async Task Numbers_have_no_gaps_even_when_sales_fail_or_run_together()
    {
        var manager = await app.SignIn("manager");
        var (_, item) = await app.Sellable(manager, 20, 1);
        // The stock covers 20 of these 26 sales, so six fail in the middle of the crowd.
        var replies = await Task.WhenAll(Enumerable.Range(0, 26).Select(_ => manager.Sell(item, 1, 10)));
        var sold = replies.Where(r => r.Status == 200).Select(r => (int)r.Body!["number"]!).Order().ToList();
        Assert.Equal(Enumerable.Range(1, 20), sold);

        var key = Guid.NewGuid();
        var next = await manager.Sell(1, 1, 35, key);
        Assert.Equal(21, (int)next.Body!["number"]!);
        Assert.Equal(21, (int)(await manager.Sell(1, 1, 35, key)).Body!["number"]!);
        Assert.Equal(200, (await manager.Post($"bills/{next.Id}/void", new { reason = "Mistake", wasPrepared = false })).Status);
        Assert.Equal(22, (int)(await manager.Sell(1, 1, 35)).Body!["number"]!);

        var found = (await manager.Get("bills?search=21")).Items;
        Assert.Equal((next.Id, true), ((int)Assert.Single(found)!["id"]!, (bool)found[0]!["isVoided"]!));
        Assert.Equal([22, 21, 20], (await manager.Get("bills?sortBy=serial&sortDir=desc&pageSize=3")).Items.Select(b => (int)b!["number"]!));
        Assert.Contains((await manager.Get("stock-movements?type=VoidReturn")).Items, m => (int)m!["billNumber"]! == 21);

        var owner = await app.SignIn("owner");
        Assert.Contains((await owner.Get("audit?entityType=Bill&action=Void")).Items, a => (int)a!["billNumber"]! == 21);
    }

    [Fact]
    public async Task A_number_is_never_given_out_without_a_transaction()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => app.Db(db => db.NextNumberAsync("Bill")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => app.Db(async db =>
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            return await db.NextNumberAsync("Unknown");
        }));
    }
}

/// <summary>Upgrades databases that already hold data, each on a database of its own.</summary>
public class UpgradeTests
{
    private static async Task WithOldDatabase(Func<AppDbContext, IMigrator, Task> test)
    {
        var name = $"Khayaal_Test_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer($"Server=(localdb)\\MSSQLLocalDB;Database={name};Trusted_Connection=True;TrustServerCertificate=True").Options;
        await using var db = new AppDbContext(options, null!, TimeProvider.System);
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("Initial", TestContext.Current.CancellationToken);
            await test(db, migrator);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [Fact]
    public Task Photos_still_in_the_database_stop_the_upgrade_instead_of_being_lost() => WithOldDatabase(async (db, migrator) =>
    {
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Images (Data, ContentType, CreatedAtUtc, IsDeleted) VALUES (0x01, 'image/webp', SYSUTCDATETIME(), 0);
            INSERT INTO MenuItems (Name, Category, Price, ImageId, CreatedAtUtc, IsDeleted) VALUES ('A', 'B', 1, SCOPE_IDENTITY(), SYSUTCDATETIME(), 0);
            """);
        var refused = await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => migrator.MigrateAsync());
        Assert.Contains("photos inside the database", refused.Message);
        Assert.Equal([1], await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM Images").ToListAsync());
    });

    [Fact]
    public Task Existing_bills_keep_the_number_on_their_receipt() => WithOldDatabase(async (db, migrator) =>
    {
        foreach (var id in new[] { 3, 1007 })
            await db.Database.ExecuteSqlAsync($"""
                SET IDENTITY_INSERT Bills ON;
                INSERT INTO Bills (Id, IdempotencyKey, CashierName, CurrencyCode, Total, PaymentMethod, IsVoided, CreatedAtUtc, IsDeleted)
                VALUES ({id}, NEWID(), 'A', 'EGP', 1, 'Cash', 0, SYSUTCDATETIME(), 0);
                """);
        await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([3, 1007], await db.Database.SqlQuery<int>($"SELECT Number AS [Value] FROM Bills").ToListAsync());
        await using var tx = await db.Database.BeginTransactionAsync();
        Assert.Equal(1008, await db.NextNumberAsync("Bill"));
    });
}

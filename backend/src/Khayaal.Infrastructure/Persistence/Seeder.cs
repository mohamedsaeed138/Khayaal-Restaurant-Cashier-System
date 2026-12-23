using Khayaal.Application;
using Khayaal.Domain;
using Khayaal.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Khayaal.Infrastructure.Persistence;

public sealed class Seeder(AppDbContext db, UserManager<ApplicationUser> users, HttpCurrentUser current, IConfiguration config,
    IHostEnvironment host, IImageProcessor images, IMenuPhotoStorage photos, ILogger<Seeder> logger)
{
    /// <summary>Development-only sign-ins, shown in the README. Never created in production.</summary>
    public const string SamplePassword = "Khayaal-Demo-1";

    public async Task RunAsync(bool samples, CancellationToken ct = default)
    {
        await db.Database.MigrateAsync(ct);

        var system = await db.Users.WithDeleted().FirstOrDefaultAsync(u => u.UserName == ApplicationUser.SystemUserName, ct);
        if (system is null)
            Check(await users.CreateAsync(system = new ApplicationUser { UserName = ApplicationUser.SystemUserName, FullName = "System", Role = "", IsActive = false }));
        current.ActAs(system.Id, system.FullName);

        if (!await db.Settings.AnyAsync(ct))
        {
            db.Settings.Add(new RestaurantSettings { CurrencyCode = "EGP" });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.Users.AnyAsync(u => u.Role == Roles.Owner, ct))
        {
            if (samples) await SampleAsync(ct);
            else if (config["Owner:UserName"] is { Length: > 0 } name && config["Owner:Password"] is { Length: > 0 } password)
                Check(await users.CreateAsync(new ApplicationUser { UserName = name, FullName = config["Owner:FullName"] ?? name, Role = Roles.Owner, MustChangePassword = true,
                    Email = config["Owner:Email"] is { Length: > 0 } email ? email : null, EmailConfirmed = config["Owner:Email"] is { Length: > 0 } }, password));
            else logger.LogWarning("There is no owner account. Set Owner:UserName and Owner:Password, then restart");
        }
    }

    private async Task SampleAsync(CancellationToken ct)
    {
        foreach (var (name, full, role) in new[] { ("owner", "Omar Owner", Roles.Owner), ("manager", "Mona Manager", Roles.Manager), ("cashier", "Karim Cashier", Roles.Cashier) })
            Check(await users.CreateAsync(new ApplicationUser { UserName = name, FullName = full, Role = role }, SamplePassword));

        RawMaterial Raw(string name, string category, string unit, decimal quantity, decimal low)
        {
            var m = new RawMaterial { Name = name, Category = category, Unit = unit, LowStockThreshold = low };
            db.StockMovements.Add(m.Move(quantity, StockMovementType.Adjustment, "Opening stock"));
            return m;
        }
        void Item(string name, string category, decimal price, string description, params (RawMaterial Material, decimal Needed)[] recipe)
        {
            var item = new MenuItem { Name = name, Category = category, Price = price, Description = description };
            item.Recipe.AddRange(recipe.Select(r => new RecipeLine { RawMaterial = r.Material, QuantityNeeded = r.Needed }));
            db.MenuItems.Add(item);
        }

        RawMaterial dough = Raw("Pizza Dough", "Bakery", "piece", 40, 10), cheese = Raw("Cheese", "Dairy", "kg", 12, 3), olives = Raw("Olives", "Vegetables", "kg", 4, 1),
            tomato = Raw("Tomato Sauce", "Vegetables", "kg", 8, 2), lemon = Raw("Lemon", "Fruit", "kg", 10, 2), sugar = Raw("Sugar", "Dry Goods", "kg", 15, 3),
            tea = Raw("Tea Leaves", "Dry Goods", "kg", 2, 0.5m), coffee = Raw("Coffee Beans", "Dry Goods", "kg", 1.2m, 1.5m), milk = Raw("Milk", "Dairy", "litre", 20, 5),
            beef = Raw("Beef Patty", "Meat", "piece", 30, 10), bun = Raw("Burger Bun", "Bakery", "piece", 30, 10), potato = Raw("Potatoes", "Vegetables", "kg", 25, 5);

        Item("Lemon Juice", "Cold Drinks", 35, "Freshly squeezed lemon", (lemon, 0.25m), (sugar, 0.03m));
        Item("Iced Latte", "Cold Drinks", 65, "Double shot over ice", (coffee, 0.018m), (milk, 0.2m));
        Item("Water Bottle", "Cold Drinks", 10, "Large bottle");
        Item("Tea", "Hot Drinks", 20, "Black tea with mint", (tea, 0.003m), (sugar, 0.01m));
        Item("Turkish Coffee", "Hot Drinks", 30, "Medium sugar", (coffee, 0.01m), (sugar, 0.005m));
        Item("Cappuccino", "Hot Drinks", 55, "Espresso with foamed milk", (coffee, 0.018m), (milk, 0.15m));
        Item("Margherita Pizza", "Pizza", 140, "Tomato and cheese", (dough, 1), (cheese, 0.2m), (tomato, 0.15m));
        Item("Olive Pizza", "Pizza", 160, "Cheese with black olives", (dough, 1), (cheese, 0.2m), (tomato, 0.15m), (olives, 0.08m));
        Item("Classic Burger", "Sandwiches", 130, "Beef patty with cheese", (beef, 1), (bun, 1), (cheese, 0.04m));
        Item("Double Burger", "Sandwiches", 185, "Two patties, extra cheese", (beef, 2), (bun, 1), (cheese, 0.08m));
        Item("French Fries", "Sides", 45, "Crispy, lightly salted", (potato, 0.3m));

        for (var n = 1; n <= 8; n++) db.Tables.Add(new DiningTable { Number = n });
        await db.SaveChangesAsync(ct);
        await SamplePhotosAsync(ct);
        logger.LogInformation("Sample data created");
    }

    /// <summary>Stores each sample photo the way an upload is stored. An item whose photo is missing keeps the placeholder.</summary>
    private async Task SamplePhotosAsync(CancellationToken ct)
    {
        foreach (var item in await db.MenuItems.ToListAsync(ct))
        {
            var file = Path.Combine(host.ContentRootPath, "SamplePhotos", item.Name.ToLowerInvariant().Replace(' ', '-') + ".webp");
            if (File.Exists(file) && images.Process(await File.ReadAllBytesAsync(file, ct)) is { } webp) item.PhotoName = await photos.SaveAsync(item.Id, webp, ct);
            else logger.LogWarning("There is no usable sample photo at {File}", file);
        }
        await db.SaveChangesAsync(ct);
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
    }
}

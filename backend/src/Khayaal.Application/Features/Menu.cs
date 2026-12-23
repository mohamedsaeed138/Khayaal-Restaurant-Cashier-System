using FluentValidation;
using Khayaal.Domain;
using Microsoft.EntityFrameworkCore;

namespace Khayaal.Application.Features;

public sealed record MenuItemDto(int Id, string Name, string Category, decimal Price, string? Description, string? PhotoName, bool HasRecipe, bool IsDeleted, byte[] Version);
public sealed record SaveMenuItem(string Name, string Category, decimal Price, string? Description, byte[]? Version);

public sealed class SaveMenuItemValidator : AbstractValidator<SaveMenuItem>
{
    public SaveMenuItemValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Price).GreaterThan(0).LessThan(1_000_000);
        RuleFor(x => x.Description).MaximumLength(200);
    }
}

public sealed class MenuService(IAppDb db, SettingsService settings, IImageProcessor images, IMenuPhotoStorage photos)
{
    public static readonly SortMap<MenuItem> Sort = new SortMap<MenuItem>("category", false, x => x.Id)
        .Add("category", x => x.Category).Add("name", x => x.Name).Add("price", x => x.Price);

    public async Task<PagedResult<MenuItemDto>> ListAsync(ListQuery q, CancellationToken ct)
    {
        var items = db.MenuItems.AsNoTracking().DeletedOnly(q.Deleted);
        if (q.Text is { } text) items = items.Where(i => i.Name.Contains(text));
        if (q.CategoryFilter is { } category) items = items.Where(i => i.Category == category);
        var page = await items.ToPageAsync(q, Sort, i => new MenuItemDto(i.Id, i.Name, i.Category, i.Price, i.Description, i.PhotoName,
            i.Recipe.Any(r => !r.IsDeleted), i.IsDeleted, i.RowVersion), ct);
        var currency = await settings.CurrencyAsync(ct);
        return page with { Items = [.. page.Items.Select(i => i with { Price = currency.Round(i.Price) })] };
    }

    public Task<List<string>> CategoriesAsync(CancellationToken ct) =>
        db.MenuItems.Select(i => i.Category).Distinct().OrderBy(c => c).ToListAsync(ct);

    public async Task<Result<int>> CreateAsync(SaveMenuItem r, CancellationToken ct)
    {
        if (await BadPriceAsync(r.Price, ct)) return new Error("menu.price_decimals");
        var item = new MenuItem { Name = Text.Clean(r.Name), Category = Text.Clean(r.Category), Price = r.Price, Description = Text.CleanOrNull(r.Description) };
        db.MenuItems.Add(item);
        var saved = await db.SaveAsync("menu.name_taken", ct);
        return saved.Ok ? item.Id : saved.Error!;
    }

    public async Task<Result> UpdateAsync(int id, SaveMenuItem r, CancellationToken ct)
    {
        if (await BadPriceAsync(r.Price, ct)) return new Error("menu.price_decimals");
        var item = await db.MenuItems.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (item is null) return Error.NotFound("menu");
        if (r.Version is not null) db.ExpectVersion(item, r.Version);
        (item.Name, item.Category, item.Price, item.Description) = (Text.Clean(r.Name), Text.Clean(r.Category), r.Price, Text.CleanOrNull(r.Description));
        return await db.SaveAsync("menu.name_taken", ct);
    }

    public async Task<Result> SetImageAsync(int id, byte[] upload, CancellationToken ct)
    {
        var item = await db.MenuItems.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (item is null) return Error.NotFound("menu");
        if (images.Process(upload) is not { } webp) return new Error("menu.bad_image");
        var old = item.PhotoName;
        var added = item.PhotoName = await photos.SaveAsync(id, webp, ct);
        // The old file goes only once nothing points to it. After a crash the cleanup job removes whichever is left over.
        var saved = await db.SaveAsync(ct: ct);
        if ((saved.Ok ? old : added) is { } unused) photos.Delete(id, unused);
        return saved;
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct)
    {
        var item = await db.MenuItems.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (item is null) return Error.NotFound("menu");
        db.MenuItems.Remove(item);
        return await db.SaveAsync(ct: ct);
    }

    public async Task<Result> RestoreAsync(int id, CancellationToken ct)
    {
        var item = await db.MenuItems.WithDeleted().FirstOrDefaultAsync(i => i.Id == id && i.IsDeleted, ct);
        if (item is null) return Error.NotFound("menu");
        var gone = await db.RecipeLines.WithDeleted().Where(r => r.MenuItemId == id && !r.IsDeleted && r.RawMaterial.IsDeleted).Select(r => r.RawMaterial.Name).ToListAsync(ct);
        if (gone.Count > 0) return Error.Conflict("menu.recipe_material_deleted", gone);
        item.IsDeleted = false;
        return await db.SaveAsync("menu.name_taken", ct);
    }

    private async Task<bool> BadPriceAsync(decimal price, CancellationToken ct) => (await settings.CurrencyAsync(ct)).Round(price) != price;
}

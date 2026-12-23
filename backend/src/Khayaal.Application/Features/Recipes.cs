using FluentValidation;
using Khayaal.Domain;
using Microsoft.EntityFrameworkCore;

namespace Khayaal.Application.Features;

public sealed record RecipeDto(int Id, int MenuItemId, string Item, int RawMaterialId, string Material, string Unit, decimal QuantityNeeded, bool IsDeleted);
public sealed record SaveRecipe(int MenuItemId, int RawMaterialId, decimal QuantityNeeded);

public sealed class RecipeQuery : ListQuery
{
    public int? MenuItemId { get; set; }
    public int? RawMaterialId { get; set; }
}

public sealed class SaveRecipeValidator : AbstractValidator<SaveRecipe>
{
    public SaveRecipeValidator()
    {
        RuleFor(x => x.MenuItemId).GreaterThan(0);
        RuleFor(x => x.RawMaterialId).GreaterThan(0);
        RuleFor(x => x.QuantityNeeded).GreaterThan(0).LessThan(1_000_000).PrecisionScale(18, 3, true);
    }
}

public sealed class RecipeService(IAppDb db)
{
    public static readonly SortMap<RecipeLine> Sort = new SortMap<RecipeLine>("item", false, x => x.Id)
        .Add("item", x => x.MenuItem.Name).Add("material", x => x.RawMaterial.Name).Add("quantity", x => x.QuantityNeeded);

    public Task<PagedResult<RecipeDto>> ListAsync(RecipeQuery q, CancellationToken ct)
    {
        var rows = db.RecipeLines.AsNoTracking().DeletedOnly(q.Deleted);
        rows = rows.Where(r => !r.MenuItem.IsDeleted);
        if (q.MenuItemId is { } item) rows = rows.Where(r => r.MenuItemId == item);
        if (q.RawMaterialId is { } material) rows = rows.Where(r => r.RawMaterialId == material);
        if (q.Text is { } text) rows = rows.Where(r => r.MenuItem.Name.Contains(text) || r.RawMaterial.Name.Contains(text));
        return rows.ToPageAsync(q, Sort, r => new RecipeDto(r.Id, r.MenuItemId, r.MenuItem.Name, r.RawMaterialId, r.RawMaterial.Name, r.RawMaterial.Unit,
            r.QuantityNeeded, r.IsDeleted), ct);
    }

    public Task<Result<int>> CreateAsync(SaveRecipe r, CancellationToken ct) => ChangeAsync(async () =>
    {
        if (await MissingAsync(r, ct) is { } error) return error;
        var line = new RecipeLine { MenuItemId = r.MenuItemId, RawMaterialId = r.RawMaterialId, QuantityNeeded = r.QuantityNeeded };
        db.RecipeLines.Add(line);
        return line;
    }, ct);

    public Task<Result<int>> UpdateAsync(int id, SaveRecipe r, CancellationToken ct) => ChangeAsync(async () =>
    {
        if (await MissingAsync(r, ct) is { } error) return error;
        var line = await db.RecipeLines.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (line is null) return Error.NotFound("recipe");
        (line.MenuItemId, line.RawMaterialId, line.QuantityNeeded) = (r.MenuItemId, r.RawMaterialId, r.QuantityNeeded);
        return line;
    }, ct);

    public Task<Result<int>> DeleteAsync(int id, CancellationToken ct) => ChangeAsync(async () =>
    {
        var line = await db.RecipeLines.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (line is null) return Error.NotFound("recipe");
        db.RecipeLines.Remove(line);
        return line;
    }, ct);

    public Task<Result<int>> RestoreAsync(int id, CancellationToken ct) => ChangeAsync(async () =>
    {
        var line = await db.RecipeLines.WithDeleted().FirstOrDefaultAsync(x => x.Id == id && x.IsDeleted, ct);
        if (line is null) return Error.NotFound("recipe");
        if (await MissingAsync(new(line.MenuItemId, line.RawMaterialId, 1), ct) is { } error) return error;
        line.IsDeleted = false;
        return line;
    }, ct);

    private async Task<Error?> MissingAsync(SaveRecipe r, CancellationToken ct) =>
        !await db.MenuItems.AnyAsync(i => i.Id == r.MenuItemId, ct) ? Error.NotFound("menu")
        : !await db.RawMaterials.AnyAsync(m => m.Id == r.RawMaterialId, ct) ? Error.NotFound("material") : null;

    // Recipes decide what a sale takes from stock, so they change under the same lock.
    private Task<Result<int>> ChangeAsync(Func<Task<Result<RecipeLine>>> change, CancellationToken ct) =>
        db.LockedAsync<int>(DbLocks.Stock, async () =>
        {
            var line = await change();
            if (!line.Ok) return line.Error!;
            var saved = await db.SaveAsync("recipe.exists", ct);
            return saved.Ok ? line.Value.Id : saved.Error!;
        }, ct);
}

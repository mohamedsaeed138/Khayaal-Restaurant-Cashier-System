using FluentValidation;
using Khayaal.Domain;
using Microsoft.EntityFrameworkCore;

namespace Khayaal.Application.Features;

public sealed record MaterialDto(int Id, string Name, string Category, string Unit, decimal Quantity, decimal LowStockThreshold, bool IsLow, bool IsDeleted);
public sealed record SaveMaterial(string Name, string Category, string Unit, decimal LowStockThreshold);
public sealed record AdjustStock(decimal NewQuantity, string Reason);
public sealed record MovementDto(int Id, DateTime AtUtc, string Material, string Unit, StockMovementType Type, decimal Change, decimal BalanceAfter, string? Reason, int? BillNumber, int? PurchaseId, string? UserName);

public sealed class MaterialQuery : ListQuery
{
    public decimal? MaxQuantity { get; set; }
    public bool? LowOnly { get; set; }
}

public sealed class MovementQuery : ListQuery
{
    public int? MaterialId { get; set; }
    public StockMovementType? Type { get; set; }
}

public sealed class SaveMaterialValidator : AbstractValidator<SaveMaterial>
{
    public SaveMaterialValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(20);
        RuleFor(x => x.LowStockThreshold).GreaterThanOrEqualTo(0).LessThan(1_000_000_000).PrecisionScale(18, 3, true);
    }
}

public sealed class AdjustStockValidator : AbstractValidator<AdjustStock>
{
    public AdjustStockValidator()
    {
        RuleFor(x => x.NewQuantity).GreaterThanOrEqualTo(0).LessThan(1_000_000_000).PrecisionScale(18, 3, true);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(200);
    }
}

public sealed class MaterialService(IAppDb db)
{
    public static readonly SortMap<RawMaterial> Sort = new SortMap<RawMaterial>("name", false, x => x.Id)
        .Add("name", x => x.Name).Add("category", x => x.Category).Add("quantity", x => x.Quantity);
    public static readonly SortMap<StockMovement> MovementSort = new SortMap<StockMovement>("date", true, x => x.Id)
        .Add("date", x => x.CreatedAtUtc).Add("material", x => x.RawMaterial.Name).Add("change", x => x.Change);

    public Task<PagedResult<MaterialDto>> ListAsync(MaterialQuery q, CancellationToken ct)
    {
        var rows = db.RawMaterials.AsNoTracking().DeletedOnly(q.Deleted);
        if (q.Text is { } text) rows = rows.Where(m => m.Name.Contains(text));
        if (q.CategoryFilter is { } category) rows = rows.Where(m => m.Category == category);
        if (q.MaxQuantity is { } max) rows = rows.Where(m => m.Quantity <= max);
        if (q.LowOnly == true) rows = rows.Where(m => m.Quantity <= m.LowStockThreshold);
        return rows.ToPageAsync(q, Sort, m => new MaterialDto(m.Id, m.Name, m.Category, m.Unit, m.Quantity, m.LowStockThreshold,
            m.Quantity <= m.LowStockThreshold, m.IsDeleted), ct);
    }

    public Task<List<string>> CategoriesAsync(CancellationToken ct) =>
        db.RawMaterials.Select(i => i.Category).Distinct().OrderBy(c => c).ToListAsync(ct);

    public Task<PagedResult<MovementDto>> MovementsAsync(MovementQuery q, CancellationToken ct)
    {
        var rows = db.StockMovements.AsNoTracking().WithDeleted();
        if (q.MaterialId is { } id) rows = rows.Where(m => m.RawMaterialId == id);
        if (q.Type is { } type) rows = rows.Where(m => m.Type == type);
        if (q.Text is { } text) rows = rows.Where(m => m.RawMaterial.Name.Contains(text));
        if (q.FromUtc is { } from) rows = rows.Where(m => m.CreatedAtUtc >= from);
        if (q.ToUtc is { } to) rows = rows.Where(m => m.CreatedAtUtc < to);
        return rows.ToPageAsync(q, MovementSort, m => new MovementDto(m.Id, m.CreatedAtUtc, m.RawMaterial.Name, m.RawMaterial.Unit, m.Type, m.Change,
            m.BalanceAfter, m.Reason, (int?)m.Bill!.Number, m.PurchaseId, db.StaffNames.Where(u => u.Id == m.CreatedById).Select(u => u.Name).FirstOrDefault()), ct);
    }

    public async Task<Result<int>> CreateAsync(SaveMaterial r, CancellationToken ct)
    {
        var material = new RawMaterial { Name = Text.Clean(r.Name), Category = Text.Clean(r.Category), Unit = Text.Clean(r.Unit), LowStockThreshold = r.LowStockThreshold };
        db.RawMaterials.Add(material);
        var saved = await db.SaveAsync("material.name_taken", ct);
        return saved.Ok ? material.Id : saved.Error!;
    }

    public Task<Result<int>> UpdateAsync(int id, SaveMaterial r, CancellationToken ct) => ChangeAsync(id, m =>
    {
        (m.Name, m.Category, m.Unit, m.LowStockThreshold) = (Text.Clean(r.Name), Text.Clean(r.Category), Text.Clean(r.Unit), r.LowStockThreshold);
        return Task.FromResult(Result.Success);
    }, ct);

    public Task<Result<int>> AdjustAsync(int id, AdjustStock r, CancellationToken ct) => ChangeAsync(id, m =>
    {
        if (m.Quantity == r.NewQuantity) return Task.FromResult<Result>(new Error("stock.no_change"));
        db.StockMovements.Add(m.Move(r.NewQuantity - m.Quantity, StockMovementType.Adjustment, r.Reason.Trim()));
        return Task.FromResult(Result.Success);
    }, ct);

    public Task<Result<int>> DeleteAsync(int id, CancellationToken ct) => ChangeAsync(id, async m =>
    {
        var usedIn = await db.RecipeLines.Where(r => r.RawMaterialId == id && !r.MenuItem.IsDeleted).Select(r => r.MenuItem.Name).ToListAsync(ct);
        if (usedIn.Count > 0) return Error.Conflict("material.in_recipe", usedIn);
        db.RawMaterials.Remove(m);
        return Result.Success;
    }, ct);

    public Task<Result<int>> RestoreAsync(int id, CancellationToken ct) => ChangeAsync(id, m =>
    {
        m.IsDeleted = false;
        return Task.FromResult(Result.Success);
    }, ct, deleted: true);

    private Task<Result<int>> ChangeAsync(int id, Func<RawMaterial, Task<Result>> change, CancellationToken ct, bool deleted = false) =>
        db.LockedAsync<int>(DbLocks.Stock, async () =>
        {
            var material = await db.RawMaterials.DeletedOnly(deleted).FirstOrDefaultAsync(m => m.Id == id, ct);
            if (material is null) return Error.NotFound("material");
            var changed = await change(material);
            if (!changed.Ok) return changed.Error!;
            var saved = await db.SaveAsync("material.name_taken", ct);
            return saved.Ok ? id : saved.Error!;
        }, ct);
}

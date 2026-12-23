namespace Khayaal.Domain;

public sealed class MenuItem : Entity
{
    public required string Name { get; set; }
    public required string Category { get; set; }
    public decimal Price { get; set; }
    public string? Description { get; set; }
    /// <summary>The stored file name of the photo. The file itself is in the storage folder.</summary>
    public string? PhotoName { get; set; }
    public List<RecipeLine> Recipe { get; } = [];
}

public sealed class RecipeLine : Entity
{
    public int MenuItemId { get; set; }
    public MenuItem MenuItem { get; set; } = null!;
    public int RawMaterialId { get; set; }
    public RawMaterial RawMaterial { get; set; } = null!;
    public decimal QuantityNeeded { get; set; }
}

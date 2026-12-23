namespace Khayaal.Domain;

public sealed class MenuItem : Entity
{
    public required string Name { get; set; }
    public required string Category { get; set; }
    public decimal Price { get; set; }
    public string? Description { get; set; }
    public int? ImageId { get; set; }
    public StoredImage? Image { get; set; }
    public List<RecipeLine> Recipe { get; } = [];
}

public sealed class StoredImage : Entity, INotAudited
{
    public required byte[] Data { get; set; }
    public required string ContentType { get; set; }
}

public sealed class RecipeLine : Entity
{
    public int MenuItemId { get; set; }
    public MenuItem MenuItem { get; set; } = null!;
    public int RawMaterialId { get; set; }
    public RawMaterial RawMaterial { get; set; } = null!;
    public decimal QuantityNeeded { get; set; }
}

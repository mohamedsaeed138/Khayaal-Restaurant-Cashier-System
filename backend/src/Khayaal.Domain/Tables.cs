namespace Khayaal.Domain;

public sealed class DiningTable : Entity
{
    public int Number { get; set; }
}

public sealed class Booking : Entity
{
    public int TableId { get; set; }
    public DiningTable Table { get; set; } = null!;
    public required string CustomerName { get; set; }
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public string? Notes { get; set; }
    public bool IsCancelled { get; set; }
}

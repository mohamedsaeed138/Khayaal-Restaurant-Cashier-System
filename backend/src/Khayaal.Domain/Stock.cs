namespace Khayaal.Domain;

public enum StockMovementType { Sale, VoidReturn, Waste, Purchase, PurchaseReversal, Adjustment }

public sealed class RawMaterial : Entity
{
    public required string Name { get; set; }
    public required string Category { get; set; }
    public required string Unit { get; set; }
    public decimal Quantity { get; private set; }
    public decimal LowStockThreshold { get; set; }

    /// <summary>The only way stock changes, so every change leaves a movement behind.</summary>
    public StockMovement Move(decimal change, StockMovementType type, string? reason = null, Bill? bill = null, Purchase? purchase = null)
    {
        Quantity += change;
        return new StockMovement
        {
            RawMaterial = this, Change = change, BalanceAfter = Quantity, Type = type,
            Reason = reason, Bill = bill, Purchase = purchase,
        };
    }
}

public sealed class StockMovement : Entity, INeverDeleted, INotAudited
{
    public int RawMaterialId { get; set; }
    public required RawMaterial RawMaterial { get; set; }
    public decimal Change { get; set; }
    public decimal BalanceAfter { get; set; }
    public StockMovementType Type { get; set; }
    public string? Reason { get; set; }
    public int? BillId { get; set; }
    public Bill? Bill { get; set; }
    public int? PurchaseId { get; set; }
    public Purchase? Purchase { get; set; }
}

public sealed class Purchase : Entity, INeverDeleted
{
    public int RawMaterialId { get; set; }
    public RawMaterial RawMaterial { get; set; } = null!;
    public required string MaterialName { get; set; }
    public required string MaterialCategory { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Total { get; set; }
    public required string CurrencyCode { get; set; }
    public required string BuyerName { get; set; }
    public string? Notes { get; set; }
    public bool IsReversed { get; set; }
    public DateTime? ReversedAtUtc { get; set; }
    public int? ReversedById { get; set; }
    public string? ReversalReason { get; set; }
}

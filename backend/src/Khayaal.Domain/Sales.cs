namespace Khayaal.Domain;

public enum PaymentMethod { Cash, Card }

/// <summary>A sale. Names, prices and currency are copied in, so later menu changes never alter it.</summary>
public sealed class Bill : Entity, INeverDeleted
{
    /// <summary>The number people see: 1, 2, 3 with no gaps. The ID can skip and stays internal.</summary>
    public int Number { get; set; }
    public Guid IdempotencyKey { get; set; }
    public required string CashierName { get; set; }
    public required string CurrencyCode { get; set; }
    public decimal Total { get; private set; }
    public PaymentMethod PaymentMethod { get; set; }
    public decimal? CashReceived { get; set; }
    public decimal? ChangeDue => CashReceived - Total;
    public int? StockOverrideById { get; set; }
    public bool IsVoided { get; private set; }
    public DateTime? VoidedAtUtc { get; private set; }
    public int? VoidedById { get; private set; }
    public int? VoidApprovedById { get; private set; }
    public string? VoidReason { get; private set; }
    public bool? WasPrepared { get; private set; }
    public List<BillLine> Lines { get; } = [];
    public List<BillIngredient> Ingredients { get; } = [];

    public void AddLine(MenuItem item, decimal unitPrice, int quantity)
    {
        var line = new BillLine
        {
            MenuItemId = item.Id, ItemName = item.Name, Category = item.Category,
            UnitPrice = unitPrice, Quantity = quantity, LineTotal = unitPrice * quantity,
        };
        Lines.Add(line);
        Total += line.LineTotal;
    }

    public Result Void(string reason, bool wasPrepared, int userId, int? approvedById, DateTime nowUtc)
    {
        if (IsVoided) return Error.Conflict("bill.already_voided");
        (IsVoided, VoidReason, WasPrepared, VoidedById, VoidApprovedById, VoidedAtUtc) =
            (true, reason, wasPrepared, userId, approvedById, nowUtc);
        return Result.Success;
    }
}

public sealed class BillLine : Entity, INeverDeleted
{
    public int BillId { get; set; }
    public Bill Bill { get; set; } = null!;
    public int MenuItemId { get; set; }
    public required string ItemName { get; set; }
    public required string Category { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
}

/// <summary>Exactly what the sale took from stock. A void uses this, not today's recipe.</summary>
public sealed class BillIngredient : Entity, INeverDeleted, INotAudited
{
    public int BillId { get; set; }
    public Bill Bill { get; set; } = null!;
    public int RawMaterialId { get; set; }
    public RawMaterial RawMaterial { get; set; } = null!;
    public decimal Quantity { get; set; }
}

/// <summary>A manager's one-time permission for one exact action. Only a hash of the token is stored.</summary>
public sealed class ApprovalGrant : Entity, INotAudited
{
    public required string TokenHash { get; set; }
    public required string Action { get; set; }
    public required string Target { get; set; }
    public int ApproverId { get; set; }
    public int RequesterId { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? UsedAtUtc { get; set; }
}

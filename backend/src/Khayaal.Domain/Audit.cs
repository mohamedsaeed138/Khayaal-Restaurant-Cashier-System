namespace Khayaal.Domain;

/// <summary>Append-only: one row per changed record or security event.</summary>
public sealed class AuditLog
{
    public long Id { get; set; }
    public DateTime AtUtc { get; set; }
    public int? UserId { get; set; }
    public string? UserName { get; set; }
    public int? ApprovedById { get; set; }
    public required string Action { get; set; }
    public required string EntityType { get; set; }
    public string? EntityId { get; set; }
    public string? TraceId { get; set; }
    public string? IpAddress { get; set; }
    public List<AuditLogDetail> Details { get; } = [];
}

public sealed class AuditLogDetail
{
    public long Id { get; set; }
    public long AuditLogId { get; set; }
    public required string Field { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
}

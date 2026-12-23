namespace Khayaal.Domain;

/// <summary>Who created and last changed a record. Filled by the DbContext only.</summary>
public interface ITracked
{
    DateTime CreatedAtUtc { get; set; }
    int? CreatedById { get; set; }
    DateTime? LastUpdatedAtUtc { get; set; }
    int? LastUpdatedById { get; set; }
}

public interface ISoftDeletable
{
    bool IsDeleted { get; set; }
    DateTime? DeletedAtUtc { get; set; }
    int? DeletedById { get; set; }
}

/// <summary>Financial history: deleting is refused; these are voided or reversed instead.</summary>
public interface INeverDeleted;

/// <summary>Records that are already a history themselves, so the audit log does not repeat them.</summary>
public interface INotAudited;

public abstract class Entity : ITracked, ISoftDeletable
{
    public int Id { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public int? CreatedById { get; set; }
    public DateTime? LastUpdatedAtUtc { get; set; }
    public int? LastUpdatedById { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public int? DeletedById { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

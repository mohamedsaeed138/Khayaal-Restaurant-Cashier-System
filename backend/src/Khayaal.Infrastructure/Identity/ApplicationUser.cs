using Khayaal.Domain;
using Microsoft.AspNetCore.Identity;

namespace Khayaal.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<int>, ITracked, ISoftDeletable
{
    /// <summary>Owns seeded records. It has no password and is inactive, so nobody can sign in with it.</summary>
    public const string SystemUserName = "system";

    public required string FullName { get; set; }
    public required string Role { get; set; }
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; }
    /// <summary>A new address waiting to be confirmed. Until then <c>Email</c> stays in use.</summary>
    public string? PendingEmail { get; set; }
    public string Language { get; set; } = "en";
    public DateTime CreatedAtUtc { get; set; }
    public int? CreatedById { get; set; }
    public DateTime? LastUpdatedAtUtc { get; set; }
    public int? LastUpdatedById { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public int? DeletedById { get; set; }
}

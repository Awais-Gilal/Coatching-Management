using System.ComponentModel.DataAnnotations;

namespace CoatchingManagement.Models;

public sealed class UserAuditLog
{
    [Key]
    public int Id { get; set; }

    [Required, StringLength(50)]
    public string ActionType { get; set; } = string.Empty; // e.g., "UserRegistered", "UserCreated", "EmailChanged", "RoleChanged", "UserDeleted"

    [Required, StringLength(500)]
    public string Description { get; set; } = string.Empty;

    [StringLength(450)]
    public string? TargetUserId { get; set; }

    [StringLength(150)]
    public string TargetUserName { get; set; } = string.Empty;

    [StringLength(256)]
    public string TargetUserEmail { get; set; } = string.Empty;

    [StringLength(450)]
    public string? PerformedByUserId { get; set; }

    [StringLength(150)]
    public string PerformedByName { get; set; } = string.Empty;

    [StringLength(500)]
    public string? OldValue { get; set; }

    [StringLength(500)]
    public string? NewValue { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
using System.ComponentModel.DataAnnotations;
using Demo.Models.Enums;

namespace Demo.Models.Entities;

/// <summary>
/// Minimal Restaurant entity for Restaurant Approval workflow.
/// Coordinate with the Restaurant module owner before adding menu/order fields.
/// </summary>
public class Restaurant
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(250)]
    public string Address { get; set; } = string.Empty;

    [Phone]
    [StringLength(20)]
    public string? PhoneNumber { get; set; }

    [StringLength(1000)]
    public string? Description { get; set; }

    [Required]
    public string OwnerId { get; set; } = string.Empty;

    public ApplicationUser? Owner { get; set; }

    public RestaurantApprovalStatus ApprovalStatus { get; set; } = RestaurantApprovalStatus.Pending;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ReviewedAt { get; set; }
}

using FoodOrder.Models.Enums;

namespace FoodOrder.Models.Entities;

public class RestaurantCertification
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    public string BusinessLicenseNumber { get; set; } = string.Empty;
    public string FoodSafetyCertNumber { get; set; } = string.Empty;
    public DateTime IssuedDate { get; set; }
    public DateTime ExpiryDate { get; set; }
    public string? DocumentUrl { get; set; }
    public VerificationStatus Status { get; set; } = VerificationStatus.Pending;
    public string? ReviewedByAdminId { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? AdminNote { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Restaurant Restaurant { get; set; } = null!;
    public ApplicationUser? ReviewedByAdmin { get; set; }
}

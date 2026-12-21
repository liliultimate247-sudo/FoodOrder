using FoodOrder.Models.Entities;

namespace FoodOrder.Models.ViewModels;

public class AdminUserDetailsViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Address { get; set; }
    public string? AvatarUrl { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Roles { get; set; } = string.Empty;
    public bool IsLockedOut { get; set; }
    public bool IsDriver { get; set; }
    public DriverProfile? DriverProfile { get; set; }
    public int DriverDeliveredCount { get; set; }
    public double DriverAverageRating { get; set; }
    public int DriverReviewCount { get; set; }
    public IReadOnlyList<Restaurant> Restaurants { get; set; } = Array.Empty<Restaurant>();
}

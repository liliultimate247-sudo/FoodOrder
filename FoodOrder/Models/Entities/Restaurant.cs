using FoodOrder.Models.Enums;

namespace FoodOrder.Models.Entities;

public class Restaurant
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Address { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public string CuisineType { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string OpeningHours { get; set; } = "08:00 - 22:00";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double AverageRating { get; set; } = 0;
    public int TotalReviews { get; set; } = 0;
    public RestaurantStatus Status { get; set; } = RestaurantStatus.PendingApproval;
    public bool IsOpen { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public ApplicationUser Owner { get; set; } = null!;
    public ICollection<Category> Categories { get; set; } = new List<Category>();
    public ICollection<MenuItem> MenuItems { get; set; } = new List<MenuItem>();
    public ICollection<Order> Orders { get; set; } = new List<Order>();
    public ICollection<Voucher> Vouchers { get; set; } = new List<Voucher>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
    public ICollection<RestaurantCertification> Certifications { get; set; } = new List<RestaurantCertification>();
}

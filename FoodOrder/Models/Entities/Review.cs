namespace FoodOrder.Models.Entities;

public class Review
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string CustomerId { get; set; } = string.Empty;
    public int? RestaurantId { get; set; }
    public int? MenuItemId { get; set; }
    public int? DriverId { get; set; }

    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Order Order { get; set; } = null!;
    public ApplicationUser Customer { get; set; } = null!;
    public Restaurant? Restaurant { get; set; }
    public MenuItem? MenuItem { get; set; }
    public DriverProfile? Driver { get; set; }
}

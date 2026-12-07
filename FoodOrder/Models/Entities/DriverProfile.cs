namespace FoodOrder.Models.Entities;

public class DriverProfile
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string VehicleType { get; set; } = "Motorbike";
    public string LicensePlate { get; set; } = string.Empty;
    public bool IsAvailable { get; set; } = false;
    public bool IsApproved { get; set; } = false;
    public double? CurrentLatitude { get; set; }
    public double? CurrentLongitude { get; set; }
    public DateTime? LastLocationUpdate { get; set; }
    public decimal WalletBalance { get; set; } = 0m;

    // Navigation properties
    public ApplicationUser User { get; set; } = null!;
    public ICollection<Order> AssignedOrders { get; set; } = new List<Order>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
}

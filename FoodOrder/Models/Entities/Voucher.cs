using FoodOrder.Models.Enums;

namespace FoodOrder.Models.Entities;

public class Voucher
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public VoucherDiscountType DiscountType { get; set; }
    public decimal DiscountValue { get; set; }
    public decimal? MaxDiscountAmount { get; set; }
    public decimal MinOrderAmount { get; set; } = 0m;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int UsageLimit { get; set; } = 100;
    public int UsedCount { get; set; } = 0;
    public bool IsActive { get; set; } = true;

    // Null = Platform-wide voucher; Non-null = Restaurant-specific voucher
    public int? RestaurantId { get; set; }

    // Navigation properties
    public Restaurant? Restaurant { get; set; }
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}

using FoodOrder.Models.Enums;

namespace FoodOrder.Models.Entities;

public class Order
{
    public int Id { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public int RestaurantId { get; set; }
    public int? DriverId { get; set; }
    public int? VoucherId { get; set; }

    public string DeliveryAddress { get; set; } = string.Empty;
    public double DeliveryLatitude { get; set; }
    public double DeliveryLongitude { get; set; }
    public string? Note { get; set; }

    public decimal SubTotal { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal DiscountAmount { get; set; } = 0m;
    public decimal TotalAmount { get; set; }

    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.CashOnDelivery;
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;
    public OrderStatus Status { get; set; } = OrderStatus.Placed;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public DateTime? DriverAssignedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }

    // Navigation properties
    public ApplicationUser Customer { get; set; } = null!;
    public Restaurant Restaurant { get; set; } = null!;
    public DriverProfile? Driver { get; set; }
    public Voucher? Voucher { get; set; }
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
}

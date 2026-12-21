using System.ComponentModel.DataAnnotations;
using FoodOrder.Models.Enums;

namespace FoodOrder.Models.ViewModels;

public class DriverOrderCardViewModel
{
    public int Id { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public string RestaurantName { get; set; } = string.Empty;
    public string RestaurantAddress { get; set; } = string.Empty;
    public string? RestaurantPhone { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }
    public string DeliveryAddress { get; set; } = string.Empty;
    public string? Note { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal TotalAmount { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public OrderStatus Status { get; set; }
    public int? DriverId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DriverAssignedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }

    public decimal CodAmountToCollect =>
        PaymentMethod == PaymentMethod.CashOnDelivery && PaymentStatus != PaymentStatus.Paid
            ? TotalAmount
            : 0m;
}

public class DriverDashboardViewModel
{
    public string DriverName { get; set; } = string.Empty;
    public string VehicleType { get; set; } = string.Empty;
    public string LicensePlate { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
    public decimal WalletBalance { get; set; }
    public decimal TodayEarnings { get; set; }
    public decimal WeekEarnings { get; set; }
    public decimal TotalEarnings { get; set; }
    public int DeliveredCount { get; set; }
    public int DeliveringCount { get; set; }
    public int ActiveOrderCount { get; set; }
    public int MaxActiveDeliveries { get; set; }
    public int AvailableCount { get; set; }
    public double AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public List<DriverOrderCardViewModel> AvailableOrders { get; set; } = new();
    public List<DriverOrderCardViewModel> MyOrders { get; set; } = new();
}

public class DriverOrderItemViewModel
{
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string? Note { get; set; }
    public List<string> Options { get; set; } = new();
}

public class DriverOrderDetailsViewModel
{
    public DriverOrderCardViewModel Order { get; set; } = null!;
    public decimal SubTotal { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal DiscountAmount { get; set; }
    public List<DriverOrderItemViewModel> Items { get; set; } = new();
    public bool IsMine { get; set; }
    public bool DriverIsAvailable { get; set; }
    public double RestaurantLatitude { get; set; }
    public double RestaurantLongitude { get; set; }
    public double DeliveryLatitude { get; set; }
    public double DeliveryLongitude { get; set; }
    public double? DriverLatitude { get; set; }
    public double? DriverLongitude { get; set; }
}

public class DriverHistoryViewModel
{
    public string? SearchCode { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public List<DriverOrderCardViewModel> Orders { get; set; } = new();
    public int TotalCount { get; set; }
    public decimal TotalEarnings { get; set; }
    public decimal WalletBalance { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public int TotalPages { get; set; }
}

public class DriverReviewItemViewModel
{
    public string OrderCode { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class DriverProfileViewModel
{
    [Required(ErrorMessage = "Vui lòng chọn loại phương tiện.")]
    [StringLength(50, ErrorMessage = "Loại xe tối đa 50 ký tự.")]
    [Display(Name = "Loại phương tiện")]
    public string VehicleType { get; set; } = "Xe máy";

    [Required(ErrorMessage = "Vui lòng nhập biển số xe.")]
    [StringLength(30, ErrorMessage = "Biển số xe tối đa 30 ký tự.")]
    [Display(Name = "Biển số xe")]
    public string LicensePlate { get; set; } = string.Empty;

    public bool HasProfile { get; set; }
    public bool IsApproved { get; set; }
    public bool IsAvailable { get; set; }
    public decimal WalletBalance { get; set; }
    public int DeliveredCount { get; set; }
    public double AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public List<DriverReviewItemViewModel> RecentReviews { get; set; } = new();
}

public static class OrderStatusDisplay
{
    public static string Label(OrderStatus s) => s switch
    {
        OrderStatus.Placed => "Đã đặt",
        OrderStatus.Accepted => "Quán đã nhận",
        OrderStatus.Preparing => "Đang chuẩn bị",
        OrderStatus.Delivering => "Đang giao",
        OrderStatus.Delivered => "Đã giao",
        OrderStatus.Cancelled => "Đã hủy",
        _ => s.ToString()
    };

    public static string Css(OrderStatus s) => s switch
    {
        OrderStatus.Placed => "bg-secondary",
        OrderStatus.Accepted => "bg-info text-dark",
        OrderStatus.Preparing => "bg-warning text-dark",
        OrderStatus.Delivering => "bg-primary",
        OrderStatus.Delivered => "bg-success",
        OrderStatus.Cancelled => "bg-danger",
        _ => "bg-secondary"
    };

    public static string Payment(PaymentMethod m) =>
        m == PaymentMethod.CashOnDelivery ? "Tiền mặt (COD)" : "Thanh toán online";

    public static string PaymentStatusLabel(PaymentStatus s) => s switch
    {
        PaymentStatus.Pending => "Chờ thanh toán",
        PaymentStatus.Paid => "Đã thanh toán",
        PaymentStatus.Failed => "Thanh toán thất bại",
        PaymentStatus.Refunded => "Đã hoàn tiền",
        _ => s.ToString()
    };

    public static string PaymentStatusCss(PaymentStatus s) => s switch
    {
        PaymentStatus.Pending => "bg-warning-subtle text-warning-emphasis",
        PaymentStatus.Paid => "bg-success-subtle text-success",
        PaymentStatus.Failed => "bg-danger-subtle text-danger",
        PaymentStatus.Refunded => "bg-secondary-subtle text-secondary",
        _ => "bg-secondary-subtle text-secondary"
    };
}

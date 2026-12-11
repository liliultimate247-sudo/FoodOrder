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
    public decimal TotalAmount { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public OrderStatus Status { get; set; }
    public int? DriverId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DriverAssignedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
}

public class DriverDashboardViewModel
{
    public string DriverName { get; set; } = string.Empty;
    public int DeliveredCount { get; set; }
    public int DeliveringCount { get; set; }
    public int AvailableCount { get; set; }
    public List<DriverOrderCardViewModel> AvailableOrders { get; set; } = new();
    public List<DriverOrderCardViewModel> MyOrders { get; set; } = new();
}

public class DriverOrderItemViewModel
{
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string? Note { get; set; }
}

public class DriverOrderDetailsViewModel
{
    public DriverOrderCardViewModel Order { get; set; } = null!;
    public decimal SubTotal { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal DiscountAmount { get; set; }
    public List<DriverOrderItemViewModel> Items { get; set; } = new();
    public bool IsMine { get; set; }
}

public class DriverHistoryViewModel
{
    public string? SearchCode { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public List<DriverOrderCardViewModel> Orders { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public int TotalPages { get; set; }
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
}

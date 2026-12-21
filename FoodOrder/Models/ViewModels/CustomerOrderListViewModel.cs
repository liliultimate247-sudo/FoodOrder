using FoodOrder.Models.Entities;

namespace FoodOrder.Models.ViewModels;

public class CustomerOrderListViewModel
{
    // null = tất cả, "active" = đang xử lý (Placed/Accepted/Preparing), "delivering" = đang giao, "delivered" = đã giao, "cancelled" = đã hủy
    public string? Filter { get; set; }
    public List<Order> Orders { get; set; } = new();

    public int AllCount { get; set; }
    public int ProcessingCount { get; set; }
    public int DeliveringCount { get; set; }
    public int DeliveredCount { get; set; }
    public int CancelledCount { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public int TotalPages { get; set; }
}

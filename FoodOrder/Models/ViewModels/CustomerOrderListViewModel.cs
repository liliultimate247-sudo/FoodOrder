using FoodOrder.Models.Entities;

namespace FoodOrder.Models.ViewModels;

public class CustomerOrderListViewModel
{
    // null = tất cả, "active" = đang xử lý, "delivered" = đã giao, "cancelled" = đã hủy
    public string? Filter { get; set; }
    public List<Order> Orders { get; set; } = new();

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public int TotalPages { get; set; }
}

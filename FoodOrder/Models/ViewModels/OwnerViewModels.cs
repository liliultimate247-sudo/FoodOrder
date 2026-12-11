using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Models.Inputs;

namespace FoodOrder.Models.ViewModels;

public class OwnerDashboardViewModel
{
    public Restaurant Restaurant { get; set; } = null!;
    public int NewOrderCount { get; set; }
    public int InProgressCount { get; set; }
    public int DeliveredTodayCount { get; set; }
    public decimal RevenueToday { get; set; }
    public int MenuItemCount { get; set; }
    public int SoldOutCount { get; set; }
    public List<Order> NewOrders { get; set; } = new();
    public List<Order> InProgressOrders { get; set; } = new();
}

public class OwnerOrderListViewModel
{
    // "new" = chờ nhận, "processing" = đã nhận / đang chuẩn bị
    public string Tab { get; set; } = "new";
    public int NewCount { get; set; }
    public int ProcessingCount { get; set; }
    public List<Order> Orders { get; set; } = new();
}

public class OwnerHistoryViewModel
{
    public OrderStatus? Status { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? Keyword { get; set; }

    public List<Order> Orders { get; set; } = new();
    public int TotalCount { get; set; }
    public decimal TotalRevenue { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; }
}

public class OwnerMenuViewModel
{
    public int? CategoryId { get; set; }
    public string? Keyword { get; set; }
    // null = tất cả, true = còn món, false = hết món
    public bool? Available { get; set; }
    public List<Category> Categories { get; set; } = new();
    public List<MenuItem> Items { get; set; } = new();
    public int TotalItems { get; set; }
}

public class OwnerCategoryViewModel
{
    public List<Category> Categories { get; set; } = new();
    public CategoryInput NewCategory { get; set; } = new();
}

public class OwnerMenuItemFormViewModel
{
    public MenuItemInput Input { get; set; } = new();
    public List<Category> Categories { get; set; } = new();
}

public class OwnerProfileViewModel
{
    public RestaurantProfileInput Input { get; set; } = new();
    public bool IsNew { get; set; }
    public RestaurantStatus? Status { get; set; }
}

using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;

namespace FoodOrder.Models.ViewModels;

public class AdminDashboardViewModel
{
    // Revenue & Financial KPIs
    public decimal TotalRevenueAllTime { get; set; }
    public decimal RevenueThisMonth { get; set; }
    public decimal RevenueToday { get; set; }
    public decimal AverageOrderValue { get; set; }
    public decimal TotalVoucherDiscount { get; set; }

    // Order KPIs
    public int TotalOrders { get; set; }
    public int DeliveredOrders { get; set; }
    public int ActiveOrders { get; set; }
    public int CancelledOrders { get; set; }
    public double CompletionRate { get; set; }

    // Users & Drivers KPIs
    public int TotalUsers { get; set; }
    public int TotalCustomers { get; set; }
    public int TotalOwners { get; set; }
    public int TotalDrivers { get; set; }
    public int OnlineDrivers { get; set; }
    public int PendingDrivers { get; set; }

    // Restaurants & Certifications KPIs
    public int TotalRestaurants { get; set; }
    public int ApprovedRestaurants { get; set; }
    public int PendingRestaurants { get; set; }
    public int SuspendedRestaurants { get; set; }
    public int VerifiedCertifications { get; set; }
    public int PendingCertifications { get; set; }

    // Menu & Vouchers KPIs
    public int TotalMenuItems { get; set; }
    public int ApprovedMenuItems { get; set; }
    public int PendingMenuItems { get; set; }
    public int RejectedMenuItems { get; set; }
    public int ActiveVouchers { get; set; }

    // Charts & Lists
    public List<string> MonthLabels { get; set; } = new();
    public List<int> MonthlyOrderCounts { get; set; } = new();
    public List<decimal> MonthlyRevenues { get; set; } = new();
    public List<AdminOrderStatusMetric> StatusBreakdown { get; set; } = new();
    public List<AdminTopRestaurantMetric> TopRestaurants { get; set; } = new();
    public List<Order> RecentOrders { get; set; } = new();
}

public class AdminOrderStatusMetric
{
    public OrderStatus Status { get; set; }
    public string Label { get; set; } = string.Empty;
    public int Count { get; set; }
    public string Color { get; set; } = "#6b7280";
}

public class AdminTopRestaurantMetric
{
    public int RestaurantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string Area { get; set; } = string.Empty;
    public string CuisineType { get; set; } = string.Empty;
    public double AverageRating { get; set; }
    public int DeliveredOrders { get; set; }
    public decimal Revenue { get; set; }
}

public class AdminMenuManagementViewModel
{
    public string? Search { get; set; }
    public int? RestaurantId { get; set; }
    public FoodApprovalStatus? ApprovalStatus { get; set; }
    public RestaurantStatus? RestaurantStatus { get; set; }

    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int TotalMatchedRestaurants { get; set; }

    public int TotalRestaurants { get; set; }
    public int TotalDishes { get; set; }
    public int ApprovedDishes { get; set; }
    public int PendingDishes { get; set; }
    public int RejectedDishes { get; set; }

    public List<AdminRestaurantFilterOption> AllRestaurants { get; set; } = new();
    public List<AdminRestaurantMenuGroup> Groups { get; set; } = new();
}

public class AdminRestaurantFilterOption
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
}

public class AdminRestaurantMenuGroup
{
    public int RestaurantId { get; set; }
    public string RestaurantName { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string CuisineType { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public RestaurantStatus Status { get; set; }
    public List<AdminMenuDishTileDto> Items { get; set; } = new();
    public int TotalItemsInRestaurant { get; set; }
    public int PendingCount { get; set; }
}

public class AdminMenuDishTileDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string? ImageUrl { get; set; }
    public FoodApprovalStatus ApprovalStatus { get; set; }
    public bool IsAvailable { get; set; }
}

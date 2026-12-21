using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Models.Inputs;

namespace FoodOrder.Models.ViewModels;

public class OwnerShellViewModel
{
    public Restaurant? Restaurant { get; set; }
    public int NewOrderCount { get; set; }
    public int ProcessingOrderCount { get; set; }
    public int SoldOutCount { get; set; }
    public int PendingMenuCount { get; set; }
    public int CategoryCount { get; set; }
    public VerificationStatus CertificationStatus { get; set; } = VerificationStatus.Unverified;
    public string OwnerDisplayName { get; set; } = "Chủ quán";
    public string ActiveTab { get; set; } = "index";
    public string PageTitle { get; set; } = "Kênh Chủ Quán";
    public string? PageSubtitle { get; set; }
    public bool IsOnboarding { get; set; }
}

public class OwnerDashboardViewModel
{
    public Restaurant Restaurant { get; set; } = null!;
    public int NewOrderCount { get; set; }
    public int InProgressCount { get; set; }
    public int DeliveredTodayCount { get; set; }
    public decimal RevenueToday { get; set; }
    public decimal RevenueYesterday { get; set; }
    public decimal RevenueThisMonth { get; set; }
    public int TotalOrdersAllTime { get; set; }
    public int DeliveredAllTimeCount { get; set; }
    public int CancelledAllTimeCount { get; set; }
    public decimal AverageOrderValue { get; set; }
    public double CompletionRate { get; set; }

    public int CategoryCount { get; set; }
    public int MenuItemCount { get; set; }
    public int ApprovedMenuCount { get; set; }
    public int PendingMenuCount { get; set; }
    public int RejectedMenuCount { get; set; }
    public int SoldOutCount { get; set; }

    public RestaurantCertification? LatestCertification { get; set; }
    public List<Order> NewOrders { get; set; } = new();
    public List<Order> InProgressOrders { get; set; } = new();
    public List<MenuItem> AlertMenuItems { get; set; } = new();
    public OwnerDashboardChartPayload InitialCharts { get; set; } = new();
}

public class OwnerDashboardChartPayload
{
    public string Range { get; set; } = "6m";
    public string RangeLabel { get; set; } = "6 tháng gần nhất";
    public decimal PeriodRevenue { get; set; }
    public int PeriodOrders { get; set; }
    public int PeriodDelivered { get; set; }
    public int PeriodCancelled { get; set; }
    public decimal PeriodAvgOrderValue { get; set; }
    public double PeriodCompletionRate { get; set; }
    public string PeakHourLabel { get; set; } = "Chưa có dữ liệu";
    public List<ChartPeriodBucket> Series { get; set; } = new();
    public List<StatusBreakdownItem> StatusBreakdown { get; set; } = new();
    public List<TopDishMetric> TopDishes { get; set; } = new();
    public List<PeakHourBucket> PeakHours { get; set; } = new();
}

public class ChartPeriodBucket
{
    public string Label { get; set; } = string.Empty;
    public string FromDate { get; set; } = string.Empty;
    public string ToDate { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public int OrderCount { get; set; }
    public int DeliveredCount { get; set; }
    public int CancelledCount { get; set; }
    public decimal AvgOrderValue { get; set; }
}

public class StatusBreakdownItem
{
    public string StatusKey { get; set; } = string.Empty;
    public int StatusValue { get; set; }
    public string Label { get; set; } = string.Empty;
    public int Count { get; set; }
    public string Color { get; set; } = "#6b7280";
}

public class TopDishMetric
{
    public int MenuItemId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public int QuantitySold { get; set; }
    public decimal Revenue { get; set; }
}

public class PeakHourBucket
{
    public string Label { get; set; } = string.Empty;
    public int HourStart { get; set; }
    public int OrderCount { get; set; }
    public decimal Revenue { get; set; }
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
    public int DeliveredCount { get; set; }
    public int CancelledCount { get; set; }
    public decimal TotalRevenue { get; set; }
    public decimal AverageOrderValue { get; set; }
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
    public int AvailableCount { get; set; }
    public int SoldOutCount { get; set; }
    public int PendingApprovalCount { get; set; }
    public int RejectedCount { get; set; }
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
    public List<MenuOption> Options { get; set; } = new();
    public FoodApprovalStatus? CurrentApprovalStatus { get; set; }
}

public class OwnerVouchersViewModel
{
    public Restaurant Restaurant { get; set; } = null!;
    public List<Voucher> Vouchers { get; set; } = new();
    public VoucherFormInput Form { get; set; } = new();
}

public class OwnerProfileViewModel
{
    public RestaurantProfileInput Input { get; set; } = new();
    public bool IsNew { get; set; }
    public RestaurantStatus? Status { get; set; }
}

public class OwnerPartnerHubViewModel
{
    public Restaurant MyRestaurant { get; set; } = null!;
    public RestaurantCertification? MyCertification { get; set; }
    public int MyCategoryCount { get; set; }
    public int MyMenuCount { get; set; }
    public List<RestaurantCertification> VerifiedRestaurants { get; set; } = new();
}

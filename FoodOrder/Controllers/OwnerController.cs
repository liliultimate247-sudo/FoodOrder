using System.Globalization;
using FoodOrder.Data;
using FoodOrder.Hubs;
using FoodOrder.Infrastructure;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Models.Inputs;
using FoodOrder.Models.ViewModels;
using FoodOrder.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Controllers
{
    // Quản lý Nhà hàng & Thực đơn cho Chủ quán:
    // hồ sơ quán, danh mục, món ăn, đơn hàng đến và lịch sử đơn.
    [Authorize(Roles = "RestaurantOwner")]
    public class OwnerController : Controller
    {
        private const int HistoryPageSize = 10;

        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _env;
        private readonly IMenuItemApprovalService _menuApprovalService;
        private readonly IRestaurantCertificationService _certificationService;
        private readonly IHubContext<OrderTrackingHub> _hubContext;
        private readonly IDriverDispatchService _dispatchService;
        private readonly IEmailNotificationService _emailService;
        private readonly IReportExportService _reportExportService;

        public OwnerController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment env,
            IMenuItemApprovalService menuApprovalService,
            IRestaurantCertificationService certificationService,
            IHubContext<OrderTrackingHub> hubContext,
            IDriverDispatchService dispatchService,
            IEmailNotificationService emailService,
            IReportExportService reportExportService)
        {
            _context = context;
            _userManager = userManager;
            _env = env;
            _menuApprovalService = menuApprovalService;
            _certificationService = certificationService;
            _hubContext = hubContext;
            _dispatchService = dispatchService;
            _emailService = emailService;
            _reportExportService = reportExportService;
        }

        // Mỗi chủ quán quản lý 1 quán (quán tạo đầu tiên)
        private Task<Restaurant?> GetMyRestaurantAsync(bool tracking = false)
        {
            var ownerId = _userManager.GetUserId(User);
            var query = _context.Restaurants.Where(r => r.OwnerId == ownerId).OrderBy(r => r.Id);
            return tracking ? query.FirstOrDefaultAsync() : query.AsNoTracking().FirstOrDefaultAsync();
        }

        private IActionResult RedirectToRegister()
        {
            TempData["Error"] = "Bạn chưa có quán. Hãy đăng ký thông tin quán trước.";
            return RedirectToAction(nameof(Profile));
        }

        private IActionResult RedirectBack(string? returnUrl, string fallbackAction, object? routeValues = null)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }
            return RedirectToAction(fallbackAction, routeValues);
        }

        // ================== TỔNG QUAN ==================

        // GET /Owner
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToAction(nameof(Profile));
            }

            var todayLocal = DateTime.Today;
            var todayStartUtc = DateTime.SpecifyKind(todayLocal, DateTimeKind.Local).ToUniversalTime();
            var yesterdayStartUtc = DateTime.SpecifyKind(todayLocal.AddDays(-1), DateTimeKind.Local).ToUniversalTime();
            var monthStartUtc = DateTime.SpecifyKind(new DateTime(todayLocal.Year, todayLocal.Month, 1), DateTimeKind.Local).ToUniversalTime();

            var orders = _context.Orders.AsNoTracking().Where(o => o.RestaurantId == restaurant.Id);
            var menuItems = _context.MenuItems.AsNoTracking().Where(m => m.RestaurantId == restaurant.Id && !m.IsDeleted);

            var totalAllTime = await orders.CountAsync();
            var deliveredAllTime = await orders.CountAsync(o => o.Status == OrderStatus.Delivered);
            var cancelledAllTime = await orders.CountAsync(o => o.Status == OrderStatus.Cancelled);
            var revenueAllTime = await orders
                .Where(o => o.Status == OrderStatus.Delivered)
                .SumAsync(o => (decimal?)o.SubTotal) ?? 0m;

            var latestCert = await _context.RestaurantCertifications.AsNoTracking()
                .Where(c => c.RestaurantId == restaurant.Id)
                .OrderByDescending(c => c.CreatedAt)
                .FirstOrDefaultAsync();

            var alertItems = await menuItems
                .Include(m => m.Category)
                .Where(m => !m.IsAvailable || m.ApprovalStatus != FoodApprovalStatus.Approved)
                .OrderBy(m => m.ApprovalStatus == FoodApprovalStatus.Rejected ? 0 : m.ApprovalStatus == FoodApprovalStatus.Pending ? 1 : 2)
                .ThenBy(m => m.Name)
                .Take(6)
                .ToListAsync();

            var initialCharts = await BuildDashboardStatsAsync(restaurant.Id, "6m");

            var vm = new OwnerDashboardViewModel
            {
                Restaurant = restaurant,
                NewOrderCount = await orders.CountAsync(o => o.Status == OrderStatus.Placed),
                InProgressCount = await orders.CountAsync(o => o.Status == OrderStatus.Accepted || o.Status == OrderStatus.Preparing),
                DeliveredTodayCount = await orders.CountAsync(o => o.Status == OrderStatus.Delivered && o.CreatedAt >= todayStartUtc),
                RevenueToday = await orders
                    .Where(o => o.Status == OrderStatus.Delivered && o.CreatedAt >= todayStartUtc)
                    .SumAsync(o => (decimal?)o.SubTotal) ?? 0m,
                RevenueYesterday = await orders
                    .Where(o => o.Status == OrderStatus.Delivered && o.CreatedAt >= yesterdayStartUtc && o.CreatedAt < todayStartUtc)
                    .SumAsync(o => (decimal?)o.SubTotal) ?? 0m,
                RevenueThisMonth = await orders
                    .Where(o => o.Status == OrderStatus.Delivered && o.CreatedAt >= monthStartUtc)
                    .SumAsync(o => (decimal?)o.SubTotal) ?? 0m,
                TotalOrdersAllTime = totalAllTime,
                DeliveredAllTimeCount = deliveredAllTime,
                CancelledAllTimeCount = cancelledAllTime,
                AverageOrderValue = deliveredAllTime > 0 ? Math.Round(revenueAllTime / deliveredAllTime, 0) : 0m,
                CompletionRate = totalAllTime > 0 ? Math.Round((double)deliveredAllTime / totalAllTime * 100.0, 1) : 0.0,
                CategoryCount = await _context.Categories.AsNoTracking().CountAsync(c => c.RestaurantId == restaurant.Id),
                MenuItemCount = await menuItems.CountAsync(),
                ApprovedMenuCount = await menuItems.CountAsync(m => m.ApprovalStatus == FoodApprovalStatus.Approved),
                PendingMenuCount = await menuItems.CountAsync(m => m.ApprovalStatus == FoodApprovalStatus.Pending),
                RejectedMenuCount = await menuItems.CountAsync(m => m.ApprovalStatus == FoodApprovalStatus.Rejected),
                SoldOutCount = await menuItems.CountAsync(m => !m.IsAvailable),
                LatestCertification = latestCert,
                AlertMenuItems = alertItems,
                InitialCharts = initialCharts,
                NewOrders = await OrderCardQuery(restaurant.Id)
                    .Where(o => o.Status == OrderStatus.Placed)
                    .OrderBy(o => o.CreatedAt)
                    .Take(3)
                    .ToListAsync(),
                InProgressOrders = await OrderCardQuery(restaurant.Id)
                    .Where(o => o.Status == OrderStatus.Accepted || o.Status == OrderStatus.Preparing)
                    .OrderBy(o => o.CreatedAt)
                    .Take(3)
                    .ToListAsync()
            };

            return View(vm);
        }

        // GET /Owner/DashboardStats?range=7d|30d|6m|12m
        [HttpGet]
        public async Task<IActionResult> DashboardStats(string range = "6m")
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return NotFound();
            }

            var payload = await BuildDashboardStatsAsync(restaurant.Id, range);
            return Json(payload);
        }

        private async Task<OwnerDashboardChartPayload> BuildDashboardStatsAsync(int restaurantId, string? range)
        {
            var normalized = (range ?? "6m").ToLowerInvariant() switch
            {
                "7d" => "7d",
                "30d" => "30d",
                "12m" => "12m",
                _ => "6m"
            };

            var todayLocal = DateTime.Today;
            DateTime startLocal;
            string rangeLabel;

            switch (normalized)
            {
                case "7d":
                    startLocal = todayLocal.AddDays(-6);
                    rangeLabel = "7 ngày gần nhất";
                    break;
                case "30d":
                    startLocal = todayLocal.AddDays(-29);
                    rangeLabel = "30 ngày gần nhất";
                    break;
                case "12m":
                    startLocal = new DateTime(todayLocal.Year, todayLocal.Month, 1).AddMonths(-11);
                    rangeLabel = "12 tháng gần nhất";
                    break;
                default:
                    startLocal = new DateTime(todayLocal.Year, todayLocal.Month, 1).AddMonths(-5);
                    rangeLabel = "6 tháng gần nhất";
                    break;
            }

            var startUtc = DateTime.SpecifyKind(startLocal, DateTimeKind.Local).ToUniversalTime();

            var periodOrders = await _context.Orders.AsNoTracking()
                .Where(o => o.RestaurantId == restaurantId && o.CreatedAt >= startUtc)
                .Select(o => new
                {
                    o.Id,
                    o.Status,
                    o.SubTotal,
                    o.CreatedAt
                })
                .ToListAsync();

            var localOrders = periodOrders
                .Select(o => new
                {
                    o.Id,
                    o.Status,
                    o.SubTotal,
                    LocalTime = o.CreatedAt.ToLocalTime()
                })
                .ToList();

            var series = new List<ChartPeriodBucket>();
            if (normalized is "7d" or "30d")
            {
                var days = normalized == "7d" ? 7 : 30;
                for (var i = 0; i < days; i++)
                {
                    var d = startLocal.AddDays(i);
                    var dayOrders = localOrders.Where(o => o.LocalTime.Date == d.Date).ToList();
                    var delivered = dayOrders.Where(o => o.Status == OrderStatus.Delivered).ToList();
                    var cancelled = dayOrders.Count(o => o.Status == OrderStatus.Cancelled);
                    var rev = delivered.Sum(o => o.SubTotal);
                    series.Add(new ChartPeriodBucket
                    {
                        Label = d.ToString("dd/MM"),
                        FromDate = d.ToString("yyyy-MM-dd"),
                        ToDate = d.ToString("yyyy-MM-dd"),
                        Revenue = rev,
                        OrderCount = dayOrders.Count,
                        DeliveredCount = delivered.Count,
                        CancelledCount = cancelled,
                        AvgOrderValue = delivered.Count > 0 ? Math.Round(rev / delivered.Count, 0) : 0m
                    });
                }
            }
            else
            {
                var months = normalized == "12m" ? 12 : 6;
                for (var i = 0; i < months; i++)
                {
                    var mStart = startLocal.AddMonths(i);
                    var mEnd = mStart.AddMonths(1).AddDays(-1);
                    var monthOrders = localOrders.Where(o => o.LocalTime.Year == mStart.Year && o.LocalTime.Month == mStart.Month).ToList();
                    var delivered = monthOrders.Where(o => o.Status == OrderStatus.Delivered).ToList();
                    var cancelled = monthOrders.Count(o => o.Status == OrderStatus.Cancelled);
                    var rev = delivered.Sum(o => o.SubTotal);
                    series.Add(new ChartPeriodBucket
                    {
                        Label = $"T{mStart.Month}/{mStart.Year}",
                        FromDate = mStart.ToString("yyyy-MM-dd"),
                        ToDate = mEnd.ToString("yyyy-MM-dd"),
                        Revenue = rev,
                        OrderCount = monthOrders.Count,
                        DeliveredCount = delivered.Count,
                        CancelledCount = cancelled,
                        AvgOrderValue = delivered.Count > 0 ? Math.Round(rev / delivered.Count, 0) : 0m
                    });
                }
            }

            var statusMeta = new (OrderStatus Status, string Color)[]
            {
                (OrderStatus.Placed, "#f59e0b"),
                (OrderStatus.Accepted, "#3b82f6"),
                (OrderStatus.Preparing, "#ea580c"),
                (OrderStatus.Delivering, "#8b5cf6"),
                (OrderStatus.Delivered, "#16a34a"),
                (OrderStatus.Cancelled, "#dc2626")
            };

            var statusBreakdown = statusMeta.Select(s => new StatusBreakdownItem
            {
                StatusKey = s.Status.ToString(),
                StatusValue = (int)s.Status,
                Label = s.Status.GetDisplayName(),
                Count = localOrders.Count(o => o.Status == s.Status),
                Color = s.Color
            }).ToList();

            var topDishes = await _context.OrderItems.AsNoTracking()
                .Where(oi => oi.Order.RestaurantId == restaurantId
                          && oi.Order.CreatedAt >= startUtc
                          && oi.Order.Status != OrderStatus.Cancelled)
                .GroupBy(oi => new { oi.MenuItemId, oi.MenuItem.Name, CategoryName = oi.MenuItem.Category.Name })
                .Select(g => new TopDishMetric
                {
                    MenuItemId = g.Key.MenuItemId,
                    Name = g.Key.Name,
                    CategoryName = g.Key.CategoryName,
                    QuantitySold = g.Sum(x => x.Quantity),
                    Revenue = g.Sum(x => x.UnitPrice * x.Quantity)
                })
                .OrderByDescending(x => x.Revenue)
                .ThenByDescending(x => x.QuantitySold)
                .Take(6)
                .ToListAsync();

            var slotRanges = new (int Start, int End, string Label)[]
            {
                (6, 9, "06h–09h"),
                (9, 11, "09h–11h"),
                (11, 14, "11h–14h"),
                (14, 17, "14h–17h"),
                (17, 20, "17h–20h"),
                (20, 23, "20h–23h"),
                (23, 6, "23h–06h")
            };

            var peakHours = slotRanges.Select(slot =>
            {
                var matching = localOrders.Where(o =>
                    slot.Start < slot.End
                        ? o.LocalTime.Hour >= slot.Start && o.LocalTime.Hour < slot.End
                        : o.LocalTime.Hour >= slot.Start || o.LocalTime.Hour < slot.End).ToList();
                return new PeakHourBucket
                {
                    Label = slot.Label,
                    HourStart = slot.Start,
                    OrderCount = matching.Count,
                    Revenue = matching.Where(o => o.Status == OrderStatus.Delivered).Sum(o => o.SubTotal)
                };
            }).ToList();

            var busiestSlot = peakHours.OrderByDescending(p => p.OrderCount).ThenByDescending(p => p.Revenue).FirstOrDefault();
            var periodDeliveredCount = localOrders.Count(o => o.Status == OrderStatus.Delivered);
            var periodCancelledCount = localOrders.Count(o => o.Status == OrderStatus.Cancelled);
            var periodRevenue = localOrders.Where(o => o.Status == OrderStatus.Delivered).Sum(o => o.SubTotal);

            return new OwnerDashboardChartPayload
            {
                Range = normalized,
                RangeLabel = rangeLabel,
                PeriodRevenue = periodRevenue,
                PeriodOrders = localOrders.Count,
                PeriodDelivered = periodDeliveredCount,
                PeriodCancelled = periodCancelledCount,
                PeriodAvgOrderValue = periodDeliveredCount > 0 ? Math.Round(periodRevenue / periodDeliveredCount, 0) : 0m,
                PeriodCompletionRate = localOrders.Count > 0 ? Math.Round((double)periodDeliveredCount / localOrders.Count * 100.0, 1) : 0.0,
                PeakHourLabel = busiestSlot != null && busiestSlot.OrderCount > 0 ? $"{busiestSlot.Label} ({busiestSlot.OrderCount} đơn)" : "Chưa có đơn trong kỳ",
                Series = series,
                StatusBreakdown = statusBreakdown,
                TopDishes = topDishes,
                PeakHours = peakHours
            };
        }

        private IActionResult? EnsureNotSuspended(Restaurant restaurant)
        {
            if (restaurant.Status != RestaurantStatus.Suspended)
            {
                return null;
            }

            TempData["Error"] = "Nhà hàng đang bị tạm khóa, không thể thực hiện thao tác này.";
            return RedirectToAction(nameof(Index));
        }

        // POST /Owner/ToggleOpen -> bật/tắt nhận đơn nhanh
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleOpen(string? returnUrl)
        {
            var restaurant = await GetMyRestaurantAsync(tracking: true);
            if (restaurant == null)
            {
                return RedirectToRegister();
            }
            if (EnsureNotSuspended(restaurant) is { } blocked)
            {
                return blocked;
            }

            restaurant.IsOpen = !restaurant.IsOpen;
            await _context.SaveChangesAsync();
            TempData["Message"] = restaurant.IsOpen ? "Quán đã mở cửa, bắt đầu nhận đơn." : "Quán đã tạm đóng, khách không thể đặt món.";
            return RedirectBack(returnUrl, nameof(Index));
        }

        // ================== HỒ SƠ QUÁN ==================

        // GET /Owner/Profile -> đăng ký quán (lần đầu) hoặc cập nhật hồ sơ
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return View(new OwnerProfileViewModel { IsNew = true });
            }

            var (open, close) = ParseOpeningHours(restaurant.OpeningHours);
            return View(new OwnerProfileViewModel
            {
                IsNew = false,
                Status = restaurant.Status,
                Input = new RestaurantProfileInput
                {
                    Name = restaurant.Name,
                    Description = restaurant.Description,
                    Address = restaurant.Address,
                    Area = restaurant.Area,
                    CuisineType = restaurant.CuisineType,
                    Phone = restaurant.Phone,
                    OpenTime = open,
                    CloseTime = close,
                    Latitude = restaurant.Latitude.ToString(CultureInfo.InvariantCulture),
                    Longitude = restaurant.Longitude.ToString(CultureInfo.InvariantCulture),
                    IsOpen = restaurant.IsOpen,
                    ImageUrl = IsExternalUrl(restaurant.ImageUrl) ? restaurant.ImageUrl : null,
                    CurrentImageUrl = restaurant.ImageUrl
                }
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile([Bind(Prefix = "Input")] RestaurantProfileInput input)
        {
            var restaurant = await GetMyRestaurantAsync(tracking: true);
            var isNew = restaurant == null;

            if (input.ImageFile != null && ImageUploadHelper.Validate(input.ImageFile) is string imageError)
            {
                ModelState.AddModelError("Input.ImageFile", imageError);
            }
            var latitude = ParseCoordinate(input.Latitude, 90, "Input.Latitude", "Vĩ độ phải từ -90 đến 90.");
            var longitude = ParseCoordinate(input.Longitude, 180, "Input.Longitude", "Kinh độ phải từ -180 đến 180.");
            if (input.OpenTime == input.CloseTime)
            {
                ModelState.AddModelError("Input.CloseTime", "Giờ đóng cửa phải khác giờ mở cửa.");
            }

            if (!ModelState.IsValid)
            {
                input.CurrentImageUrl = restaurant?.ImageUrl;
                return View(new OwnerProfileViewModel { Input = input, IsNew = isNew, Status = restaurant?.Status });
            }

            if (restaurant == null)
            {
                restaurant = new Restaurant
                {
                    OwnerId = _userManager.GetUserId(User)!,
                    Status = RestaurantStatus.PendingApproval,
                    CreatedAt = DateTime.UtcNow
                };
                _context.Restaurants.Add(restaurant);
            }

            restaurant.Name = input.Name.Trim();
            restaurant.Description = input.Description?.Trim();
            restaurant.Address = input.Address.Trim();
            restaurant.Area = input.Area.Trim();
            restaurant.CuisineType = input.CuisineType.Trim();
            restaurant.Phone = input.Phone.Trim();
            restaurant.OpeningHours = $"{input.OpenTime:HH\\:mm} - {input.CloseTime:HH\\:mm}";
            restaurant.Latitude = latitude;
            restaurant.Longitude = longitude;
            restaurant.IsOpen = input.IsOpen;
            restaurant.ImageUrl = await ResolveImageAsync(input.ImageFile, input.ImageUrl, restaurant.ImageUrl, "restaurants");

            await _context.SaveChangesAsync();

            if (isNew)
            {
                TempData["Message"] = "Đăng ký quán thành công! Quán đang chờ quản trị viên duyệt. Trong lúc chờ, bạn hãy tạo danh mục và món ăn.";
                return RedirectToAction(nameof(Categories));
            }

            TempData["Message"] = "Đã cập nhật hồ sơ quán.";
            return RedirectToAction(nameof(Profile));
        }

        // ================== DANH MỤC ==================

        // GET /Owner/Categories
        [HttpGet]
        public async Task<IActionResult> Categories()
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }

            return View(new OwnerCategoryViewModel
            {
                Categories = await LoadCategoriesAsync(restaurant.Id, withItems: true),
                NewCategory = new CategoryInput
                {
                    DisplayOrder = await _context.Categories.CountAsync(c => c.RestaurantId == restaurant.Id) + 1
                }
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCategory([Bind(Prefix = "NewCategory")] CategoryInput input)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }
            if (EnsureNotSuspended(restaurant) is { } blocked)
            {
                return blocked;
            }

            var name = input.Name?.Trim() ?? string.Empty;
            if (ModelState.IsValid && await _context.Categories.AnyAsync(c => c.RestaurantId == restaurant.Id && c.Name == name))
            {
                ModelState.AddModelError("NewCategory.Name", "Danh mục này đã tồn tại.");
            }

            if (!ModelState.IsValid)
            {
                return View(nameof(Categories), new OwnerCategoryViewModel
                {
                    Categories = await LoadCategoriesAsync(restaurant.Id, withItems: true),
                    NewCategory = input
                });
            }

            _context.Categories.Add(new Category
            {
                RestaurantId = restaurant.Id,
                Name = name,
                DisplayOrder = input.DisplayOrder
            });
            await _context.SaveChangesAsync();

            TempData["Message"] = $"Đã thêm danh mục \"{name}\".";
            return RedirectToAction(nameof(Categories));
        }

        // GET /Owner/EditCategory/5
        [HttpGet]
        public async Task<IActionResult> EditCategory(int id)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }

            var category = await _context.Categories.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == id && c.RestaurantId == restaurant.Id);
            if (category == null)
            {
                return NotFound();
            }

            return View(new CategoryInput { Id = category.Id, Name = category.Name, DisplayOrder = category.DisplayOrder });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCategory(int id, CategoryInput input)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }
            if (EnsureNotSuspended(restaurant) is { } blocked)
            {
                return blocked;
            }

            var category = await _context.Categories
                .FirstOrDefaultAsync(c => c.Id == id && c.RestaurantId == restaurant.Id);
            if (category == null)
            {
                return NotFound();
            }

            var name = input.Name?.Trim() ?? string.Empty;
            if (ModelState.IsValid && await _context.Categories.AnyAsync(c => c.RestaurantId == restaurant.Id && c.Id != id && c.Name == name))
            {
                ModelState.AddModelError(nameof(CategoryInput.Name), "Danh mục này đã tồn tại.");
            }
            if (!ModelState.IsValid)
            {
                input.Id = id;
                return View(input);
            }

            category.Name = name;
            category.DisplayOrder = input.DisplayOrder;
            await _context.SaveChangesAsync();

            TempData["Message"] = $"Đã cập nhật danh mục \"{name}\".";
            return RedirectToAction(nameof(Categories));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }
            if (EnsureNotSuspended(restaurant) is { } blocked)
            {
                return blocked;
            }

            var category = await _context.Categories
                .Include(c => c.MenuItems)
                .FirstOrDefaultAsync(c => c.Id == id && c.RestaurantId == restaurant.Id);
            if (category == null)
            {
                return NotFound();
            }

            // MenuItem -> Category là Restrict: không xóa được danh mục còn món
            if (category.MenuItems.Any())
            {
                TempData["Error"] = $"Danh mục \"{category.Name}\" còn {category.MenuItems.Count} món. Hãy chuyển hoặc xóa các món trước.";
                return RedirectToAction(nameof(Categories));
            }

            _context.Categories.Remove(category);
            await _context.SaveChangesAsync();
            TempData["Message"] = $"Đã xóa danh mục \"{category.Name}\".";
            return RedirectToAction(nameof(Categories));
        }

        // ================== MÓN ĂN ==================

        // GET /Owner/Menu?categoryId=1&keyword=ga&available=false
        [HttpGet]
        public async Task<IActionResult> Menu(int? categoryId, string? keyword, bool? available)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }

            var baseMenu = _context.MenuItems.AsNoTracking().Where(m => m.RestaurantId == restaurant.Id && !m.IsDeleted);
            var query = baseMenu.Include(m => m.Category).Include(m => m.Options).AsQueryable();

            if (categoryId.HasValue)
            {
                query = query.Where(m => m.CategoryId == categoryId.Value);
            }
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var kw = keyword.Trim();
                query = query.Where(m => m.Name.Contains(kw));
            }
            if (available.HasValue)
            {
                query = query.Where(m => m.IsAvailable == available.Value);
            }

            return View(new OwnerMenuViewModel
            {
                CategoryId = categoryId,
                Keyword = keyword,
                Available = available,
                Categories = await LoadCategoriesAsync(restaurant.Id),
                Items = await query
                    .OrderBy(m => m.Category.DisplayOrder).ThenBy(m => m.Category.Name).ThenBy(m => m.Name)
                    .ToListAsync(),
                TotalItems = await baseMenu.CountAsync(),
                AvailableCount = await baseMenu.CountAsync(m => m.IsAvailable),
                SoldOutCount = await baseMenu.CountAsync(m => !m.IsAvailable),
                PendingApprovalCount = await baseMenu.CountAsync(m => m.ApprovalStatus == FoodApprovalStatus.Pending),
                RejectedCount = await baseMenu.CountAsync(m => m.ApprovalStatus == FoodApprovalStatus.Rejected)
            });
        }

        // GET /Owner/CreateItem?categoryId=1
        [HttpGet]
        public async Task<IActionResult> CreateItem(int? categoryId)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }

            var categories = await LoadCategoriesAsync(restaurant.Id);
            if (categories.Count == 0)
            {
                TempData["Error"] = "Hãy tạo ít nhất một danh mục trước khi thêm món.";
                return RedirectToAction(nameof(Categories));
            }

            return View("ItemForm", new OwnerMenuItemFormViewModel
            {
                Categories = categories,
                Input = new MenuItemInput { CategoryId = categoryId ?? categories[0].Id }
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateItem([Bind(Prefix = "Input")] MenuItemInput input)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }
            if (EnsureNotSuspended(restaurant) is { } blocked)
            {
                return blocked;
            }

            await ValidateItemInputAsync(input, restaurant.Id);
            if (!ModelState.IsValid)
            {
                return View("ItemForm", new OwnerMenuItemFormViewModel { Input = input, Categories = await LoadCategoriesAsync(restaurant.Id) });
            }

            var item = new MenuItem
            {
                RestaurantId = restaurant.Id,
                CategoryId = input.CategoryId!.Value,
                Name = input.Name.Trim(),
                Description = input.Description?.Trim(),
                Price = input.Price!.Value,
                IsAvailable = input.IsAvailable,
                ApprovalStatus = FoodApprovalStatus.Pending,
                SubmittedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                ImageUrl = await ResolveImageAsync(input.ImageFile, input.ImageUrl, null, "menu")
            };
            _context.MenuItems.Add(item);
            await _context.SaveChangesAsync();

            TempData["Message"] = $"Đã thêm món \"{item.Name}\". Món đang chờ Admin duyệt để mở bán.";

            return RedirectToAction(nameof(Menu));
        }

        // GET /Owner/EditItem/5
        [HttpGet]
        public async Task<IActionResult> EditItem(int id)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }

            var item = await _context.MenuItems.AsNoTracking()
                .Include(m => m.Options.OrderBy(o => o.Id))
                .FirstOrDefaultAsync(m => m.Id == id && m.RestaurantId == restaurant.Id && !m.IsDeleted);
            if (item == null)
            {
                return NotFound();
            }

            return View("ItemForm", new OwnerMenuItemFormViewModel
            {
                Categories = await LoadCategoriesAsync(restaurant.Id),
                Options = item.Options.ToList(),
                CurrentApprovalStatus = item.ApprovalStatus,
                Input = new MenuItemInput
                {
                    Id = item.Id,
                    Name = item.Name,
                    CategoryId = item.CategoryId,
                    Price = item.Price,
                    Description = item.Description,
                    IsAvailable = item.IsAvailable,
                    ImageUrl = IsExternalUrl(item.ImageUrl) ? item.ImageUrl : null,
                    CurrentImageUrl = item.ImageUrl
                }
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditItem(int id, [Bind(Prefix = "Input")] MenuItemInput input)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }
            if (EnsureNotSuspended(restaurant) is { } blocked)
            {
                return blocked;
            }

            var existing = await _context.MenuItems.AsNoTracking()
                .Include(m => m.Options.OrderBy(o => o.Id))
                .FirstOrDefaultAsync(m => m.Id == id && m.RestaurantId == restaurant.Id && !m.IsDeleted);
            if (existing == null)
            {
                return NotFound();
            }

            await ValidateItemInputAsync(input, restaurant.Id);
            if (!ModelState.IsValid)
            {
                input.Id = id;
                input.CurrentImageUrl = existing.ImageUrl;
                return View("ItemForm", new OwnerMenuItemFormViewModel
                {
                    Input = input,
                    Categories = await LoadCategoriesAsync(restaurant.Id),
                    Options = existing.Options.ToList(),
                    CurrentApprovalStatus = existing.ApprovalStatus
                });
            }

            var wasNotPending = existing.ApprovalStatus != FoodApprovalStatus.Pending;
            var resolvedImage = await ResolveImageAsync(input.ImageFile, input.ImageUrl, existing.ImageUrl, "menu");
            var ownerId = _userManager.GetUserId(User)!;

            var updateResult = await _menuApprovalService.OwnerUpdateMenuItemAsync(
                id,
                ownerId,
                new UpdateMenuItemRequest(
                    input.CategoryId!.Value,
                    input.Name,
                    input.Description,
                    input.Price!.Value,
                    resolvedImage,
                    input.IsAvailable));

            if (!updateResult.Success)
            {
                ModelState.AddModelError(string.Empty, updateResult.ErrorMessage ?? "Không thể cập nhật món ăn.");
                input.Id = id;
                input.CurrentImageUrl = existing.ImageUrl;
                return View("ItemForm", new OwnerMenuItemFormViewModel
                {
                    Input = input,
                    Categories = await LoadCategoriesAsync(restaurant.Id),
                    Options = existing.Options.ToList(),
                    CurrentApprovalStatus = existing.ApprovalStatus
                });
            }

            TempData["Message"] = wasNotPending
                ? $"Đã cập nhật món \"{updateResult.Data!.Name}\". Món đã được chuyển về trạng thái Chờ Admin duyệt lại."
                : $"Đã cập nhật món \"{updateResult.Data!.Name}\".";
            return RedirectToAction(nameof(Menu));
        }

        // POST /Owner/AddMenuOption
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddMenuOption(int menuItemId, string name, decimal additionalPrice)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null) return RedirectToRegister();
            if (EnsureNotSuspended(restaurant) is { } blocked) return blocked;

            var item = await _context.MenuItems.AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == menuItemId && m.RestaurantId == restaurant.Id && !m.IsDeleted);
            if (item == null) return NotFound();

            var trimmed = name?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Length > 100)
            {
                TempData["Error"] = "Tên tùy chọn/topping không được để trống (tối đa 100 ký tự).";
                return RedirectToAction(nameof(EditItem), new { id = menuItemId });
            }
            if (additionalPrice < 0 || additionalPrice > 5000000)
            {
                TempData["Error"] = "Phụ thu tùy chọn phải từ 0 đến 5.000.000 đ.";
                return RedirectToAction(nameof(EditItem), new { id = menuItemId });
            }

            _context.MenuOptions.Add(new MenuOption
            {
                MenuItemId = menuItemId,
                Name = trimmed,
                AdditionalPrice = additionalPrice,
                IsAvailable = true
            });
            await _context.SaveChangesAsync();

            TempData["Message"] = $"Đã thêm tùy chọn \"{trimmed}\" (+{additionalPrice:N0} đ).";
            return RedirectToAction(nameof(EditItem), new { id = menuItemId });
        }

        // POST /Owner/ToggleMenuOption
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleMenuOption(int id, int menuItemId)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null) return RedirectToRegister();
            if (EnsureNotSuspended(restaurant) is { } blocked) return blocked;

            var opt = await _context.MenuOptions
                .Include(o => o.MenuItem)
                .FirstOrDefaultAsync(o => o.Id == id && o.MenuItemId == menuItemId && o.MenuItem.RestaurantId == restaurant.Id);
            if (opt == null) return NotFound();

            opt.IsAvailable = !opt.IsAvailable;
            await _context.SaveChangesAsync();

            TempData["Message"] = opt.IsAvailable
                ? $"Tùy chọn \"{opt.Name}\" đã bật phục vụ."
                : $"Tùy chọn \"{opt.Name}\" đã tạm ẩn.";
            return RedirectToAction(nameof(EditItem), new { id = menuItemId });
        }

        // POST /Owner/DeleteMenuOption
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteMenuOption(int id, int menuItemId)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null) return RedirectToRegister();
            if (EnsureNotSuspended(restaurant) is { } blocked) return blocked;

            var opt = await _context.MenuOptions
                .Include(o => o.MenuItem)
                .FirstOrDefaultAsync(o => o.Id == id && o.MenuItemId == menuItemId && o.MenuItem.RestaurantId == restaurant.Id);
            if (opt == null) return NotFound();

            _context.MenuOptions.Remove(opt);
            await _context.SaveChangesAsync();

            TempData["Message"] = $"Đã xóa tùy chọn \"{opt.Name}\".";
            return RedirectToAction(nameof(EditItem), new { id = menuItemId });
        }

        // POST /Owner/ToggleItem/5 -> bật/tắt còn món / hết món
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleItem(int id, string? returnUrl)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }
            if (EnsureNotSuspended(restaurant) is { } blocked)
            {
                return blocked;
            }

            var item = await _context.MenuItems.FirstOrDefaultAsync(m => m.Id == id && m.RestaurantId == restaurant.Id);
            if (item == null)
            {
                return NotFound();
            }

            item.IsAvailable = !item.IsAvailable;
            await _context.SaveChangesAsync();
            TempData["Message"] = item.IsAvailable
                ? $"\"{item.Name}\" đã được bật lại: còn món."
                : $"\"{item.Name}\" đã chuyển sang hết món.";
            return RedirectBack(returnUrl, nameof(Menu));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteItem(int id)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }
            if (EnsureNotSuspended(restaurant) is { } blocked)
            {
                return blocked;
            }

            var item = await _context.MenuItems.FirstOrDefaultAsync(m => m.Id == id && m.RestaurantId == restaurant.Id);
            if (item == null)
            {
                return NotFound();
            }

            // OrderItem -> MenuItem là Restrict: món đã có trong đơn thì giữ lại để không mất lịch sử
            if (await _context.OrderItems.AnyAsync(oi => oi.MenuItemId == id))
            {
                if (item.IsAvailable)
                {
                    item.IsAvailable = false;
                    await _context.SaveChangesAsync();
                }
                TempData["Error"] = $"\"{item.Name}\" đã có trong đơn hàng nên không thể xóa. Món đã được chuyển sang \"Hết món\" để ẩn khỏi thực đơn.";
                return RedirectToAction(nameof(Menu));
            }

            var imageUrl = item.ImageUrl;
            _context.MenuItems.Remove(item);
            await _context.SaveChangesAsync();
            ImageUploadHelper.DeleteIfLocal(imageUrl, _env);

            TempData["Message"] = $"Đã xóa món \"{item.Name}\".";
            return RedirectToAction(nameof(Menu));
        }

        // ================== ĐƠN HÀNG ==================

        // GET /Owner/Orders?tab=new|processing
        [HttpGet]
        public async Task<IActionResult> Orders(string? tab)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }

            tab = tab == "processing" ? "processing" : "new";
            var baseQuery = _context.Orders.Where(o => o.RestaurantId == restaurant.Id);

            var query = OrderCardQuery(restaurant.Id);
            query = tab == "new"
                ? query.Where(o => o.Status == OrderStatus.Placed)
                : query.Where(o => o.Status == OrderStatus.Accepted || o.Status == OrderStatus.Preparing);

            return View(new OwnerOrderListViewModel
            {
                Tab = tab,
                NewCount = await baseQuery.CountAsync(o => o.Status == OrderStatus.Placed),
                ProcessingCount = await baseQuery.CountAsync(o => o.Status == OrderStatus.Accepted || o.Status == OrderStatus.Preparing),
                // Đơn cũ nhất lên đầu để xử lý trước
                Orders = await query.OrderBy(o => o.CreatedAt).ToListAsync()
            });
        }

        // GET /Owner/OrderDetails/5
        [HttpGet]
        public async Task<IActionResult> OrderDetails(int id)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }

            var order = await _context.Orders.AsNoTracking()
                .Include(o => o.Restaurant)
                .Include(o => o.Customer)
                .Include(o => o.OrderItems).ThenInclude(oi => oi.MenuItem)
                .Include(o => o.Driver).ThenInclude(d => d!.User)
                .AsSplitQuery()
                .FirstOrDefaultAsync(o => o.Id == id && o.RestaurantId == restaurant.Id);

            return order == null ? NotFound() : View(order);
        }

        // POST /Owner/Accept/5 : Placed -> Accepted
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Accept(int id, string? returnUrl)
        {
            var restaurant = await GetMyRestaurantAsync(tracking: false);
            if (restaurant == null)
            {
                return RedirectToRegister();
            }
            if (EnsureNotSuspended(restaurant) is { } blocked)
            {
                return blocked;
            }

            return await ChangeStatusAsync(id, new[] { OrderStatus.Placed }, OrderStatus.Accepted, returnUrl,
                "Đã nhận đơn {0}.", "Quán đã nhận đơn", "Quán {1} đã nhận đơn {0} của bạn.");
        }

        // POST /Owner/Prepare/5 : Accepted -> Preparing
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Prepare(int id, string? returnUrl)
        {
            var restaurant = await GetMyRestaurantAsync(tracking: false);
            if (restaurant == null)
            {
                return RedirectToRegister();
            }
            if (EnsureNotSuspended(restaurant) is { } blocked)
            {
                return blocked;
            }

            return await ChangeStatusAsync(id, new[] { OrderStatus.Accepted }, OrderStatus.Preparing, returnUrl,
                "Đơn {0} đang được chuẩn bị.", "Đơn hàng đang được chuẩn bị", "Quán {1} đang chuẩn bị đơn {0} của bạn.");
        }

        // POST /Owner/Reject/5 : Placed/Accepted -> Cancelled (từ chối)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Reject(int id, string? returnUrl) =>
            ChangeStatusAsync(id, new[] { OrderStatus.Placed, OrderStatus.Accepted }, OrderStatus.Cancelled, returnUrl,
                "Đã từ chối đơn {0}.", "Đơn hàng bị từ chối", "Rất tiếc, quán {1} đã từ chối đơn {0} của bạn.");

        private async Task<IActionResult> ChangeStatusAsync(int id, OrderStatus[] allowedFrom, OrderStatus to, string? returnUrl,
            string successFormat, string notifyTitle, string notifyFormat)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }

            var order = await _context.Orders.AsNoTracking()
                .Include(o => o.Customer)
                .Include(o => o.Driver)
                .FirstOrDefaultAsync(o => o.Id == id && o.RestaurantId == restaurant.Id);
            if (order == null)
            {
                return NotFound();
            }

            if (!allowedFrom.Contains(order.Status))
            {
                TempData["Error"] = $"Không thể cập nhật: đơn {order.OrderCode} đang ở trạng thái \"{order.Status.GetDisplayName()}\".";
                return RedirectBack(returnUrl, nameof(OrderDetails), new { id });
            }

            // Chặn quán nhận/chuẩn bị đơn thanh toán Online chưa thanh toán
            if (to != OrderStatus.Cancelled
                && order.PaymentMethod == PaymentMethod.OnlineSandbox
                && order.PaymentStatus != PaymentStatus.Paid)
            {
                TempData["Error"] = $"Đơn {order.OrderCode} thanh toán online chưa hoàn tất thanh toán nên quán chưa thể nhận hoặc chuẩn bị.";
                return RedirectBack(returnUrl, nameof(OrderDetails), new { id });
            }

            // UPDATE có điều kiện trạng thái: nếu khách vừa hủy cùng lúc thì không có dòng nào bị đổi
            int affected;
            if (to == OrderStatus.Cancelled)
            {
                affected = await _context.Orders
                    .Where(o => o.Id == id && o.RestaurantId == restaurant.Id && allowedFrom.Contains(o.Status))
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(o => o.Status, OrderStatus.Cancelled)
                        .SetProperty(o => o.PaymentStatus,
                            o => o.PaymentStatus == PaymentStatus.Paid ? PaymentStatus.Refunded : o.PaymentStatus)
                        .SetProperty(o => o.UpdatedAt, DateTime.UtcNow));
            }
            else
            {
                affected = await _context.Orders
                    .Where(o => o.Id == id && o.RestaurantId == restaurant.Id && allowedFrom.Contains(o.Status))
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(o => o.Status, to)
                        .SetProperty(o => o.UpdatedAt, DateTime.UtcNow));
            }

            if (affected == 0)
            {
                TempData["Error"] = $"Đơn {order.OrderCode} vừa thay đổi trạng thái (có thể khách đã hủy). Vui lòng kiểm tra lại.";
                return RedirectBack(returnUrl, nameof(OrderDetails), new { id });
            }

            var customerMessage = string.Format(notifyFormat, order.OrderCode, restaurant.Name);
            _context.Notifications.Add(new Notification
            {
                UserId = order.CustomerId,
                Title = notifyTitle,
                Message = customerMessage
            });
            if (to == OrderStatus.Cancelled && order.Driver != null)
            {
                _context.Notifications.Add(new Notification
                {
                    UserId = order.Driver.UserId,
                    Title = "Đơn hàng đã bị quán hủy",
                    Message = $"Quán {restaurant.Name} đã hủy đơn {order.OrderCode}. Bạn không cần đến lấy đơn này nữa."
                });
            }
            await _context.SaveChangesAsync();

            // Realtime SignalR + Email thông báo cho khách hàng
            await _hubContext.Clients.Group($"user-{order.CustomerId}")
                .SendAsync("NotificationReceived", new { title = notifyTitle, message = customerMessage });
            await _hubContext.Clients.Group($"order-{order.Id}")
                .SendAsync("OrderStatusChanged", new { orderId = order.Id, status = to.ToString(), statusLabel = to.GetDisplayName() });
            await _hubContext.Clients.Group($"user-{order.CustomerId}")
                .SendAsync("OrderStatusChanged", new { orderId = order.Id, status = to.ToString(), statusLabel = to.GetDisplayName() });

            if (to == OrderStatus.Cancelled && order.Driver != null)
            {
                await _hubContext.Clients.Group($"user-{order.Driver.UserId}")
                    .SendAsync("NotificationReceived", new
                    {
                        title = "Đơn hàng đã bị quán hủy",
                        message = $"Quán {restaurant.Name} đã hủy đơn {order.OrderCode}."
                    });
            }

            if (!string.IsNullOrWhiteSpace(order.Customer?.Email))
            {
                await _emailService.SendOrderStatusEmailAsync(
                    order.Customer.Email,
                    order.Customer.FullName ?? order.Customer.Email,
                    order.OrderCode,
                    restaurant.Name,
                    to,
                    order.TotalAmount,
                    customerMessage);
            }

            // Khi quán bắt đầu chuẩn bị và chưa có tài xế -> tự động điều phối tài xế gần nhất
            var dispatchedToDriver = false;
            if (to == OrderStatus.Preparing && order.DriverId == null)
            {
                var offered = await _dispatchService.OfferToNearestDriverAsync(order.Id);
                dispatchedToDriver = offered != null;
            }

            var message = string.Format(successFormat, order.OrderCode);
            if (dispatchedToDriver)
            {
                message += " Hệ thống đã tự động điều phối đến tài xế rảnh gần quán nhất.";
            }
            if (to == OrderStatus.Cancelled && order.Driver != null)
            {
                message += " Hệ thống đã thông báo hủy đơn đến tài xế đang nhận.";
            }
            if (to == OrderStatus.Cancelled && order.PaymentStatus == PaymentStatus.Paid)
            {
                message += " Khoản thanh toán online đã được đánh dấu hoàn tiền.";
            }
            TempData["Message"] = message;
            return RedirectBack(returnUrl, nameof(OrderDetails), new { id });
        }

        // GET /Owner/History?status=4&fromDate=2026-12-01&toDate=2026-12-11&keyword=abc&page=1
        [HttpGet]
        public async Task<IActionResult> History(OrderStatus? status, DateTime? fromDate, DateTime? toDate, string? keyword, int page = 1)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null)
            {
                return RedirectToRegister();
            }

            var query = _context.Orders.AsNoTracking()
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                .Where(o => o.RestaurantId == restaurant.Id);

            if (status.HasValue)
            {
                query = query.Where(o => o.Status == status.Value);
            }
            // Ngày người dùng chọn là giờ địa phương -> đổi sang UTC để so với CreatedAt
            if (fromDate.HasValue)
            {
                var fromUtc = DateTime.SpecifyKind(fromDate.Value.Date, DateTimeKind.Local).ToUniversalTime();
                query = query.Where(o => o.CreatedAt >= fromUtc);
            }
            if (toDate.HasValue)
            {
                var toUtc = DateTime.SpecifyKind(toDate.Value.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime();
                query = query.Where(o => o.CreatedAt < toUtc);
            }
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var kw = keyword.Trim();
                query = query.Where(o => o.OrderCode.Contains(kw) || o.Customer.FullName.Contains(kw) || o.DeliveryAddress.Contains(kw));
            }

            var totalCount = await query.CountAsync();
            var deliveredCount = await query.CountAsync(o => o.Status == OrderStatus.Delivered);
            var cancelledCount = await query.CountAsync(o => o.Status == OrderStatus.Cancelled);
            var totalRevenue = await query.Where(o => o.Status == OrderStatus.Delivered).SumAsync(o => (decimal?)o.SubTotal) ?? 0m;
            var totalPages = (int)Math.Ceiling(totalCount / (double)HistoryPageSize);
            page = Math.Clamp(page, 1, Math.Max(1, totalPages));

            return View(new OwnerHistoryViewModel
            {
                Status = status,
                FromDate = fromDate,
                ToDate = toDate,
                Keyword = keyword,
                TotalCount = totalCount,
                DeliveredCount = deliveredCount,
                CancelledCount = cancelledCount,
                TotalRevenue = totalRevenue,
                AverageOrderValue = deliveredCount > 0 ? Math.Round(totalRevenue / deliveredCount, 0) : 0m,
                Page = page,
                TotalPages = totalPages,
                Orders = await query
                    .OrderByDescending(o => o.CreatedAt)
                    .Skip((page - 1) * HistoryPageSize)
                    .Take(HistoryPageSize)
                    .ToListAsync()
            });
        }

        // ================== HELPERS ==================

        private IQueryable<Order> OrderCardQuery(int restaurantId) =>
            _context.Orders.AsNoTracking()
                .Include(o => o.Restaurant)
                .Include(o => o.Customer)
                .Include(o => o.OrderItems).ThenInclude(oi => oi.MenuItem)
                .AsSplitQuery()
                .Where(o => o.RestaurantId == restaurantId);

        private Task<List<Category>> LoadCategoriesAsync(int restaurantId, bool withItems = false)
        {
            IQueryable<Category> query = _context.Categories.AsNoTracking().Where(c => c.RestaurantId == restaurantId);
            if (withItems)
            {
                query = query.Include(c => c.MenuItems);
            }
            return query.OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).ToListAsync();
        }

        private async Task ValidateItemInputAsync(MenuItemInput input, int restaurantId)
        {
            if (input.CategoryId.HasValue &&
                !await _context.Categories.AnyAsync(c => c.Id == input.CategoryId.Value && c.RestaurantId == restaurantId))
            {
                ModelState.AddModelError("Input.CategoryId", "Danh mục không hợp lệ.");
            }
            if (input.ImageFile != null && ImageUploadHelper.Validate(input.ImageFile) is string imageError)
            {
                ModelState.AddModelError("Input.ImageFile", imageError);
            }
        }

        // Ưu tiên file tải lên > link ảnh mới > giữ ảnh cũ
        private async Task<string?> ResolveImageAsync(IFormFile? file, string? url, string? current, string folder)
        {
            if (file != null && file.Length > 0)
            {
                var saved = await ImageUploadHelper.SaveAsync(file, _env, folder);
                ImageUploadHelper.DeleteIfLocal(current, _env);
                return saved;
            }
            if (!string.IsNullOrWhiteSpace(url) && url.Trim() != current)
            {
                ImageUploadHelper.DeleteIfLocal(current, _env);
                return url.Trim();
            }
            return current;
        }

        private double ParseCoordinate(string? value, double limit, string key, string error)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return 0;
            }
            if (double.TryParse(value.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var result)
                && Math.Abs(result) <= limit)
            {
                return result;
            }
            if (ModelState.GetFieldValidationState(key) != Microsoft.AspNetCore.Mvc.ModelBinding.ModelValidationState.Invalid)
            {
                ModelState.AddModelError(key, error);
            }
            return 0;
        }

        private static bool IsExternalUrl(string? url) =>
            !string.IsNullOrEmpty(url) && (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

        private static (TimeOnly Open, TimeOnly Close) ParseOpeningHours(string? value)
        {
            var parts = (value ?? string.Empty).Split('-', StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && TimeOnly.TryParse(parts[0], out var open) && TimeOnly.TryParse(parts[1], out var close))
            {
                return (open, close);
            }
            return (new TimeOnly(8, 0), new TimeOnly(22, 0));
        }

        // GET /Owner/BulkCreateMenuItems
        [HttpGet]
        public async Task<IActionResult> BulkCreateMenuItems()
        {
            var restaurant = await GetMyRestaurantAsync(tracking: false);
            if (restaurant == null) return RedirectToRegister();

            ViewData["Categories"] = await _context.Categories
                .AsNoTracking()
                .Where(c => c.RestaurantId == restaurant.Id)
                .OrderBy(c => c.DisplayOrder)
                .ToListAsync();

            return View(new BulkMenuItemInput());
        }

        // POST /Owner/BulkCreateMenuItems
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkCreateMenuItems(BulkMenuItemInput input)
        {
            var restaurant = await GetMyRestaurantAsync(tracking: false);
            if (restaurant == null) return RedirectToRegister();
            if (EnsureNotSuspended(restaurant) is { } blocked) return blocked;

            var ownerId = _userManager.GetUserId(User)!;
            var validRows = input.Items
                .Where(r => !string.IsNullOrWhiteSpace(r.Name) && r.CategoryId.HasValue && r.Price.HasValue)
                .Select(r => new CreateMenuItemRequest(r.CategoryId!.Value, r.Name, r.Description, r.Price!.Value, null, r.IsAvailable))
                .ToList();

            var result = await _menuApprovalService.OwnerCreateMenuItemsAsync(restaurant.Id, ownerId, validRows);
            if (!result.Success)
            {
                ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Không thể thêm danh sách món.");
                ViewData["Categories"] = await _context.Categories
                    .AsNoTracking()
                    .Where(c => c.RestaurantId == restaurant.Id)
                    .OrderBy(c => c.DisplayOrder)
                    .ToListAsync();
                return View(input);
            }

            TempData["Message"] = $"Đã gửi {result.Data!.Count} món ăn mới chờ Admin phê duyệt.";
            return RedirectToAction(nameof(Menu));
        }

        // GET /Owner/Certification
        [HttpGet]
        public async Task<IActionResult> Certification()
        {
            var restaurant = await GetMyRestaurantAsync(tracking: false);
            if (restaurant == null) return RedirectToRegister();

            var latest = await _context.RestaurantCertifications
                .AsNoTracking()
                .Where(c => c.RestaurantId == restaurant.Id)
                .OrderByDescending(c => c.CreatedAt)
                .FirstOrDefaultAsync();

            ViewData["LatestCertification"] = latest;
            var model = latest == null
                ? new CertificationInput()
                : new CertificationInput
                {
                    BusinessLicenseNumber = latest.BusinessLicenseNumber,
                    FoodSafetyCertNumber = latest.FoodSafetyCertNumber,
                    IssuedDate = latest.IssuedDate,
                    ExpiryDate = latest.ExpiryDate,
                    CurrentDocumentUrl = latest.DocumentUrl
                };
            return View(model);
        }

        // POST /Owner/Certification
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Certification(CertificationInput input)
        {
            var restaurant = await GetMyRestaurantAsync(tracking: false);
            if (restaurant == null) return RedirectToRegister();
            if (EnsureNotSuspended(restaurant) is { } blocked) return blocked;

            if (!ModelState.IsValid)
            {
                ViewData["LatestCertification"] = await _context.RestaurantCertifications
                    .AsNoTracking()
                    .Where(c => c.RestaurantId == restaurant.Id)
                    .OrderByDescending(c => c.CreatedAt)
                    .FirstOrDefaultAsync();
                return View(input);
            }

            var ownerId = _userManager.GetUserId(User)!;
            var result = await _certificationService.OwnerSubmitOrUpdateAsync(
                restaurant.Id,
                ownerId,
                new SubmitCertificationRequest(
                    input.BusinessLicenseNumber,
                    input.FoodSafetyCertNumber,
                    input.IssuedDate,
                    input.ExpiryDate,
                    input.DocumentFile));

            if (!result.Success)
            {
                if (result.ErrorCode == Common.OperationErrorCode.Forbidden) return Forbid();
                ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Không thể gửi hồ sơ chứng nhận.");
                ViewData["LatestCertification"] = await _context.RestaurantCertifications
                    .AsNoTracking()
                    .Where(c => c.RestaurantId == restaurant.Id)
                    .OrderByDescending(c => c.CreatedAt)
                    .FirstOrDefaultAsync();
                return View(input);
            }

            TempData["Message"] = "Đã gửi hồ sơ chứng nhận kiểm định quán, đang chờ Admin xét duyệt.";
            return RedirectToAction(nameof(Certification));
        }

        // ================== KIỂM ĐỊNH & ĐỐI TÁC (GỘP QUÁN KIỂM ĐỊNH + QUY TRÌNH ĐỐI TÁC) ==================

        // GET /Owner/PartnerHub
        [HttpGet]
        public async Task<IActionResult> PartnerHub()
        {
            var restaurant = await GetMyRestaurantAsync(tracking: false);
            if (restaurant == null) return RedirectToRegister();

            var myCert = await _context.RestaurantCertifications.AsNoTracking()
                .Where(c => c.RestaurantId == restaurant.Id)
                .OrderByDescending(c => c.CreatedAt)
                .FirstOrDefaultAsync();

            var verifiedCerts = await _context.RestaurantCertifications.AsNoTracking()
                .Include(rc => rc.Restaurant)
                .Where(rc => rc.Status == VerificationStatus.Verified
                    && rc.Restaurant.Status == RestaurantStatus.Approved)
                .OrderByDescending(rc => rc.ReviewedAt ?? rc.CreatedAt)
                .ToListAsync();

            var vm = new OwnerPartnerHubViewModel
            {
                MyRestaurant = restaurant,
                MyCertification = myCert,
                MyCategoryCount = await _context.Categories.AsNoTracking().CountAsync(c => c.RestaurantId == restaurant.Id),
                MyMenuCount = await _context.MenuItems.AsNoTracking().CountAsync(m => m.RestaurantId == restaurant.Id && !m.IsDeleted),
                VerifiedRestaurants = verifiedCerts
            };

            return View(vm);
        }

        // ================== TRANG CHỦ (XEM GIAN HÀNG TRONG PANEL QUẢN LÝ) ==================

        // GET /Owner/Storefront
        [HttpGet]
        public async Task<IActionResult> Storefront(
            string? searchTerm,
            string? cuisineType,
            string? area,
            bool? isOpen,
            int page = 1)
        {
            var myRestaurant = await GetMyRestaurantAsync(tracking: false);
            if (myRestaurant == null) return RedirectToRegister();

            if (page < 1) page = 1;
            const int pageSize = 9;
            var trimmedSearch = searchTerm?.Trim();

            var approvedRestaurants = _context.Restaurants
                .AsNoTracking()
                .Where(r => r.Status == RestaurantStatus.Approved);

            var availableCuisines = await approvedRestaurants
                .Select(r => r.CuisineType)
                .Where(c => !string.IsNullOrEmpty(c))
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            var availableAreas = await approvedRestaurants
                .Select(r => r.Area)
                .Where(a => !string.IsNullOrEmpty(a))
                .Distinct()
                .OrderBy(a => a)
                .ToListAsync();

            var restaurantQuery = approvedRestaurants;
            if (!string.IsNullOrEmpty(trimmedSearch))
            {
                restaurantQuery = restaurantQuery.Where(r =>
                    r.Name.Contains(trimmedSearch) ||
                    r.MenuItems.Any(m => !m.IsDeleted && m.ApprovalStatus == FoodApprovalStatus.Approved && m.IsAvailable && m.Name.Contains(trimmedSearch)));
            }
            if (!string.IsNullOrEmpty(cuisineType))
            {
                restaurantQuery = restaurantQuery.Where(r => r.CuisineType == cuisineType);
            }
            if (!string.IsNullOrEmpty(area))
            {
                restaurantQuery = restaurantQuery.Where(r => r.Area == area);
            }
            if (isOpen.HasValue)
            {
                restaurantQuery = restaurantQuery.Where(r => r.IsOpen == isOpen.Value);
            }

            var totalCount = await restaurantQuery.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            if (totalPages > 0 && page > totalPages) page = totalPages;

            var restaurants = await restaurantQuery
                .OrderByDescending(r => r.AverageRating)
                .ThenBy(r => r.Name)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var menuItems = new List<MenuItem>();
            if (!string.IsNullOrEmpty(trimmedSearch))
            {
                var menuQuery = _context.MenuItems
                    .AsNoTracking()
                    .Include(m => m.Restaurant)
                    .Where(m => !m.IsDeleted &&
                                m.ApprovalStatus == FoodApprovalStatus.Approved &&
                                m.IsAvailable &&
                                m.Restaurant.Status == RestaurantStatus.Approved &&
                                m.Name.Contains(trimmedSearch));

                if (!string.IsNullOrEmpty(cuisineType))
                    menuQuery = menuQuery.Where(m => m.Restaurant.CuisineType == cuisineType);
                if (!string.IsNullOrEmpty(area))
                    menuQuery = menuQuery.Where(m => m.Restaurant.Area == area);
                if (isOpen.HasValue)
                    menuQuery = menuQuery.Where(m => m.Restaurant.IsOpen == isOpen.Value);

                menuItems = await menuQuery
                    .OrderByDescending(m => m.AverageRating)
                    .ThenBy(m => m.Name)
                    .Take(12)
                    .ToListAsync();
            }

            ViewData["MyRestaurant"] = myRestaurant;
            var vm = new HomeSearchViewModel
            {
                SearchTerm = trimmedSearch,
                CuisineType = cuisineType,
                Area = area,
                IsOpen = isOpen,
                Restaurants = restaurants,
                MenuItems = menuItems,
                AvailableCuisines = availableCuisines,
                AvailableAreas = availableAreas,
                Page = page,
                PageSize = pageSize,
                TotalPages = totalPages
            };

            return View(vm);
        }

        // ================== VOUCHER CỦA QUÁN ==================

        // GET /Owner/Vouchers
        [HttpGet]
        public async Task<IActionResult> Vouchers()
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null) return RedirectToRegister();

            var vouchers = await _context.Vouchers.AsNoTracking()
                .Where(v => v.RestaurantId == restaurant.Id)
                .OrderByDescending(v => v.IsActive)
                .ThenByDescending(v => v.EndDate)
                .ToListAsync();

            return View(new OwnerVouchersViewModel
            {
                Restaurant = restaurant,
                Vouchers = vouchers,
                Form = new VoucherFormInput
                {
                    StartDate = DateTime.Today,
                    EndDate = DateTime.Today.AddDays(30),
                    UsageLimit = 100,
                    MinOrderAmount = 50000m,
                    DiscountValue = 15000m
                }
            });
        }

        // POST /Owner/CreateVoucher
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateVoucher([Bind(Prefix = "Form")] VoucherFormInput input)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null) return RedirectToRegister();
            if (EnsureNotSuspended(restaurant) is { } blocked) return blocked;

            var code = (input.Code ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(code))
            {
                ModelState.AddModelError("Form.Code", "Vui lòng nhập mã giảm giá.");
            }
            if (input.EndDate < input.StartDate)
            {
                ModelState.AddModelError("Form.EndDate", "Ngày kết thúc phải sau hoặc bằng ngày bắt đầu.");
            }
            if (input.DiscountType == VoucherDiscountType.Percentage && (input.DiscountValue <= 0 || input.DiscountValue > 100))
            {
                ModelState.AddModelError("Form.DiscountValue", "Giảm theo phần trăm phải từ 1% đến 100%.");
            }
            if (await _context.Vouchers.AnyAsync(v => v.Code == code))
            {
                ModelState.AddModelError("Form.Code", $"Mã \"{code}\" đã tồn tại trong hệ thống.");
            }

            if (!ModelState.IsValid)
            {
                var vouchers = await _context.Vouchers.AsNoTracking()
                    .Where(v => v.RestaurantId == restaurant.Id)
                    .OrderByDescending(v => v.IsActive)
                    .ThenByDescending(v => v.EndDate)
                    .ToListAsync();
                return View("Vouchers", new OwnerVouchersViewModel
                {
                    Restaurant = restaurant,
                    Vouchers = vouchers,
                    Form = input
                });
            }

            _context.Vouchers.Add(new Voucher
            {
                Code = code,
                Description = input.Description?.Trim(),
                DiscountType = input.DiscountType,
                DiscountValue = input.DiscountValue,
                MaxDiscountAmount = input.DiscountType == VoucherDiscountType.Percentage ? input.MaxDiscountAmount : null,
                MinOrderAmount = input.MinOrderAmount,
                StartDate = DateTime.SpecifyKind(input.StartDate.Date, DateTimeKind.Local).ToUniversalTime(),
                EndDate = DateTime.SpecifyKind(input.EndDate.Date.AddDays(1).AddSeconds(-1), DateTimeKind.Local).ToUniversalTime(),
                UsageLimit = input.UsageLimit,
                UsedCount = 0,
                IsActive = input.IsActive,
                RestaurantId = restaurant.Id
            });
            await _context.SaveChangesAsync();

            TempData["Message"] = $"Đã tạo mã giảm giá \"{code}\" cho quán.";
            return RedirectToAction(nameof(Vouchers));
        }

        // POST /Owner/ToggleVoucher/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleVoucher(int id)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null) return RedirectToRegister();
            if (EnsureNotSuspended(restaurant) is { } blocked) return blocked;

            var voucher = await _context.Vouchers
                .FirstOrDefaultAsync(v => v.Id == id && v.RestaurantId == restaurant.Id);
            if (voucher == null) return NotFound();

            voucher.IsActive = !voucher.IsActive;
            await _context.SaveChangesAsync();

            TempData["Message"] = voucher.IsActive
                ? $"Đã kích hoạt mã \"{voucher.Code}\"."
                : $"Đã tạm dừng mã \"{voucher.Code}\".";
            return RedirectToAction(nameof(Vouchers));
        }

        // POST /Owner/DeleteVoucher/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteVoucher(int id)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null) return RedirectToRegister();
            if (EnsureNotSuspended(restaurant) is { } blocked) return blocked;

            var voucher = await _context.Vouchers
                .FirstOrDefaultAsync(v => v.Id == id && v.RestaurantId == restaurant.Id);
            if (voucher == null) return NotFound();

            if (voucher.UsedCount > 0 || await _context.Orders.AnyAsync(o => o.VoucherId == id))
            {
                voucher.IsActive = false;
                await _context.SaveChangesAsync();
                TempData["Error"] = $"Mã \"{voucher.Code}\" đã có đơn hàng sử dụng nên không thể xóa. Đã chuyển sang tạm dừng.";
                return RedirectToAction(nameof(Vouchers));
            }

            _context.Vouchers.Remove(voucher);
            await _context.SaveChangesAsync();

            TempData["Message"] = $"Đã xóa mã \"{voucher.Code}\".";
            return RedirectToAction(nameof(Vouchers));
        }

        // ================== XUẤT BÁO CÁO EXCEL / PDF ==================

        private async Task<List<Order>> QueryOrdersForExportAsync(int restaurantId, OrderStatus? status, DateTime? fromDate, DateTime? toDate, string? keyword)
        {
            var query = _context.Orders.AsNoTracking()
                .Include(o => o.Restaurant)
                .Include(o => o.Customer)
                .Include(o => o.Voucher)
                .Where(o => o.RestaurantId == restaurantId);

            if (status.HasValue)
                query = query.Where(o => o.Status == status.Value);
            if (fromDate.HasValue)
            {
                var fromUtc = DateTime.SpecifyKind(fromDate.Value.Date, DateTimeKind.Local).ToUniversalTime();
                query = query.Where(o => o.CreatedAt >= fromUtc);
            }
            if (toDate.HasValue)
            {
                var toUtc = DateTime.SpecifyKind(toDate.Value.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime();
                query = query.Where(o => o.CreatedAt < toUtc);
            }
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var kw = keyword.Trim();
                query = query.Where(o => o.OrderCode.Contains(kw) || o.Customer.FullName.Contains(kw) || o.DeliveryAddress.Contains(kw));
            }

            return await query.OrderByDescending(o => o.CreatedAt).ToListAsync();
        }

        // GET /Owner/ExportExcel
        [HttpGet]
        public async Task<IActionResult> ExportExcel(OrderStatus? status, DateTime? fromDate, DateTime? toDate, string? keyword)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null) return RedirectToRegister();

            var orders = await QueryOrdersForExportAsync(restaurant.Id, status, fromDate, toDate, keyword);
            var bytes = _reportExportService.BuildOrdersExcel($"Báo cáo doanh thu - {restaurant.Name}", orders, isOwnerView: true);
            var fileName = $"BaoCao_{restaurant.Id}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        // GET /Owner/ExportPdf
        [HttpGet]
        public async Task<IActionResult> ExportPdf(OrderStatus? status, DateTime? fromDate, DateTime? toDate, string? keyword)
        {
            var restaurant = await GetMyRestaurantAsync();
            if (restaurant == null) return RedirectToRegister();

            var orders = await QueryOrdersForExportAsync(restaurant.Id, status, fromDate, toDate, keyword);
            var subtitle = $"Nhà hàng: {restaurant.Name} • {restaurant.Address}";
            var bytes = _reportExportService.BuildOrdersPdf("BÁO CÁO DOANH THU & ĐƠN HÀNG", subtitle, orders, isOwnerView: true);
            var fileName = $"BaoCao_{restaurant.Id}_{DateTime.Now:yyyyMMdd_HHmm}.pdf";
            return File(bytes, "application/pdf", fileName);
        }
    }
}

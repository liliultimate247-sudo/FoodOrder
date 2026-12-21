using FoodOrder.Data;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Models.Inputs;
using FoodOrder.Models.ViewModels;
using FoodOrder.Repositories;
using FoodOrder.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IMenuItemApprovalService _menuApprovalService;
    private readonly IRestaurantCertificationService _certificationService;
    private readonly IRestaurantCertificationRepository _certificationRepo;
    private readonly IReportExportService _reportExportService;

    public AdminController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IMenuItemApprovalService menuApprovalService,
        IRestaurantCertificationService certificationService,
        IRestaurantCertificationRepository certificationRepo,
        IReportExportService reportExportService)
    {
        _context = context;
        _userManager = userManager;
        _menuApprovalService = menuApprovalService;
        _certificationService = certificationService;
        _certificationRepo = certificationRepo;
        _reportExportService = reportExportService;
    }

    // 0. Dashboard (Tổng quan hệ thống nâng cao)
    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var todayLocal = DateTime.Today;
        var todayStartUtc = DateTime.SpecifyKind(todayLocal, DateTimeKind.Local).ToUniversalTime();
        var monthStartUtc = DateTime.SpecifyKind(new DateTime(todayLocal.Year, todayLocal.Month, 1), DateTimeKind.Local).ToUniversalTime();
        var nowUtc = DateTime.UtcNow;

        var totalUsers = await _userManager.Users.CountAsync();
        var customers = await _userManager.GetUsersInRoleAsync("Customer");
        var owners = await _userManager.GetUsersInRoleAsync("RestaurantOwner");
        var drivers = await _userManager.GetUsersInRoleAsync("Driver");

        var onlineDrivers = await _context.DriverProfiles.CountAsync(d => d.IsApproved && d.IsAvailable && d.User.IsActive);
        var pendingDrivers = await _context.DriverProfiles.CountAsync(d => !d.IsApproved && d.User.IsActive);

        var totalRestaurants = await _context.Restaurants.CountAsync();
        var approvedRestaurants = await _context.Restaurants.CountAsync(r => r.Status == RestaurantStatus.Approved);
        var pendingRestaurants = await _context.Restaurants.CountAsync(r => r.Status == RestaurantStatus.PendingApproval);
        var suspendedRestaurants = await _context.Restaurants.CountAsync(r => r.Status == RestaurantStatus.Suspended);

        var verifiedCerts = await _context.RestaurantCertifications.CountAsync(c => c.Status == VerificationStatus.Verified);
        var pendingCerts = await _context.RestaurantCertifications.CountAsync(c => c.Status == VerificationStatus.Pending);

        var activeMenuQuery = _context.MenuItems.AsNoTracking().Where(m => !m.IsDeleted);
        var totalMenuItems = await activeMenuQuery.CountAsync();
        var approvedMenuItems = await activeMenuQuery.CountAsync(m => m.ApprovalStatus == FoodApprovalStatus.Approved);
        var pendingMenuItems = await activeMenuQuery.CountAsync(m => m.ApprovalStatus == FoodApprovalStatus.Pending);
        var rejectedMenuItems = await activeMenuQuery.CountAsync(m => m.ApprovalStatus == FoodApprovalStatus.Rejected);

        var activeVouchers = await _context.Vouchers.CountAsync(v =>
            v.IsActive && v.StartDate <= nowUtc && v.EndDate >= nowUtc && v.UsedCount < v.UsageLimit);

        var ordersQuery = _context.Orders.AsNoTracking();
        var totalOrders = await ordersQuery.CountAsync();
        var deliveredOrders = await ordersQuery.CountAsync(o => o.Status == OrderStatus.Delivered);
        var cancelledOrders = await ordersQuery.CountAsync(o => o.Status == OrderStatus.Cancelled);
        var activeOrders = totalOrders - deliveredOrders - cancelledOrders;

        var totalRevenue = await ordersQuery.Where(o => o.Status == OrderStatus.Delivered).SumAsync(o => (decimal?)o.TotalAmount) ?? 0m;
        var revenueThisMonth = await ordersQuery.Where(o => o.Status == OrderStatus.Delivered && o.CreatedAt >= monthStartUtc).SumAsync(o => (decimal?)o.TotalAmount) ?? 0m;
        var revenueToday = await ordersQuery.Where(o => o.Status == OrderStatus.Delivered && o.CreatedAt >= todayStartUtc).SumAsync(o => (decimal?)o.TotalAmount) ?? 0m;
        var totalDiscount = await ordersQuery.Where(o => o.Status == OrderStatus.Delivered).SumAsync(o => (decimal?)o.DiscountAmount) ?? 0m;

        // Thống kê 12 tháng gần nhất
        var twelveMonthsAgo = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-11);
        var monthlyRaw = await ordersQuery
            .Where(o => o.CreatedAt >= twelveMonthsAgo)
            .GroupBy(o => new { o.CreatedAt.Year, o.CreatedAt.Month })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                Count = g.Count(),
                Revenue = g.Where(x => x.Status == OrderStatus.Delivered).Sum(x => (decimal?)x.TotalAmount) ?? 0m
            })
            .ToListAsync();

        var labels = new List<string>(12);
        var counts = new List<int>(12);
        var revenues = new List<decimal>(12);
        for (int i = 0; i < 12; i++)
        {
            var m = twelveMonthsAgo.AddMonths(i);
            labels.Add($"T{m.Month}/{m.Year}");
            var found = monthlyRaw.FirstOrDefault(x => x.Year == m.Year && x.Month == m.Month);
            counts.Add(found?.Count ?? 0);
            revenues.Add(found?.Revenue ?? 0m);
        }

        // Phân bổ trạng thái đơn hàng
        var statusCountsRaw = await ordersQuery
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        var statusMeta = new (OrderStatus Status, string Color)[]
        {
            (OrderStatus.Placed, "#f59e0b"),
            (OrderStatus.Accepted, "#3b82f6"),
            (OrderStatus.Preparing, "#ea580c"),
            (OrderStatus.Delivering, "#8b5cf6"),
            (OrderStatus.Delivered, "#16a34a"),
            (OrderStatus.Cancelled, "#dc2626")
        };

        var statusBreakdown = statusMeta.Select(s => new AdminOrderStatusMetric
        {
            Status = s.Status,
            Label = s.Status.GetDisplayName(),
            Count = statusCountsRaw.FirstOrDefault(x => x.Status == s.Status)?.Count ?? 0,
            Color = s.Color
        }).ToList();

        // Top 5 nhà hàng doanh thu cao nhất
        var topRestaurants = await ordersQuery
            .Where(o => o.Status == OrderStatus.Delivered)
            .GroupBy(o => new
            {
                o.RestaurantId,
                o.Restaurant.Name,
                o.Restaurant.ImageUrl,
                o.Restaurant.Area,
                o.Restaurant.CuisineType,
                o.Restaurant.AverageRating
            })
            .Select(g => new AdminTopRestaurantMetric
            {
                RestaurantId = g.Key.RestaurantId,
                Name = g.Key.Name,
                ImageUrl = g.Key.ImageUrl,
                Area = g.Key.Area,
                CuisineType = g.Key.CuisineType,
                AverageRating = g.Key.AverageRating,
                DeliveredOrders = g.Count(),
                Revenue = g.Sum(x => x.TotalAmount)
            })
            .OrderByDescending(x => x.Revenue)
            .ThenByDescending(x => x.DeliveredOrders)
            .Take(5)
            .ToListAsync();

        var recentOrders = await _context.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Restaurant)
            .Include(o => o.Driver).ThenInclude(d => d!.User)
            .OrderByDescending(o => o.CreatedAt)
            .Take(10)
            .ToListAsync();

        var vm = new AdminDashboardViewModel
        {
            TotalRevenueAllTime = totalRevenue,
            RevenueThisMonth = revenueThisMonth,
            RevenueToday = revenueToday,
            AverageOrderValue = deliveredOrders > 0 ? Math.Round(totalRevenue / deliveredOrders, 0) : 0m,
            TotalVoucherDiscount = totalDiscount,
            TotalOrders = totalOrders,
            DeliveredOrders = deliveredOrders,
            ActiveOrders = activeOrders,
            CancelledOrders = cancelledOrders,
            CompletionRate = totalOrders > 0 ? Math.Round((double)deliveredOrders / totalOrders * 100.0, 1) : 0.0,
            TotalUsers = totalUsers,
            TotalCustomers = customers.Count,
            TotalOwners = owners.Count,
            TotalDrivers = drivers.Count,
            OnlineDrivers = onlineDrivers,
            PendingDrivers = pendingDrivers,
            TotalRestaurants = totalRestaurants,
            ApprovedRestaurants = approvedRestaurants,
            PendingRestaurants = pendingRestaurants,
            SuspendedRestaurants = suspendedRestaurants,
            VerifiedCertifications = verifiedCerts,
            PendingCertifications = pendingCerts,
            TotalMenuItems = totalMenuItems,
            ApprovedMenuItems = approvedMenuItems,
            PendingMenuItems = pendingMenuItems,
            RejectedMenuItems = rejectedMenuItems,
            ActiveVouchers = activeVouchers,
            MonthLabels = labels,
            MonthlyOrderCounts = counts,
            MonthlyRevenues = revenues,
            StatusBreakdown = statusBreakdown,
            TopRestaurants = topRestaurants,
            RecentOrders = recentOrders
        };

        return View(vm);
    }

    // 0b. Trang chủ gian hàng trong Kênh Quản Trị (giống Kênh Chủ Quán)
    // Dùng tham số district thay cho area để không bị trùng route key [Area("Admin")] của ASP.NET Core!
    [HttpGet]
    public async Task<IActionResult> Storefront(
        string? searchTerm,
        string? cuisineType,
        string? district,
        bool? isOpen,
        int page = 1)
    {
        if (page < 1) page = 1;
        const int pageSize = 9;
        var trimmedSearch = searchTerm?.Trim();
        var trimmedDistrict = district?.Trim();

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
            restaurantQuery = restaurantQuery.Where(r => r.CuisineType == cuisineType);
        if (!string.IsNullOrEmpty(trimmedDistrict))
            restaurantQuery = restaurantQuery.Where(r => r.Area == trimmedDistrict);
        if (isOpen.HasValue)
            restaurantQuery = restaurantQuery.Where(r => r.IsOpen == isOpen.Value);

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
            if (!string.IsNullOrEmpty(trimmedDistrict))
                menuQuery = menuQuery.Where(m => m.Restaurant.Area == trimmedDistrict);
            if (isOpen.HasValue)
                menuQuery = menuQuery.Where(m => m.Restaurant.IsOpen == isOpen.Value);

            menuItems = await menuQuery
                .OrderByDescending(m => m.AverageRating)
                .ThenBy(m => m.Name)
                .Take(12)
                .ToListAsync();
        }

        return View(new HomeSearchViewModel
        {
            SearchTerm = trimmedSearch,
            CuisineType = cuisineType,
            Area = trimmedDistrict,
            IsOpen = isOpen,
            Restaurants = restaurants,
            MenuItems = menuItems,
            AvailableCuisines = availableCuisines,
            AvailableAreas = availableAreas,
            Page = page,
            PageSize = pageSize,
            TotalPages = totalPages
        });
    }

    // 0c. Quản lý thực đơn trực quan (tối ưu truy vấn SQL projection + phân trang nhà hàng mượt mà)
    [HttpGet]
    public async Task<IActionResult> MenuManagement(
        string? search,
        int? restaurantId,
        FoodApprovalStatus? approvalStatus,
        RestaurantStatus? restaurantStatus,
        int page = 1)
    {
        if (page < 1) page = 1;
        const int pageSize = 6;
        var kw = search?.Trim();

        // 1. Dropdown nhà hàng siêu nhẹ (chỉ lấy 3 cột)
        var allRestaurants = await _context.Restaurants.AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new AdminRestaurantFilterOption
            {
                Id = r.Id,
                Name = r.Name,
                Area = r.Area
            })
            .ToListAsync();

        // 2. Đếm thống kê món trong 1 câu SQL duy nhất
        var statusStats = await _context.MenuItems.AsNoTracking()
            .Where(m => !m.IsDeleted)
            .GroupBy(m => m.ApprovalStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        var approvedDishes = statusStats.FirstOrDefault(x => x.Status == FoodApprovalStatus.Approved)?.Count ?? 0;
        var pendingDishes = statusStats.FirstOrDefault(x => x.Status == FoodApprovalStatus.Pending)?.Count ?? 0;
        var rejectedDishes = statusStats.FirstOrDefault(x => x.Status == FoodApprovalStatus.Rejected)?.Count ?? 0;
        var totalDishes = approvedDishes + pendingDishes + rejectedDishes;

        // 3. Lọc & phân trang nhà hàng ngay trong SQL
        var restQuery = _context.Restaurants.AsNoTracking().AsQueryable();

        if (restaurantId.HasValue)
            restQuery = restQuery.Where(r => r.Id == restaurantId.Value);
        if (restaurantStatus.HasValue)
            restQuery = restQuery.Where(r => r.Status == restaurantStatus.Value);
        if (approvalStatus.HasValue)
            restQuery = restQuery.Where(r => r.MenuItems.Any(m => !m.IsDeleted && m.ApprovalStatus == approvalStatus.Value));
        if (!string.IsNullOrEmpty(kw))
        {
            restQuery = restQuery.Where(r =>
                r.Name.Contains(kw) ||
                r.MenuItems.Any(m => !m.IsDeleted &&
                    (!approvalStatus.HasValue || m.ApprovalStatus == approvalStatus.Value) &&
                    (m.Name.Contains(kw) || m.Category.Name.Contains(kw))));
        }

        var totalMatched = await restQuery.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalMatched / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var pageRestaurants = await restQuery
            .OrderBy(r => r.Status)
            .ThenByDescending(r => r.MenuItems.Count(m => !m.IsDeleted))
            .ThenBy(r => r.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new
            {
                r.Id,
                r.Name,
                r.ImageUrl,
                r.CuisineType,
                r.Area,
                r.Status,
                TotalItems = r.MenuItems.Count(m => !m.IsDeleted),
                PendingCount = r.MenuItems.Count(m => !m.IsDeleted && m.ApprovalStatus == FoodApprovalStatus.Pending)
            })
            .ToListAsync();

        var pageRestIds = pageRestaurants.Select(r => r.Id).ToList();

        // 4. Chỉ tải các món thuộc đúng 6 nhà hàng của trang hiện tại (projection siêu gọn 6 cột)
        var dishQuery = _context.MenuItems.AsNoTracking()
            .Where(m => !m.IsDeleted && pageRestIds.Contains(m.RestaurantId));

        if (approvalStatus.HasValue)
            dishQuery = dishQuery.Where(m => m.ApprovalStatus == approvalStatus.Value);

        var loadedDishes = await dishQuery
            .Select(m => new
            {
                m.RestaurantId,
                CategoryName = m.Category.Name,
                Tile = new AdminMenuDishTileDto
                {
                    Id = m.Id,
                    Name = m.Name,
                    Price = m.Price,
                    ImageUrl = m.ImageUrl,
                    ApprovalStatus = m.ApprovalStatus,
                    IsAvailable = m.IsAvailable
                }
            })
            .ToListAsync();

        var dishesByRest = loadedDishes.GroupBy(x => x.RestaurantId).ToDictionary(g => g.Key, g => g.ToList());

        var groups = new List<AdminRestaurantMenuGroup>(pageRestaurants.Count);
        foreach (var r in pageRestaurants)
        {
            var rawItems = dishesByRest.TryGetValue(r.Id, out var list) ? list : new();
            var restMatchesKw = !string.IsNullOrEmpty(kw) && r.Name.Contains(kw, StringComparison.OrdinalIgnoreCase);

            var filtered = (!string.IsNullOrEmpty(kw) && !restMatchesKw)
                ? rawItems.Where(x =>
                    x.Tile.Name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    x.CategoryName.Contains(kw, StringComparison.OrdinalIgnoreCase))
                : rawItems;

            var orderedTiles = filtered
                .Select(x => x.Tile)
                .OrderBy(t => t.ApprovalStatus == FoodApprovalStatus.Pending ? 0 : t.ApprovalStatus == FoodApprovalStatus.Rejected ? 1 : 2)
                .ThenBy(t => t.Name)
                .ToList();

            groups.Add(new AdminRestaurantMenuGroup
            {
                RestaurantId = r.Id,
                RestaurantName = r.Name,
                ImageUrl = r.ImageUrl,
                CuisineType = r.CuisineType,
                Area = r.Area,
                Status = r.Status,
                Items = orderedTiles,
                TotalItemsInRestaurant = r.TotalItems,
                PendingCount = r.PendingCount
            });
        }

        return View(new AdminMenuManagementViewModel
        {
            Search = kw,
            RestaurantId = restaurantId,
            ApprovalStatus = approvalStatus,
            RestaurantStatus = restaurantStatus,
            Page = page,
            TotalPages = totalPages,
            TotalMatchedRestaurants = totalMatched,
            TotalRestaurants = allRestaurants.Count,
            TotalDishes = totalDishes,
            ApprovedDishes = approvedDishes,
            PendingDishes = pendingDishes,
            RejectedDishes = rejectedDishes,
            AllRestaurants = allRestaurants,
            Groups = groups
        });
    }

    // GET /Admin/Admin/MenuItemQuickInfo/5 -> JSON chi tiết món cho Modal Quản lý thực đơn
    [HttpGet]
    public async Task<IActionResult> MenuItemQuickInfo(int id)
    {
        var item = await _context.MenuItems.AsNoTracking()
            .Include(m => m.Restaurant)
            .Include(m => m.Category)
            .Include(m => m.Options)
            .FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted);

        if (item == null) return NotFound();

        return Json(new
        {
            id = item.Id,
            name = item.Name,
            price = item.Price,
            description = item.Description ?? "Chưa có mô tả chi tiết cho món ăn này.",
            imageUrl = string.IsNullOrEmpty(item.ImageUrl) ? "/images/sarab/menu/1.jpg" : item.ImageUrl,
            categoryName = item.Category?.Name ?? "Chưa phân loại",
            restaurantId = item.RestaurantId,
            restaurantName = item.Restaurant?.Name ?? "-",
            isAvailable = item.IsAvailable,
            approvalStatus = item.ApprovalStatus.ToString(),
            approvalLabel = item.ApprovalStatus.GetDisplayName(),
            rejectionReason = item.RejectionReason,
            averageRating = item.AverageRating,
            createdAt = item.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),
            options = item.Options.OrderBy(o => o.Id).Select(o => new
            {
                name = o.Name,
                additionalPrice = o.AdditionalPrice,
                isAvailable = o.IsAvailable
            }).ToList()
        });
    }

    // 1. Restaurant Management
    [HttpGet]
    public async Task<IActionResult> Restaurants(RestaurantStatus? status)
    {
        var query = _context.Restaurants
            .Include(r => r.Owner)
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(r => r.Status == status.Value);
        }

        var restaurants = await query
            .OrderBy(r => r.Status)
            .ThenByDescending(r => r.CreatedAt)
            .ToListAsync();

        ViewData["SelectedStatus"] = status;
        return View(restaurants);
    }

    [HttpGet]
    public async Task<IActionResult> RestaurantDetails(int id)
    {
        var restaurant = await _context.Restaurants
            .Include(r => r.Owner)
            .Include(r => r.Certifications)
            .Include(r => r.Categories)
            .Include(r => r.MenuItems)
                .ThenInclude(m => m.Category)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (restaurant == null)
        {
            return NotFound();
        }

        return View(restaurant);
    }

    // 1b. MenuItem CRUD for Restaurant
    [HttpGet]
    public async Task<IActionResult> CreateMenuItem(int restaurantId)
    {
        var restaurant = await _context.Restaurants
            .Include(r => r.Categories)
            .FirstOrDefaultAsync(r => r.Id == restaurantId);
        if (restaurant == null)
        {
            return NotFound();
        }

        ViewData["RestaurantName"] = restaurant.Name;
        ViewData["Categories"] = restaurant.Categories.OrderBy(c => c.DisplayOrder).ToList();
        return View("MenuItemForm", new MenuItem { RestaurantId = restaurantId, IsAvailable = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateMenuItem(MenuItem model)
    {
        var restaurant = await _context.Restaurants
            .Include(r => r.Categories)
            .FirstOrDefaultAsync(r => r.Id == model.RestaurantId);
        if (restaurant == null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(model.Name) || model.Price < 0)
        {
            ModelState.AddModelError(string.Empty, "Tên món không được trống và giá phải >= 0.");
        }

        if (!restaurant.Categories.Any(c => c.Id == model.CategoryId))
        {
            ModelState.AddModelError(nameof(model.CategoryId), "Danh mục không hợp lệ.");
        }

        if (!ModelState.IsValid)
        {
            ViewData["RestaurantName"] = restaurant.Name;
            ViewData["Categories"] = restaurant.Categories.OrderBy(c => c.DisplayOrder).ToList();
            return View("MenuItemForm", model);
        }

        var adminId = _userManager.GetUserId(User);
        var now = DateTime.UtcNow;
        var item = new MenuItem
        {
            RestaurantId = model.RestaurantId,
            CategoryId = model.CategoryId,
            Name = model.Name.Trim(),
            Description = model.Description?.Trim(),
            Price = model.Price,
            IsAvailable = model.IsAvailable,
            ApprovalStatus = FoodApprovalStatus.Approved,
            ApprovedBy = User.Identity?.Name ?? adminId,
            ApprovedAt = now,
            ReviewedByAdminId = adminId,
            ReviewedAt = now,
            CreatedAt = now
        };

        _context.MenuItems.Add(item);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã thêm món \"{item.Name}\".";
        return RedirectToAction(nameof(RestaurantDetails), new { id = model.RestaurantId });
    }

    [HttpGet]
    public async Task<IActionResult> EditMenuItem(int id)
    {
        var item = await _context.MenuItems
            .Include(m => m.Restaurant)
                .ThenInclude(r => r.Categories)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (item == null)
        {
            return NotFound();
        }

        ViewData["RestaurantName"] = item.Restaurant.Name;
        ViewData["Categories"] = item.Restaurant.Categories.OrderBy(c => c.DisplayOrder).ToList();
        return View("MenuItemForm", item);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditMenuItem(int id, MenuItem model)
    {
        var item = await _context.MenuItems
            .Include(m => m.Restaurant)
                .ThenInclude(r => r.Categories)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (item == null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(model.Name) || model.Price < 0)
        {
            ModelState.AddModelError(string.Empty, "Tên món không được trống và giá phải >= 0.");
        }

        if (!item.Restaurant.Categories.Any(c => c.Id == model.CategoryId))
        {
            ModelState.AddModelError(nameof(model.CategoryId), "Danh mục không hợp lệ.");
        }

        if (!ModelState.IsValid)
        {
            ViewData["RestaurantName"] = item.Restaurant.Name;
            ViewData["Categories"] = item.Restaurant.Categories.OrderBy(c => c.DisplayOrder).ToList();
            model.Id = id;
            model.RestaurantId = item.RestaurantId;
            return View("MenuItemForm", model);
        }

        item.CategoryId = model.CategoryId;
        item.Name = model.Name.Trim();
        item.Description = model.Description?.Trim();
        item.Price = model.Price;
        item.IsAvailable = model.IsAvailable;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã cập nhật món \"{item.Name}\".";
        return RedirectToAction(nameof(RestaurantDetails), new { id = item.RestaurantId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleMenuItemStatus(int id)
    {
        var item = await _context.MenuItems.FindAsync(id);
        if (item == null)
        {
            return NotFound();
        }

        item.IsAvailable = !item.IsAvailable;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = item.IsAvailable
            ? $"Đã mở bán lại món \"{item.Name}\"."
            : $"Đã ngừng bán món \"{item.Name}\".";
        return RedirectToAction(nameof(RestaurantDetails), new { id = item.RestaurantId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteMenuItem(int id)
    {
        var item = await _context.MenuItems.FindAsync(id);
        if (item == null)
        {
            return NotFound();
        }

        var restaurantId = item.RestaurantId;
        var hasOrders = await _context.OrderItems.AnyAsync(oi => oi.MenuItemId == id);
        if (hasOrders)
        {
            item.IsAvailable = false;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Món \"{item.Name}\" đã có trong đơn hàng nên được chuyển sang Ngừng bán để bảo toàn lịch sử.";
        }
        else
        {
            _context.MenuItems.Remove(item);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã xóa món \"{item.Name}\".";
        }

        return RedirectToAction(nameof(RestaurantDetails), new { id = restaurantId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveRestaurant(int id)
    {
        var restaurant = await _context.Restaurants.FindAsync(id);
        if (restaurant == null)
        {
            return NotFound();
        }

        restaurant.Status = RestaurantStatus.Approved;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã phê duyệt nhà hàng \"{restaurant.Name}\".";
        return RedirectToAction(nameof(Restaurants));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SuspendRestaurant(int id)
    {
        var restaurant = await _context.Restaurants.FindAsync(id);
        if (restaurant == null)
        {
            return NotFound();
        }

        restaurant.Status = RestaurantStatus.Suspended;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã tạm khóa nhà hàng \"{restaurant.Name}\".";
        return RedirectToAction(nameof(Restaurants));
    }

    // 2. User Management (Customers, Drivers, All Users)
    [HttpGet]
    public Task<IActionResult> Customers(string? search, bool? isActive) =>
        UsersByRoleAsync("Customer", "Quản lý khách hàng", search, isActive, null);

    [HttpGet]
    public Task<IActionResult> Drivers(string? search, bool? isActive, bool? isApproved) =>
        UsersByRoleAsync("Driver", "Quản lý tài xế", search, isActive, isApproved);

    private async Task<IActionResult> UsersByRoleAsync(string role, string title, string? search, bool? isActive, bool? isApproved)
    {
        var currentUserId = _userManager.GetUserId(User);
        var roleUsers = await _userManager.GetUsersInRoleAsync(role);
        IEnumerable<ApplicationUser> filtered = roleUsers;

        if (isActive.HasValue)
        {
            filtered = filtered.Where(u => u.IsActive == isActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(u =>
                u.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (u.Email != null && u.Email.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        var userList = filtered.OrderByDescending(u => u.CreatedAt).ToList();
        var userIds = userList.Select(u => u.Id).ToList();
        var driverProfiles = role == "Driver"
            ? await _context.DriverProfiles.AsNoTracking()
                .Where(d => userIds.Contains(d.UserId))
                .ToDictionaryAsync(d => d.UserId)
            : new Dictionary<string, DriverProfile>();

        if (role == "Driver" && isApproved.HasValue)
        {
            userList = userList.Where(u =>
            {
                var approved = driverProfiles.TryGetValue(u.Id, out var dp) && dp.IsApproved;
                return approved == isApproved.Value;
            }).ToList();
        }

        var result = new List<AdminUserViewModel>();
        foreach (var user in userList)
        {
            var roles = await _userManager.GetRolesAsync(user);
            var isDriver = roles.Contains("Driver");
            driverProfiles.TryGetValue(user.Id, out var dp);
            result.Add(new AdminUserViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber,
                AvatarUrl = user.AvatarUrl,
                Roles = string.Join(", ", roles),
                IsLockedOut = !user.IsActive,
                IsCurrentUser = string.Equals(user.Id, currentUserId, StringComparison.Ordinal),
                IsDriver = isDriver,
                HasDriverProfile = dp != null,
                IsDriverApproved = dp?.IsApproved == true,
                IsDriverAvailable = dp?.IsAvailable == true,
                DriverVehicleInfo = dp != null ? $"{dp.VehicleType} · {dp.LicensePlate}" : null
            });
        }

        ViewData["Title"] = title;
        ViewData["Search"] = search;
        ViewData["IsActiveFilter"] = isActive;
        ViewData["IsApprovedFilter"] = isApproved;
        ViewData["IsDriverList"] = role == "Driver";
        return View("Users", result);
    }

    [HttpGet]
    public async Task<IActionResult> Users(string? search)
    {
        var currentUserId = _userManager.GetUserId(User);
        var query = _userManager.Users.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u =>
                u.FullName.Contains(term) ||
                (u.Email != null && u.Email.Contains(term)));
        }

        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .ToListAsync();

        var userIds = users.Select(u => u.Id).ToList();
        var driverProfiles = await _context.DriverProfiles.AsNoTracking()
            .Where(d => userIds.Contains(d.UserId))
            .ToDictionaryAsync(d => d.UserId);

        var result = new List<AdminUserViewModel>(users.Count);
        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            var isDriver = roles.Contains("Driver");
            driverProfiles.TryGetValue(user.Id, out var dp);
            result.Add(new AdminUserViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber,
                AvatarUrl = user.AvatarUrl,
                Roles = string.Join(", ", roles),
                IsLockedOut = !user.IsActive,
                IsCurrentUser = string.Equals(user.Id, currentUserId, StringComparison.Ordinal),
                IsDriver = isDriver,
                HasDriverProfile = dp != null,
                IsDriverApproved = dp?.IsApproved == true,
                IsDriverAvailable = dp?.IsAvailable == true,
                DriverVehicleInfo = dp != null ? $"{dp.VehicleType} · {dp.LicensePlate}" : null
            });
        }

        ViewData["Search"] = search;
        return View(result);
    }

    [HttpGet]
    public async Task<IActionResult> UserDetails(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return NotFound();
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        var roles = await _userManager.GetRolesAsync(user);
        var isDriver = roles.Contains("Driver");
        var restaurants = await _context.Restaurants
            .Where(r => r.OwnerId == user.Id)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        DriverProfile? driverProfile = null;
        int deliveredCount = 0;
        double avgRating = 0;
        int reviewCount = 0;
        if (isDriver)
        {
            driverProfile = await _context.DriverProfiles
                .AsNoTracking()
                .FirstOrDefaultAsync(d => d.UserId == user.Id);
            if (driverProfile != null)
            {
                deliveredCount = await _context.Orders
                    .CountAsync(o => o.DriverId == driverProfile.Id && o.Status == OrderStatus.Delivered);
                var ratingStats = await _context.Reviews
                    .Where(r => r.DriverId == driverProfile.Id)
                    .GroupBy(r => r.DriverId)
                    .Select(g => new { Count = g.Count(), Avg = g.Average(r => (double)r.Rating) })
                    .FirstOrDefaultAsync();
                if (ratingStats != null)
                {
                    reviewCount = ratingStats.Count;
                    avgRating = Math.Round(ratingStats.Avg, 1);
                }
            }
        }

        var model = new AdminUserDetailsViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            Address = user.Address,
            AvatarUrl = user.AvatarUrl,
            CreatedAt = user.CreatedAt,
            Roles = string.Join(", ", roles),
            IsLockedOut = !user.IsActive,
            IsDriver = isDriver,
            DriverProfile = driverProfile,
            DriverDeliveredCount = deliveredCount,
            DriverAverageRating = avgRating,
            DriverReviewCount = reviewCount,
            Restaurants = restaurants
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveDriver(string id, string? returnUrl)
    {
        if (string.IsNullOrEmpty(id))
        {
            return NotFound();
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user == null || !await _userManager.IsInRoleAsync(user, "Driver"))
        {
            TempData["ErrorMessage"] = "Tài khoản không tồn tại hoặc không phải vai trò Tài xế.";
            return RedirectBack(returnUrl, nameof(Drivers));
        }

        var profile = await _context.DriverProfiles.FirstOrDefaultAsync(d => d.UserId == user.Id);
        if (profile == null)
        {
            TempData["ErrorMessage"] = $"Tài xế {user.FullName} chưa nộp hồ sơ phương tiện, chưa thể phê duyệt.";
            return RedirectBack(returnUrl, nameof(UserDetails), new { id });
        }

        profile.IsApproved = true;
        _context.Notifications.Add(new Notification
        {
            UserId = user.Id,
            Title = "Hồ sơ tài xế đã được phê duyệt",
            Message = "Chúc mừng! Hồ sơ tài xế của bạn đã được quản trị viên phê duyệt. Bạn đã có thể bật trực tuyến và nhận đơn giao hàng."
        });
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã phê duyệt tài xế \"{user.FullName}\" ({profile.LicensePlate}).";
        return RedirectBack(returnUrl, nameof(Drivers));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RevokeDriverApproval(string id, string? returnUrl)
    {
        if (string.IsNullOrEmpty(id))
        {
            return NotFound();
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        var profile = await _context.DriverProfiles.FirstOrDefaultAsync(d => d.UserId == user.Id);
        if (profile == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy hồ sơ tài xế.";
            return RedirectBack(returnUrl, nameof(Drivers));
        }

        profile.IsApproved = false;
        profile.IsAvailable = false;
        _context.Notifications.Add(new Notification
        {
            UserId = user.Id,
            Title = "Hồ sơ tài xế đã bị thu hồi phê duyệt",
            Message = "Quyền nhận đơn của bạn tạm thời bị thu hồi bởi quản trị viên. Vui lòng liên hệ bộ phận hỗ trợ."
        });
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã hủy duyệt tài xế \"{user.FullName}\".";
        return RedirectBack(returnUrl, nameof(Drivers));
    }

    private IActionResult RedirectBack(string? returnUrl, string fallbackAction, object? routeValues = null)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }
        return RedirectToAction(fallbackAction, routeValues);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUserLock(string id, string? returnUrl)
    {
        if (string.IsNullOrEmpty(id))
        {
            return NotFound();
        }

        var currentUserId = _userManager.GetUserId(User);
        if (string.Equals(id, currentUserId, StringComparison.Ordinal))
        {
            TempData["ErrorMessage"] = "Không thể tự khóa tài khoản của chính mình.";
            return RedirectBack(returnUrl, nameof(Users));
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        if (user.IsActive && await _userManager.IsInRoleAsync(user, "Admin"))
        {
            var admins = await _userManager.GetUsersInRoleAsync("Admin");
            var activeAdminCount = admins.Count(a => a.IsActive);
            if (activeAdminCount <= 1)
            {
                TempData["ErrorMessage"] = "Không thể khóa tài khoản Admin cuối cùng còn hoạt động.";
                return RedirectBack(returnUrl, nameof(Users));
            }
        }

        user.IsActive = !user.IsActive;
        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            TempData["ErrorMessage"] = "Không thể cập nhật trạng thái tài khoản.";
            return RedirectBack(returnUrl, nameof(Users));
        }

        await _userManager.UpdateSecurityStampAsync(user);

        TempData["SuccessMessage"] = user.IsActive
            ? $"Đã mở khóa tài khoản {user.Email}."
            : $"Đã khóa tài khoản {user.Email}.";

        return RedirectBack(returnUrl, nameof(Users));
    }

    // 3. Orders Management
    [HttpGet]
    public async Task<IActionResult> Orders(OrderStatus? status)
    {
        var query = _context.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Restaurant)
            .Include(o => o.Driver)
                .ThenInclude(d => d!.User)
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(o => o.Status == status.Value);
        }

        var orders = await query
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();

        ViewData["SelectedStatus"] = status;
        return View(orders);
    }

    [HttpGet]
    public async Task<IActionResult> OrderDetails(int id)
    {
        var order = await _context.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Restaurant)
            .Include(o => o.Driver)
                .ThenInclude(d => d!.User)
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.MenuItem)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null)
        {
            return NotFound();
        }

        return View(order);
    }

    // 4. Food Approval Management
    [HttpGet]
    public async Task<IActionResult> FoodApprovals(FoodApprovalStatus? status, string? search)
    {
        var query = _context.MenuItems
            .AsNoTracking()
            .Include(m => m.Restaurant)
            .Include(m => m.Category)
            .Where(m => !m.IsDeleted)
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(m => m.ApprovalStatus == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(m => m.Name.Contains(term) || m.Restaurant.Name.Contains(term));
        }

        var items = await query
            .OrderBy(m => m.ApprovalStatus)
            .ThenByDescending(m => m.CreatedAt)
            .ToListAsync();

        ViewData["SelectedStatus"] = status;
        ViewData["Search"] = search;
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> FoodApprovalDetails(int id)
    {
        var item = await _context.MenuItems
            .AsNoTracking()
            .Include(m => m.Restaurant)
                .ThenInclude(r => r.Owner)
            .Include(m => m.Category)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (item == null)
        {
            return NotFound();
        }

        return View(item);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveFood(int id)
    {
        var adminId = _userManager.GetUserId(User)!;
        var result = await _menuApprovalService.AdminApproveMenuItemAsync(id, adminId, User.Identity?.Name);
        var isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest" ||
                     Request.Headers.Accept.Any(a => a?.Contains("application/json") == true);

        if (!result.Success)
        {
            if (isAjax) return NotFound(new { success = false, message = result.ErrorMessage });
            return NotFound();
        }

        if (isAjax)
        {
            var pendingCount = await _context.MenuItems.CountAsync(m => !m.IsDeleted && m.ApprovalStatus == FoodApprovalStatus.Pending);
            return Json(new { success = true, message = "Đã phê duyệt món ăn.", status = "Approved", pendingCount });
        }

        TempData["SuccessMessage"] = "Đã phê duyệt món ăn.";
        return RedirectToAction(nameof(FoodApprovals));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectFood(int id, string? rejectionReason)
    {
        var adminId = _userManager.GetUserId(User)!;
        var result = await _menuApprovalService.AdminRejectMenuItemAsync(id, adminId, rejectionReason ?? string.Empty, User.Identity?.Name);
        var isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest" ||
                     Request.Headers.Accept.Any(a => a?.Contains("application/json") == true);

        if (!result.Success)
        {
            if (isAjax) return BadRequest(new { success = false, message = result.ErrorMessage });
            if (result.ErrorCode == Common.OperationErrorCode.NotFound) return NotFound();
            TempData["ErrorMessage"] = result.ErrorMessage;
            return RedirectToAction(nameof(FoodApprovalDetails), new { id });
        }

        if (isAjax)
        {
            var pendingCount = await _context.MenuItems.CountAsync(m => !m.IsDeleted && m.ApprovalStatus == FoodApprovalStatus.Pending);
            return Json(new { success = true, message = "Đã từ chối món ăn.", status = "Rejected", pendingCount });
        }

        TempData["SuccessMessage"] = "Đã từ chối món ăn.";
        return RedirectToAction(nameof(FoodApprovals));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkApproveFood(int[] ids)
    {
        if (ids == null || ids.Length == 0)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn ít nhất một món ăn để duyệt.";
            return RedirectToAction(nameof(FoodApprovals));
        }

        var adminId = _userManager.GetUserId(User)!;
        var approvedCount = 0;
        foreach (var id in ids.Distinct())
        {
            var res = await _menuApprovalService.AdminApproveMenuItemAsync(id, adminId, User.Identity?.Name);
            if (res.Success) approvedCount++;
        }

        TempData["SuccessMessage"] = $"Đã phê duyệt hàng loạt {approvedCount} món ăn.";
        return RedirectToAction(nameof(FoodApprovals));
    }

    // 5. Restaurant Certifications Management
    [HttpGet]
    public async Task<IActionResult> RestaurantVerifications(VerificationStatus? status)
    {
        var certs = await _certificationRepo.GetByStatusAsync(status);
        ViewData["SelectedStatus"] = status;
        return View(certs);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyRestaurant(int id, string? adminNote)
    {
        var adminId = _userManager.GetUserId(User)!;
        var result = await _certificationService.AdminApproveAsync(id, adminId, adminNote);
        if (!result.Success)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
            return RedirectToAction(nameof(RestaurantVerifications));
        }

        TempData["SuccessMessage"] = "Đã xác minh chứng nhận kiểm định của nhà hàng.";
        return RedirectToAction(nameof(RestaurantVerifications));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectRestaurantCertification(int id, string? adminNote)
    {
        var adminId = _userManager.GetUserId(User)!;
        var result = await _certificationService.AdminRejectAsync(id, adminId, adminNote ?? string.Empty);
        if (!result.Success)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
            return RedirectToAction(nameof(RestaurantVerifications));
        }

        TempData["SuccessMessage"] = "Đã từ chối chứng nhận kiểm định của nhà hàng.";
        return RedirectToAction(nameof(RestaurantVerifications));
    }

    // 6. Vouchers Management (Platform-wide & Restaurant-specific)
    [HttpGet]
    public async Task<IActionResult> Vouchers()
    {
        var vouchers = await _context.Vouchers.AsNoTracking()
            .Include(v => v.Restaurant)
            .OrderByDescending(v => v.IsActive)
            .ThenByDescending(v => v.EndDate)
            .ToListAsync();

        ViewData["Restaurants"] = await _context.Restaurants.AsNoTracking()
            .Where(r => r.Status == RestaurantStatus.Approved)
            .OrderBy(r => r.Name)
            .ToListAsync();
        ViewData["Form"] = new VoucherFormInput
        {
            StartDate = DateTime.Today,
            EndDate = DateTime.Today.AddDays(30),
            UsageLimit = 200,
            MinOrderAmount = 50000m,
            DiscountValue = 20000m
        };

        return View(vouchers);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateVoucher(VoucherFormInput form)
    {
        var code = (form.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || code.Length < 3)
        {
            TempData["ErrorMessage"] = "Mã giảm giá phải có ít nhất 3 ký tự.";
            return RedirectToAction(nameof(Vouchers));
        }
        if (form.EndDate < form.StartDate)
        {
            TempData["ErrorMessage"] = "Ngày kết thúc phải sau hoặc bằng ngày bắt đầu.";
            return RedirectToAction(nameof(Vouchers));
        }
        if (form.DiscountType == VoucherDiscountType.Percentage && (form.DiscountValue <= 0 || form.DiscountValue > 100))
        {
            TempData["ErrorMessage"] = "Giảm theo phần trăm phải từ 1% đến 100%.";
            return RedirectToAction(nameof(Vouchers));
        }
        if (await _context.Vouchers.AnyAsync(v => v.Code == code))
        {
            TempData["ErrorMessage"] = $"Mã \"{code}\" đã tồn tại trong hệ thống.";
            return RedirectToAction(nameof(Vouchers));
        }

        _context.Vouchers.Add(new Voucher
        {
            Code = code,
            Description = form.Description?.Trim(),
            DiscountType = form.DiscountType,
            DiscountValue = form.DiscountValue,
            MaxDiscountAmount = form.DiscountType == VoucherDiscountType.Percentage ? form.MaxDiscountAmount : null,
            MinOrderAmount = form.MinOrderAmount,
            StartDate = DateTime.SpecifyKind(form.StartDate.Date, DateTimeKind.Local).ToUniversalTime(),
            EndDate = DateTime.SpecifyKind(form.EndDate.Date.AddDays(1).AddSeconds(-1), DateTimeKind.Local).ToUniversalTime(),
            UsageLimit = Math.Max(1, form.UsageLimit),
            UsedCount = 0,
            IsActive = form.IsActive,
            RestaurantId = form.RestaurantId
        });
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã tạo mã giảm giá \"{code}\" thành công.";
        return RedirectToAction(nameof(Vouchers));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleVoucher(int id)
    {
        var voucher = await _context.Vouchers.FindAsync(id);
        if (voucher == null) return NotFound();

        voucher.IsActive = !voucher.IsActive;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = voucher.IsActive
            ? $"Đã kích hoạt mã \"{voucher.Code}\"."
            : $"Đã tạm dừng mã \"{voucher.Code}\".";
        return RedirectToAction(nameof(Vouchers));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteVoucher(int id)
    {
        var voucher = await _context.Vouchers.FindAsync(id);
        if (voucher == null) return NotFound();

        if (voucher.UsedCount > 0 || await _context.Orders.AnyAsync(o => o.VoucherId == id))
        {
            voucher.IsActive = false;
            await _context.SaveChangesAsync();
            TempData["ErrorMessage"] = $"Mã \"{voucher.Code}\" đã có đơn sử dụng nên không thể xóa, hệ thống đã tạm dừng mã này.";
            return RedirectToAction(nameof(Vouchers));
        }

        _context.Vouchers.Remove(voucher);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã xóa mã \"{voucher.Code}\".";
        return RedirectToAction(nameof(Vouchers));
    }

    // 7. Excel & PDF Reports Export
    [HttpGet]
    public async Task<IActionResult> ExportExcel(OrderStatus? status)
    {
        var query = _context.Orders.AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Restaurant)
            .Include(o => o.Voucher)
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(o => o.Status == status.Value);
        }

        var orders = await query.OrderByDescending(o => o.CreatedAt).ToListAsync();
        var title = status.HasValue
            ? $"Báo cáo đơn hàng toàn hệ thống ({status.Value.GetDisplayName()})"
            : "Báo cáo doanh thu & đơn hàng toàn hệ thống FoodOrder";
        var bytes = _reportExportService.BuildOrdersExcel(title, orders, isOwnerView: false);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"FoodOrder_Admin_Report_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
    }

    [HttpGet]
    public async Task<IActionResult> ExportPdf(OrderStatus? status)
    {
        var query = _context.Orders.AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Restaurant)
            .Include(o => o.Voucher)
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(o => o.Status == status.Value);
        }

        var orders = await query.OrderByDescending(o => o.CreatedAt).ToListAsync();
        var subtitle = status.HasValue
            ? $"Bộ lọc trạng thái: {status.Value.GetDisplayName()}"
            : "Báo cáo tổng hợp toàn bộ hệ thống FoodOrder";
        var bytes = _reportExportService.BuildOrdersPdf("BÁO CÁO QUẢN TRỊ DOANH THU & ĐƠN HÀNG", subtitle, orders, isOwnerView: false);
        return File(bytes, "application/pdf",
            $"FoodOrder_Admin_Report_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }
}

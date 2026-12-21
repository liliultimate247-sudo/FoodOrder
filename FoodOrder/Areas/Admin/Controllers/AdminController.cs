using FoodOrder.Data;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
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

    public AdminController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IMenuItemApprovalService menuApprovalService,
        IRestaurantCertificationService certificationService,
        IRestaurantCertificationRepository certificationRepo)
    {
        _context = context;
        _userManager = userManager;
        _menuApprovalService = menuApprovalService;
        _certificationService = certificationService;
        _certificationRepo = certificationRepo;
    }

    // 0. Dashboard
    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var totalUsers = await _userManager.Users.CountAsync();
        var customers = await _userManager.GetUsersInRoleAsync("Customer");
        var totalRestaurants = await _context.Restaurants.CountAsync();
        var pendingRestaurants = await _context.Restaurants.CountAsync(r => r.Status == RestaurantStatus.PendingApproval);
        var totalMenuItems = await _context.MenuItems.CountAsync();
        var totalOrders = await _context.Orders.CountAsync();

        var recentOrders = await _context.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Restaurant)
            .OrderByDescending(o => o.CreatedAt)
            .Take(8)
            .ToListAsync();

        ViewData["TotalUsers"] = totalUsers;
        ViewData["TotalCustomers"] = customers.Count;
        ViewData["TotalRestaurants"] = totalRestaurants;
        ViewData["PendingRestaurants"] = pendingRestaurants;
        ViewData["TotalMenuItems"] = totalMenuItems;
        ViewData["TotalOrders"] = totalOrders;

        // Thống kê 12 tháng gần nhất cho biểu đồ Dashboard (Doanh thu + Số lượng đơn hàng)
        var now = DateTime.UtcNow;
        var twelveMonthsAgo = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-11);
        var monthlyRaw = await _context.Orders
            .AsNoTracking()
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

        ViewData["MonthLabels"] = System.Text.Json.JsonSerializer.Serialize(labels);
        ViewData["MonthlyOrderCounts"] = System.Text.Json.JsonSerializer.Serialize(counts);
        ViewData["MonthlyRevenues"] = System.Text.Json.JsonSerializer.Serialize(revenues);

        return View(recentOrders);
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

        var item = new MenuItem
        {
            RestaurantId = model.RestaurantId,
            CategoryId = model.CategoryId,
            Name = model.Name.Trim(),
            Description = model.Description?.Trim(),
            Price = model.Price,
            IsAvailable = model.IsAvailable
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
}

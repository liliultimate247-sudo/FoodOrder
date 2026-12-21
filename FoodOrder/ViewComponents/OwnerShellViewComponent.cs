using System.Security.Claims;
using FoodOrder.Data;
using FoodOrder.Models.Enums;
using FoodOrder.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.ViewComponents;

public class OwnerShellViewComponent : ViewComponent
{
    private const string CacheKey = "__OwnerShellVm";
    private readonly ApplicationDbContext _context;

    public OwnerShellViewComponent(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IViewComponentResult> InvokeAsync(string part = "sidebar", string? activeTab = null, string? pageTitle = null, string? pageSubtitle = null, bool isOnboarding = false)
    {
        if (HttpContext.Items[CacheKey] is not OwnerShellViewModel vm)
        {
            vm = await LoadShellDataAsync();
            HttpContext.Items[CacheKey] = vm;
        }

        vm.ActiveTab = activeTab ?? ViewData["OwnerTab"] as string ?? "index";
        vm.PageTitle = pageTitle ?? ViewData["Title"] as string ?? "Kênh Chủ Quán";
        vm.PageSubtitle = pageSubtitle ?? ViewData["OwnerSubtitle"] as string;
        vm.IsOnboarding = isOnboarding;

        var viewName = part.Equals("topbar", StringComparison.OrdinalIgnoreCase) ? "Topbar" : "Default";
        return View(viewName, vm);
    }

    private async Task<OwnerShellViewModel> LoadShellDataAsync()
    {
        var userId = HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var vm = new OwnerShellViewModel();
        if (string.IsNullOrEmpty(userId))
        {
            return vm;
        }

        var user = await _context.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.FullName, u.Email })
            .FirstOrDefaultAsync();
        vm.OwnerDisplayName = !string.IsNullOrWhiteSpace(user?.FullName) ? user.FullName : (user?.Email ?? "Chủ quán");

        var restaurant = await _context.Restaurants.AsNoTracking()
            .Where(r => r.OwnerId == userId)
            .OrderBy(r => r.Id)
            .FirstOrDefaultAsync();

        vm.Restaurant = restaurant;
        if (restaurant == null)
        {
            return vm;
        }

        var rid = restaurant.Id;
        vm.NewOrderCount = await _context.Orders.AsNoTracking()
            .CountAsync(o => o.RestaurantId == rid && o.Status == OrderStatus.Placed);
        vm.ProcessingOrderCount = await _context.Orders.AsNoTracking()
            .CountAsync(o => o.RestaurantId == rid && (o.Status == OrderStatus.Accepted || o.Status == OrderStatus.Preparing));
        vm.SoldOutCount = await _context.MenuItems.AsNoTracking()
            .CountAsync(m => m.RestaurantId == rid && !m.IsDeleted && !m.IsAvailable);
        vm.PendingMenuCount = await _context.MenuItems.AsNoTracking()
            .CountAsync(m => m.RestaurantId == rid && !m.IsDeleted && m.ApprovalStatus == FoodApprovalStatus.Pending);
        vm.CategoryCount = await _context.Categories.AsNoTracking()
            .CountAsync(c => c.RestaurantId == rid);

        var latestCert = await _context.RestaurantCertifications.AsNoTracking()
            .Where(c => c.RestaurantId == rid)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => (VerificationStatus?)c.Status)
            .FirstOrDefaultAsync();
        vm.CertificationStatus = latestCert ?? VerificationStatus.Unverified;

        return vm;
    }
}

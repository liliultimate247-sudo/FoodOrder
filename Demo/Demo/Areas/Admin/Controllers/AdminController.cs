using Demo.Data;
using Demo.Models.Entities;
using Demo.Models.Enums;
using Demo.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Demo.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdminController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // 1. Restaurant Approval
    [HttpGet]
    public async Task<IActionResult> Restaurants(RestaurantApprovalStatus? status)
    {
        var query = _context.Restaurants
            .Include(r => r.Owner)
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(r => r.ApprovalStatus == status.Value);
        }

        var restaurants = await query
            .OrderBy(r => r.ApprovalStatus)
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
            .FirstOrDefaultAsync(r => r.Id == id);

        if (restaurant == null)
        {
            return NotFound();
        }

        return View(restaurant);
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

        restaurant.ApprovalStatus = RestaurantApprovalStatus.Approved;
        restaurant.ReviewedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã phê duyệt nhà hàng \"{restaurant.Name}\".";
        return RedirectToAction(nameof(Restaurants));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectRestaurant(int id)
    {
        var restaurant = await _context.Restaurants.FindAsync(id);
        if (restaurant == null)
        {
            return NotFound();
        }

        restaurant.ApprovalStatus = RestaurantApprovalStatus.Rejected;
        restaurant.ReviewedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã từ chối nhà hàng \"{restaurant.Name}\".";
        return RedirectToAction(nameof(Restaurants));
    }

    // 2. User Management
    [HttpGet]
    public async Task<IActionResult> Users()
    {
        var currentUserId = _userManager.GetUserId(User);
        var users = await _userManager.Users
            .OrderBy(u => u.Email)
            .ToListAsync();

        var model = new List<AdminUserViewModel>();
        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            var isLockedOut = await _userManager.IsLockedOutAsync(user);

            model.Add(new AdminUserViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber,
                Roles = string.Join(", ", roles),
                IsLockedOut = isLockedOut,
                IsCurrentUser = string.Equals(user.Id, currentUserId, StringComparison.Ordinal)
            });
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> UserDetails(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return NotFound();
        }

        var user = await _userManager.Users
            .Include(u => u.Restaurants)
            .FirstOrDefaultAsync(u => u.Id == id);

        if (user == null)
        {
            return NotFound();
        }

        var roles = await _userManager.GetRolesAsync(user);
        var isLockedOut = await _userManager.IsLockedOutAsync(user);

        var model = new AdminUserDetailsViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            Address = user.Address,
            CreatedAt = user.CreatedAt,
            Roles = string.Join(", ", roles),
            IsLockedOut = isLockedOut,
            Restaurants = user.Restaurants
                .OrderByDescending(r => r.CreatedAt)
                .ToList()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LockUser(string id)
    {
        var currentUserId = _userManager.GetUserId(User);
        if (string.Equals(id, currentUserId, StringComparison.Ordinal))
        {
            TempData["ErrorMessage"] = "Bạn không thể tự khóa tài khoản của chính mình.";
            return RedirectToAction(nameof(Users));
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        if (await _userManager.IsInRoleAsync(user, "Admin"))
        {
            var admins = await _userManager.GetUsersInRoleAsync("Admin");
            var activeAdminCount = 0;
            foreach (var admin in admins)
            {
                if (!await _userManager.IsLockedOutAsync(admin))
                {
                    activeAdminCount++;
                }
            }

            if (activeAdminCount <= 1 && !await _userManager.IsLockedOutAsync(user))
            {
                TempData["ErrorMessage"] = "Không thể khóa tài khoản Admin cuối cùng đang hoạt động.";
                return RedirectToAction(nameof(Users));
            }
        }

        await _userManager.SetLockoutEnabledAsync(user, true);
        var result = await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = $"Đã khóa tài khoản {user.Email}.";
        }
        else
        {
            TempData["ErrorMessage"] = "Không thể khóa tài khoản.";
        }

        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UnlockUser(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        var result = await _userManager.SetLockoutEndDateAsync(user, null);
        if (result.Succeeded)
        {
            await _userManager.ResetAccessFailedCountAsync(user);
            TempData["SuccessMessage"] = $"Đã mở khóa tài khoản {user.Email}.";
        }
        else
        {
            TempData["ErrorMessage"] = "Không thể mở khóa tài khoản.";
        }

        return RedirectToAction(nameof(Users));
    }
}

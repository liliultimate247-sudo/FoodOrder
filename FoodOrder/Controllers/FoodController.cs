using FoodOrder.Data;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Controllers;

public class FoodController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public FoodController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // GET /Food/Details/5
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        if (id <= 0)
        {
            return NotFound();
        }

        var menuItem = await _context.MenuItems
            .AsNoTracking()
            .Include(m => m.Restaurant)
            .Include(m => m.Category)
            .Include(m => m.Options)
            .Include(m => m.Reviews)
                .ThenInclude(r => r.Customer)
            .FirstOrDefaultAsync(m => m.Id == id
                && !m.IsDeleted
                && m.ApprovalStatus == FoodApprovalStatus.Approved
                && m.Restaurant.Status == RestaurantStatus.Approved);

        if (menuItem == null)
        {
            return NotFound();
        }

        var reviews = menuItem.Reviews
            .OrderByDescending(r => r.CreatedAt)
            .ToList();

        var canReview = false;
        var hasReviewed = false;
        if (User.Identity?.IsAuthenticated == true && User.IsInRole("Customer"))
        {
            var customerId = _userManager.GetUserId(User);
            if (!string.IsNullOrEmpty(customerId))
            {
                hasReviewed = await _context.Reviews.AsNoTracking()
                    .AnyAsync(r => r.CustomerId == customerId && r.MenuItemId == id);
                if (!hasReviewed)
                {
                    canReview = await _context.OrderItems.AsNoTracking()
                        .AnyAsync(oi => oi.MenuItemId == id
                            && oi.Order.CustomerId == customerId
                            && oi.Order.Status == OrderStatus.Delivered);
                }
            }
        }

        var viewModel = new FoodDetailViewModel
        {
            MenuItem = menuItem,
            Restaurant = menuItem.Restaurant,
            Category = menuItem.Category,
            AvailableOptions = menuItem.Options
                .Where(o => o.IsAvailable)
                .OrderBy(o => o.AdditionalPrice)
                .ThenBy(o => o.Name)
                .ToList(),
            Reviews = reviews,
            TotalReviews = reviews.Count,
            AverageRating = reviews.Count > 0 ? Math.Round(reviews.Average(r => r.Rating), 1) : 0,
            CanReview = canReview,
            HasReviewed = hasReviewed
        };

        return View(viewModel);
    }

    // POST /Food/Review/5 -> Khách đã mua & nhận món thành công gửi đánh giá từng món
    [HttpPost]
    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(int id, int rating, string? comment)
    {
        var customerId = _userManager.GetUserId(User)!;
        var menuItem = await _context.MenuItems
            .FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted && m.ApprovalStatus == FoodApprovalStatus.Approved);
        if (menuItem == null)
        {
            return NotFound();
        }

        if (rating < 1 || rating > 5)
        {
            TempData["Error"] = "Số sao đánh giá phải từ 1 đến 5.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var alreadyReviewed = await _context.Reviews
            .AnyAsync(r => r.CustomerId == customerId && r.MenuItemId == id);
        if (alreadyReviewed)
        {
            TempData["Error"] = "Bạn đã đánh giá món ăn này rồi.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var deliveredOrderId = await _context.OrderItems.AsNoTracking()
            .Where(oi => oi.MenuItemId == id
                && oi.Order.CustomerId == customerId
                && oi.Order.Status == OrderStatus.Delivered)
            .OrderByDescending(oi => oi.Order.DeliveredAt ?? oi.Order.CreatedAt)
            .Select(oi => (int?)oi.OrderId)
            .FirstOrDefaultAsync();

        if (!deliveredOrderId.HasValue)
        {
            TempData["Error"] = "Chỉ khách hàng đã đặt và nhận thành công món này mới có thể đánh giá.";
            return RedirectToAction(nameof(Details), new { id });
        }

        _context.Reviews.Add(new Review
        {
            OrderId = deliveredOrderId.Value,
            CustomerId = customerId,
            MenuItemId = id,
            Rating = rating,
            Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
            CreatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        var avg = await _context.Reviews
            .Where(r => r.MenuItemId == id)
            .AverageAsync(r => (double)r.Rating);
        menuItem.AverageRating = Math.Round(avg, 1);
        await _context.SaveChangesAsync();

        TempData["Message"] = $"Cảm ơn bạn đã đánh giá {rating}★ cho món \"{menuItem.Name}\"!";
        return RedirectToAction(nameof(Details), new { id });
    }

    // GET /Food/QuickViewData/5 -> JSON dữ liệu chi tiết món cho cửa sổ Xem nhanh (Quick View)
    [HttpGet]
    public async Task<IActionResult> QuickViewData(int id)
    {
        if (id <= 0) return NotFound();

        var menuItem = await _context.MenuItems
            .AsNoTracking()
            .Include(m => m.Restaurant)
            .Include(m => m.Category)
            .Include(m => m.Options)
            .FirstOrDefaultAsync(m => m.Id == id
                && !m.IsDeleted
                && m.ApprovalStatus == FoodApprovalStatus.Approved
                && m.Restaurant.Status == RestaurantStatus.Approved);

        if (menuItem == null) return NotFound();

        return Json(new
        {
            id = menuItem.Id,
            name = menuItem.Name,
            description = string.IsNullOrWhiteSpace(menuItem.Description)
                ? $"Món ngon được chế biến tươi nóng mỗi ngày tại {menuItem.Restaurant.Name}."
                : menuItem.Description,
            price = menuItem.Price,
            imageUrl = string.IsNullOrEmpty(menuItem.ImageUrl) ? "/images/sarab/menu/1.jpg" : menuItem.ImageUrl,
            categoryName = menuItem.Category.Name,
            restaurantId = menuItem.RestaurantId,
            restaurantName = menuItem.Restaurant.Name,
            restaurantIsOpen = menuItem.Restaurant.IsOpen,
            isAvailable = menuItem.IsAvailable,
            canOrder = menuItem.IsAvailable && menuItem.Restaurant.IsOpen,
            rating = menuItem.AverageRating > 0 ? menuItem.AverageRating : menuItem.Restaurant.AverageRating,
            detailsUrl = Url.Action(nameof(Details), new { id = menuItem.Id }),
            options = menuItem.Options
                .Where(o => o.IsAvailable)
                .OrderBy(o => o.AdditionalPrice)
                .ThenBy(o => o.Name)
                .Select(o => new
                {
                    id = o.Id,
                    name = o.Name,
                    additionalPrice = o.AdditionalPrice
                })
                .ToList()
        });
    }
}

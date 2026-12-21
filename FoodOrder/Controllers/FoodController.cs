using FoodOrder.Data;
using FoodOrder.Models.Enums;
using FoodOrder.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Controllers;

public class FoodController : Controller
{
    private readonly ApplicationDbContext _context;

    public FoodController(ApplicationDbContext context)
    {
        _context = context;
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
            AverageRating = reviews.Count > 0 ? Math.Round(reviews.Average(r => r.Rating), 1) : 0
        };

        return View(viewModel);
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

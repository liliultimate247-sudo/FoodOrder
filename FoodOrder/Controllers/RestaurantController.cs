using FoodOrder.Data;
using FoodOrder.Models.Enums;
using FoodOrder.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Controllers
{
    public class RestaurantController : Controller
    {
        private readonly ApplicationDbContext _context;

        public RestaurantController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var restaurant = await _context.Restaurants
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == id && r.Status == RestaurantStatus.Approved);

            if (restaurant == null)
            {
                return NotFound();
            }

            var categories = await _context.Categories
                .AsNoTracking()
                .Where(c => c.RestaurantId == id)
                .OrderBy(c => c.DisplayOrder)
                .ThenBy(c => c.Name)
                .ToListAsync();

            var menuItems = await _context.MenuItems
                .AsNoTracking()
                .Include(m => m.Options)
                .Where(m => m.RestaurantId == id && !m.IsDeleted && m.ApprovalStatus == FoodApprovalStatus.Approved)
                .OrderBy(m => m.Name)
                .ToListAsync();

            var viewModel = new RestaurantDetailViewModel
            {
                Restaurant = restaurant,
                Categories = categories,
                MenuItems = menuItems
            };

            return View(viewModel);
        }

        // GET /Restaurant/Verified -> Danh sách công khai các quán đã qua kiểm định
        [HttpGet]
        public async Task<IActionResult> Verified()
        {
            var verifiedCerts = await _context.RestaurantCertifications
                .AsNoTracking()
                .Include(rc => rc.Restaurant)
                .Where(rc => rc.Status == VerificationStatus.Verified
                    && rc.Restaurant.Status == RestaurantStatus.Approved)
                .OrderByDescending(rc => rc.ReviewedAt ?? rc.CreatedAt)
                .ToListAsync();

            return View(verifiedCerts);
        }
    }
}

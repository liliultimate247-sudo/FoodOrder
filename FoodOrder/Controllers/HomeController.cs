using FoodOrder.Data;
using FoodOrder.Models;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace FoodOrder.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HomeController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? searchTerm,
            string? cuisineType,
            string? area,
            bool? isOpen,
            int page = 1)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                if (User.IsInRole("Admin"))
                {
                    return RedirectToAction("Dashboard", "Admin", new { area = "Admin" });
                }
                if (User.IsInRole("RestaurantOwner"))
                {
                    return RedirectToAction("Index", "Owner");
                }
            }

            if (page < 1)
            {
                page = 1;
            }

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

            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }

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
                {
                    menuQuery = menuQuery.Where(m => m.Restaurant.CuisineType == cuisineType);
                }

                if (!string.IsNullOrEmpty(area))
                {
                    menuQuery = menuQuery.Where(m => m.Restaurant.Area == area);
                }

                if (isOpen.HasValue)
                {
                    menuQuery = menuQuery.Where(m => m.Restaurant.IsOpen == isOpen.Value);
                }

                menuItems = await menuQuery
                    .OrderByDescending(m => m.AverageRating)
                    .ThenBy(m => m.Name)
                    .Take(12)
                    .ToListAsync();
            }

            var nowUtc = DateTime.UtcNow;
            var activeVouchers = await _context.Vouchers
                .AsNoTracking()
                .Include(v => v.Restaurant)
                .Where(v => v.IsActive
                    && v.StartDate <= nowUtc
                    && v.EndDate >= nowUtc
                    && v.UsedCount < v.UsageLimit)
                .OrderBy(v => v.RestaurantId.HasValue ? 1 : 0)
                .ThenByDescending(v => v.DiscountValue)
                .Take(6)
                .ToListAsync();

            var approvedDishesBase = _context.MenuItems
                .AsNoTracking()
                .Include(m => m.Restaurant)
                .Include(m => m.Category)
                .Where(m => !m.IsDeleted
                    && m.ApprovalStatus == FoodApprovalStatus.Approved
                    && m.IsAvailable
                    && m.Restaurant.Status == RestaurantStatus.Approved);

            var newDishes = await approvedDishesBase
                .OrderByDescending(m => m.CreatedAt)
                .ThenByDescending(m => m.AverageRating)
                .Take(8)
                .ToListAsync();

            var budgetDeals = await approvedDishesBase
                .Where(m => m.Price <= 45000m)
                .OrderByDescending(m => m.AverageRating)
                .ThenBy(m => m.Price)
                .Take(4)
                .ToListAsync();

            var totalApprovedRestaurants = await approvedRestaurants.CountAsync();
            var totalApprovedDishes = await _context.MenuItems.AsNoTracking()
                .CountAsync(m => !m.IsDeleted
                    && m.ApprovalStatus == FoodApprovalStatus.Approved
                    && m.Restaurant.Status == RestaurantStatus.Approved);

            var viewModel = new HomeSearchViewModel
            {
                SearchTerm = trimmedSearch,
                CuisineType = cuisineType,
                Area = area,
                IsOpen = isOpen,
                Restaurants = restaurants,
                MenuItems = menuItems,
                ActiveVouchers = activeVouchers,
                NewDishes = newDishes,
                BudgetDeals = budgetDeals,
                TotalApprovedRestaurants = totalApprovedRestaurants,
                TotalApprovedDishes = totalApprovedDishes,
                AvailableCuisines = availableCuisines,
                AvailableAreas = availableAreas,
                Page = page,
                PageSize = pageSize,
                TotalPages = totalPages
            };

            return View(viewModel);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [HttpGet]
        public IActionResult PartnerProcess()
        {
            if (User.Identity?.IsAuthenticated == true && User.IsInRole("RestaurantOwner"))
            {
                return RedirectToAction("PartnerHub", "Owner");
            }
            return RedirectToAction(nameof(Index));
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}

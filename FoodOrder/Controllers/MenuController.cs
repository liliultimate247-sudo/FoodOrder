using FoodOrder.Data;
using FoodOrder.Models.Enums;
using FoodOrder.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Controllers
{
    [AllowAnonymous]
    public class MenuController : Controller
    {
        private readonly ApplicationDbContext _context;

        public MenuController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET /Menu?q=Cơm&cuisine=...&area=...&maxPrice=50000&isOpen=true&verifiedOnly=true&sort=rating&page=1
        [HttpGet]
        public async Task<IActionResult> Index(
            string? q,
            string? cuisine,
            string? area,
            decimal? maxPrice,
            bool? isOpen,
            bool? verifiedOnly,
            string? sort = "relevant",
            int page = 1)
        {
            if (page < 1) page = 1;
            const int pageSize = 12;
            var keyword = q?.Trim();
            var normalizedSort = (sort ?? "relevant").ToLowerInvariant();
            var nowUtc = DateTime.UtcNow;

            var approvedBase = _context.Restaurants
                .AsNoTracking()
                .Where(r => r.Status == RestaurantStatus.Approved);

            var availableCuisines = await approvedBase
                .Select(r => r.CuisineType)
                .Where(c => !string.IsNullOrEmpty(c))
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            var availableAreas = await approvedBase
                .Select(r => r.Area)
                .Where(a => !string.IsNullOrEmpty(a))
                .Distinct()
                .OrderBy(a => a)
                .ToListAsync();

            var verifiedIds = await _context.RestaurantCertifications
                .AsNoTracking()
                .Where(c => c.Status == VerificationStatus.Verified)
                .Select(c => c.RestaurantId)
                .Distinct()
                .ToListAsync();
            var verifiedSet = verifiedIds.ToHashSet();

            var activeVouchers = await _context.Vouchers
                .AsNoTracking()
                .Where(v => v.IsActive && v.StartDate <= nowUtc && v.EndDate >= nowUtc && v.UsedCount < v.UsageLimit)
                .ToListAsync();

            var restaurantsRaw = await approvedBase
                .Include(r => r.MenuItems.Where(m => !m.IsDeleted && m.ApprovalStatus == FoodApprovalStatus.Approved && m.IsAvailable))
                .ToListAsync();

            var cards = new List<MenuDiscoveryRestaurantCard>();

            foreach (var r in restaurantsRaw)
            {
                if (!string.IsNullOrWhiteSpace(cuisine) && !string.Equals(r.CuisineType, cuisine, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (!string.IsNullOrWhiteSpace(area) && !string.Equals(r.Area, area, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (isOpen == true && !r.IsOpen)
                {
                    continue;
                }
                var isVerified = verifiedSet.Contains(r.Id);
                if (verifiedOnly == true && !isVerified)
                {
                    continue;
                }

                var allDishes = r.MenuItems.OrderByDescending(m => m.AverageRating).ThenBy(m => m.Price).ToList();
                var filteredDishes = allDishes;

                if (maxPrice.HasValue && maxPrice.Value > 0)
                {
                    filteredDishes = filteredDishes.Where(m => m.Price <= maxPrice.Value).ToList();
                    if (filteredDishes.Count == 0)
                    {
                        continue;
                    }
                }

                bool hasKeyword = !string.IsNullOrWhiteSpace(keyword);
                var matchedDishes = new List<Models.Entities.MenuItem>();
                if (hasKeyword)
                {
                    var kw = keyword!;
                    var restaurantNameMatch =
                        r.Name.Contains(kw, StringComparison.OrdinalIgnoreCase)
                        || (r.CuisineType?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)
                        || (r.Description?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false);

                    matchedDishes = filteredDishes
                        .Where(m => m.Name.Contains(kw, StringComparison.OrdinalIgnoreCase)
                                 || (m.Description?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false))
                        .ToList();

                    if (!restaurantNameMatch && matchedDishes.Count == 0)
                    {
                        continue;
                    }
                }

                // Hiển thị món khớp từ khóa lên trước, sau đó bổ sung món nổi bật khác của quán (tối đa 8 món/quán)
                var matchedIdSet = matchedDishes.Select(m => m.Id).ToHashSet();
                var displayDishes = new List<MenuDiscoveryDishItem>();
                foreach (var m in matchedDishes)
                {
                    displayDishes.Add(new MenuDiscoveryDishItem
                    {
                        Id = m.Id,
                        Name = m.Name,
                        Price = m.Price,
                        ImageUrl = m.ImageUrl,
                        Description = m.Description,
                        IsMatch = true
                    });
                }
                foreach (var m in filteredDishes)
                {
                    if (displayDishes.Count >= 8) break;
                    if (matchedIdSet.Contains(m.Id)) continue;
                    displayDishes.Add(new MenuDiscoveryDishItem
                    {
                        Id = m.Id,
                        Name = m.Name,
                        Price = m.Price,
                        ImageUrl = m.ImageUrl,
                        Description = m.Description,
                        IsMatch = false
                    });
                }

                var voucher = activeVouchers.FirstOrDefault(v => v.RestaurantId == r.Id)
                              ?? activeVouchers.FirstOrDefault(v => v.RestaurantId == null);

                string? voucherTitle = null;
                string? voucherSub = null;
                if (voucher != null)
                {
                    voucherTitle = voucher.DiscountType == VoucherDiscountType.Percentage
                        ? $"Giảm {voucher.DiscountValue:0}%"
                        : $"Giảm {voucher.DiscountValue:N0}đ";
                    voucherSub = voucher.MinOrderAmount > 0
                        ? $"Đơn từ {voucher.MinOrderAmount:N0}đ · Mã {voucher.Code}"
                        : $"Mã ưu đãi {voucher.Code}";
                }

                var minPrice = filteredDishes.Count > 0 ? filteredDishes.Min(m => m.Price) : 0m;

                cards.Add(new MenuDiscoveryRestaurantCard
                {
                    Restaurant = r,
                    IsVerified = isVerified,
                    VoucherTitle = voucherTitle,
                    VoucherSub = voucherSub,
                    MinPrice = minPrice,
                    MatchedDishCount = hasKeyword ? matchedDishes.Count : filteredDishes.Count,
                    Dishes = displayDishes
                });
            }

            cards = normalizedSort switch
            {
                "rating" => cards.OrderByDescending(c => c.Restaurant.AverageRating).ThenByDescending(c => c.Restaurant.TotalReviews).ToList(),
                "price_asc" => cards.OrderBy(c => c.MinPrice == 0 ? decimal.MaxValue : c.MinPrice).ThenByDescending(c => c.Restaurant.AverageRating).ToList(),
                "price_desc" => cards.OrderByDescending(c => c.MinPrice).ThenByDescending(c => c.Restaurant.AverageRating).ToList(),
                _ => cards.OrderByDescending(c => c.Restaurant.IsOpen)
                          .ThenByDescending(c => c.MatchedDishCount)
                          .ThenByDescending(c => c.IsVerified)
                          .ThenByDescending(c => c.Restaurant.AverageRating)
                          .ToList()
            };

            var totalRestaurants = cards.Count;
            var totalMatchedDishes = cards.Sum(c => c.MatchedDishCount);
            var totalPages = (int)Math.Ceiling(totalRestaurants / (double)pageSize);
            if (totalPages > 0 && page > totalPages) page = totalPages;

            var pagedCards = cards.Skip((page - 1) * pageSize).Take(pageSize).ToList();

            var vm = new MenuDiscoveryViewModel
            {
                Q = keyword,
                Cuisine = cuisine,
                Area = area,
                MaxPrice = maxPrice,
                IsOpen = isOpen,
                VerifiedOnly = verifiedOnly,
                Sort = normalizedSort,
                AvailableCuisines = availableCuisines,
                AvailableAreas = availableAreas,
                Restaurants = pagedCards,
                TotalRestaurants = totalRestaurants,
                TotalMatchedDishes = totalMatchedDishes,
                Page = page,
                PageSize = pageSize,
                TotalPages = totalPages
            };

            return View(vm);
        }
    }
}

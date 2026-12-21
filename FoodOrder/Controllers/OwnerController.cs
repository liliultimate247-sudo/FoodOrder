using System.Globalization;
using FoodOrder.Data;
using FoodOrder.Infrastructure;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Models.Inputs;
using FoodOrder.Models.ViewModels;
using FoodOrder.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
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

        public OwnerController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment env,
            IMenuItemApprovalService menuApprovalService,
            IRestaurantCertificationService certificationService)
        {
            _context = context;
            _userManager = userManager;
            _env = env;
            _menuApprovalService = menuApprovalService;
            _certificationService = certificationService;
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

            var todayStartUtc = DateTime.Today.ToUniversalTime();
            var orders = _context.Orders.AsNoTracking().Where(o => o.RestaurantId == restaurant.Id);

            var vm = new OwnerDashboardViewModel
            {
                Restaurant = restaurant,
                NewOrderCount = await orders.CountAsync(o => o.Status == OrderStatus.Placed),
                InProgressCount = await orders.CountAsync(o => o.Status == OrderStatus.Accepted || o.Status == OrderStatus.Preparing),
                DeliveredTodayCount = await orders.CountAsync(o => o.Status == OrderStatus.Delivered && o.CreatedAt >= todayStartUtc),
                RevenueToday = await orders
                    .Where(o => o.Status == OrderStatus.Delivered && o.CreatedAt >= todayStartUtc)
                    .SumAsync(o => (decimal?)o.SubTotal) ?? 0m,
                MenuItemCount = await _context.MenuItems.CountAsync(m => m.RestaurantId == restaurant.Id),
                SoldOutCount = await _context.MenuItems.CountAsync(m => m.RestaurantId == restaurant.Id && !m.IsAvailable),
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

            // Thống kê 6 tháng gần nhất cho biểu đồ Chủ quán
            var nowUtc = DateTime.UtcNow;
            var sixMonthsAgo = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-5);
            var monthlyRaw = await orders
                .Where(o => o.CreatedAt >= sixMonthsAgo)
                .GroupBy(o => new { o.CreatedAt.Year, o.CreatedAt.Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Count = g.Count(),
                    Revenue = g.Where(x => x.Status == OrderStatus.Delivered).Sum(x => (decimal?)x.SubTotal) ?? 0m
                })
                .ToListAsync();

            var labels = new List<string>();
            var counts = new List<int>();
            var revenues = new List<decimal>();
            for (int i = 0; i < 6; i++)
            {
                var m = sixMonthsAgo.AddMonths(i);
                labels.Add($"T{m.Month}/{m.Year}");
                var found = monthlyRaw.FirstOrDefault(x => x.Year == m.Year && x.Month == m.Month);
                counts.Add(found?.Count ?? 0);
                revenues.Add(found?.Revenue ?? 0m);
            }
            ViewData["MonthLabels"] = System.Text.Json.JsonSerializer.Serialize(labels);
            ViewData["MonthlyOrderCounts"] = System.Text.Json.JsonSerializer.Serialize(counts);
            ViewData["MonthlyRevenues"] = System.Text.Json.JsonSerializer.Serialize(revenues);

            return View(vm);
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

            var query = _context.MenuItems.AsNoTracking()
                .Include(m => m.Category)
                .Where(m => m.RestaurantId == restaurant.Id);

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
                TotalItems = await _context.MenuItems.CountAsync(m => m.RestaurantId == restaurant.Id)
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
                .FirstOrDefaultAsync(m => m.Id == id && m.RestaurantId == restaurant.Id);
            if (item == null)
            {
                return NotFound();
            }

            return View("ItemForm", new OwnerMenuItemFormViewModel
            {
                Categories = await LoadCategoriesAsync(restaurant.Id),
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

            var item = await _context.MenuItems.FirstOrDefaultAsync(m => m.Id == id && m.RestaurantId == restaurant.Id);
            if (item == null)
            {
                return NotFound();
            }

            await ValidateItemInputAsync(input, restaurant.Id);
            if (!ModelState.IsValid)
            {
                input.Id = id;
                input.CurrentImageUrl = item.ImageUrl;
                return View("ItemForm", new OwnerMenuItemFormViewModel { Input = input, Categories = await LoadCategoriesAsync(restaurant.Id) });
            }

            item.Name = input.Name.Trim();
            item.CategoryId = input.CategoryId!.Value;
            item.Price = input.Price!.Value;
            item.Description = input.Description?.Trim();
            item.IsAvailable = input.IsAvailable;
            item.ImageUrl = await ResolveImageAsync(input.ImageFile, input.ImageUrl, item.ImageUrl, "menu");
            await _context.SaveChangesAsync();

            TempData["Message"] = $"Đã cập nhật món \"{item.Name}\".";
            return RedirectToAction(nameof(Menu));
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
        public Task<IActionResult> Prepare(int id, string? returnUrl) =>
            ChangeStatusAsync(id, new[] { OrderStatus.Accepted }, OrderStatus.Preparing, returnUrl,
                "Đơn {0} đang được chuẩn bị.", "Đơn hàng đang được chuẩn bị", "Quán {1} đang chuẩn bị đơn {0} của bạn.");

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

            _context.Notifications.Add(new Notification
            {
                UserId = order.CustomerId,
                Title = notifyTitle,
                Message = string.Format(notifyFormat, order.OrderCode, restaurant.Name)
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

            var message = string.Format(successFormat, order.OrderCode);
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
                TotalRevenue = totalRevenue,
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
    }
}

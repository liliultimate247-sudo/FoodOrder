using System.Collections.Concurrent;
using FoodOrder.Data;
using FoodOrder.Models.Cart;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Models.Inputs;
using FoodOrder.Models.ViewModels;
using FoodOrder.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace FoodOrder.Controllers
{
    // Chỉ Khách hàng đã đăng nhập mới được đặt hàng
    [Authorize(Roles = "Customer")]
    public class CheckoutController : Controller
    {
        private const string IdempotencySessionKey = "CheckoutIdempotencyKey";
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> IdempotencyLocks = new();

        private readonly ApplicationDbContext _context;
        private readonly ICartService _cartService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IMemoryCache _cache;

        public CheckoutController(ApplicationDbContext context, ICartService cartService,
                                  UserManager<ApplicationUser> userManager, IMemoryCache cache)
        {
            _context = context;
            _cartService = cartService;
            _userManager = userManager;
            _cache = cache;
        }

        // GET /Checkout -> form nhập địa chỉ, ghi chú, chọn phương thức thanh toán
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var cart = _cartService.GetCart();
            var warnings = await _cartService.RefreshAsync(cart);
            if (cart.IsEmpty)
            {
                TempData["Error"] = warnings.FirstOrDefault() ?? "Giỏ hàng đang trống, hãy chọn món trước khi thanh toán.";
                return RedirectToAction("Index", "Cart");
            }

            var user = await _userManager.GetUserAsync(User);
            var input = new CheckoutInput
            {
                DeliveryAddress = user?.Address,     // điền sẵn địa chỉ trong hồ sơ
                PaymentMethod = PaymentMethod.CashOnDelivery
            };

            var key = Guid.NewGuid().ToString("N");
            HttpContext.Session.SetString(IdempotencySessionKey, key);
            ViewData["IdempotencyKey"] = key;
            return View(await BuildViewModelAsync(input, cart, warnings));
        }

        // POST /Checkout -> tạo đơn hàng (Placed)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index([Bind(Prefix = "Input")] CheckoutInput input, string? idempotencyKey)
        {
            var customerId = _userManager.GetUserId(User)!;
            var sessionKey = HttpContext.Session.GetString(IdempotencySessionKey);
            var effectiveKey = !string.IsNullOrWhiteSpace(idempotencyKey) ? idempotencyKey.Trim() : sessionKey;

            if (string.IsNullOrWhiteSpace(effectiveKey))
            {
                TempData["Error"] = "Phiên thanh toán không hợp lệ hoặc đã hết hạn. Vui lòng thử lại.";
                return RedirectToAction(nameof(Index));
            }

            var cacheKey = $"idem:{customerId}:{effectiveKey}";
            var keyLock = IdempotencyLocks.GetOrAdd(cacheKey, _ => new SemaphoreSlim(1, 1));
            await keyLock.WaitAsync();
            try
            {
                if (_cache.TryGetValue<(int OrderId, PaymentMethod Method)>(cacheKey, out var cachedResult))
                {
                    return RedirectToOrderResult(cachedResult.OrderId, cachedResult.Method);
                }

                if (!string.Equals(effectiveKey, sessionKey, StringComparison.Ordinal))
                {
                    TempData["Error"] = "Yêu cầu thanh toán không hợp lệ hoặc đã được xử lý.";
                    return RedirectToAction(nameof(Index));
                }

                ViewData["IdempotencyKey"] = effectiveKey;
            var cart = _cartService.GetCart();
            var warnings = await _cartService.RefreshAsync(cart);
            if (cart.IsEmpty)
            {
                TempData["Error"] = warnings.FirstOrDefault() ?? "Giỏ hàng đang trống, hãy chọn món trước khi thanh toán.";
                return RedirectToAction("Index", "Cart");
            }

            // Giá/món vừa thay đổi: hiện lại form để khách xác nhận lại tổng tiền
            if (warnings.Any())
            {
                ModelState.AddModelError(string.Empty, "Giỏ hàng vừa được cập nhật theo thực đơn mới, vui lòng kiểm tra lại trước khi đặt.");
            }

            var restaurant = await _context.Restaurants
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == cart.RestaurantId && r.Status == RestaurantStatus.Approved);

            if (restaurant == null)
            {
                _cartService.Clear();
                TempData["Error"] = "Nhà hàng không còn hoạt động, giỏ hàng đã được làm trống.";
                return RedirectToAction("Index", "Cart");
            }

            if (!restaurant.IsOpen)
            {
                ModelState.AddModelError(string.Empty, $"Nhà hàng \"{restaurant.Name}\" đang đóng cửa, chưa thể đặt hàng.");
            }

            if (!ModelState.IsValid)
            {
                return View(await BuildViewModelAsync(input, cart, warnings));
            }

            var user = await _userManager.GetUserAsync(User);

            // C-04: Lấy lại giá hiện tại từ Database, không tin tưởng UnitPrice/SubTotal từ Session
            var menuItemIds = cart.Items.Select(i => i.MenuItemId).Distinct().ToList();
            var dbMenuItems = await _context.MenuItems
                .AsNoTracking()
                .Include(m => m.Options)
                .Where(m => menuItemIds.Contains(m.Id))
                .ToDictionaryAsync(m => m.Id);

            decimal subTotal = 0m;
            var orderItems = new List<OrderItem>();

            foreach (var line in cart.Items)
            {
                if (line.Quantity <= 0 ||
                    !dbMenuItems.TryGetValue(line.MenuItemId, out var dbItem) ||
                    dbItem.RestaurantId != restaurant.Id ||
                    !dbItem.IsAvailable)
                {
                    ModelState.AddModelError(string.Empty, $"Món \"{line.Name}\" không còn khả dụng hoặc số lượng không hợp lệ.");
                    return View(await BuildViewModelAsync(input, cart, warnings));
                }

                var selectedOptionIds = line.Options.Select(o => o.Id).ToHashSet();
                var dbOptions = dbItem.Options
                    .Where(o => selectedOptionIds.Contains(o.Id) && o.IsAvailable)
                    .ToList();

                var unitPrice = dbItem.Price + dbOptions.Sum(o => o.AdditionalPrice);
                subTotal += unitPrice * line.Quantity;

                var optionSnapshots = dbOptions.Select(o => new CartItemOption
                {
                    Id = o.Id,
                    Name = o.Name,
                    AdditionalPrice = o.AdditionalPrice
                }).ToList();

                orderItems.Add(new OrderItem
                {
                    MenuItemId = dbItem.Id,
                    Quantity = line.Quantity,
                    UnitPrice = unitPrice,
                    SelectedOptionsJson = CartItemOption.ToJson(optionSnapshots),
                    Note = line.Note
                });
            }

            var deliveryFee = ShoppingCart.DeliveryFee;
            var totalAmount = subTotal + deliveryFee;

            var order = new Order
            {
                OrderCode = await GenerateOrderCodeAsync(),
                CustomerId = customerId,
                RestaurantId = restaurant.Id,
                DeliveryAddress = input.DeliveryAddress!.Trim(),
                DeliveryLatitude = user?.Latitude ?? 0,
                DeliveryLongitude = user?.Longitude ?? 0,
                Note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim(),
                SubTotal = subTotal,
                DeliveryFee = deliveryFee,
                DiscountAmount = 0m,
                TotalAmount = totalAmount,
                PaymentMethod = input.PaymentMethod!.Value,
                PaymentStatus = PaymentStatus.Pending,
                Status = OrderStatus.Placed,
                CreatedAt = DateTime.UtcNow,
                OrderItems = orderItems
            };

            // Báo cho chủ nhà hàng có đơn mới
            _context.Notifications.Add(new Notification
            {
                UserId = restaurant.OwnerId,
                Title = "Có đơn hàng mới",
                Message = $"Đơn {order.OrderCode} ({order.TotalAmount:N0} đ) vừa được đặt và đang chờ quán xác nhận."
            });

                await using var tx = await _context.Database.BeginTransactionAsync();
                _context.Orders.Add(order);
                await _context.SaveChangesAsync();      // Order + OrderItems + Notification trong cùng một giao dịch
                await tx.CommitAsync();

                _cache.Set(cacheKey, (order.Id, order.PaymentMethod), TimeSpan.FromMinutes(15));
                HttpContext.Session.Remove(IdempotencySessionKey);
                _cartService.Clear();

                if (order.PaymentMethod != PaymentMethod.OnlineSandbox)
                {
                    TempData["Message"] = $"Đặt hàng thành công! Mã đơn của bạn là {order.OrderCode}.";
                }
                return RedirectToOrderResult(order.Id, order.PaymentMethod);
            }
            finally
            {
                keyLock.Release();
            }
        }

        private IActionResult RedirectToOrderResult(int orderId, PaymentMethod method)
        {
            if (method == PaymentMethod.OnlineSandbox)
            {
                return RedirectToAction(nameof(SandboxPayment), new { id = orderId });
            }
            return RedirectToAction("Details", "CustomerOrder", new { id = orderId });
        }

        // GET /Checkout/SandboxPayment/5 -> cổng thanh toán giả lập
        [HttpGet]
        public async Task<IActionResult> SandboxPayment(int id)
        {
            var order = await FindPayableOrderAsync(id);
            if (order == null)
            {
                return NotFound();
            }

            if (order.PaymentStatus == PaymentStatus.Paid || order.Status == OrderStatus.Cancelled)
            {
                TempData["Error"] = "Đơn hàng này không cần thanh toán nữa.";
                return RedirectToAction("Details", "CustomerOrder", new { id });
            }

            return View(order);
        }

        // POST /Checkout/SandboxPayment/5 (success=true: thanh toán thành công, false: mô phỏng thất bại)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SandboxPayment(int id, bool success)
        {
            var order = await FindPayableOrderAsync(id, tracking: true);
            if (order == null)
            {
                return NotFound();
            }

            if (order.PaymentStatus == PaymentStatus.Paid || order.Status == OrderStatus.Cancelled)
            {
                TempData["Error"] = "Đơn hàng này không cần thanh toán nữa.";
                return RedirectToAction("Details", "CustomerOrder", new { id });
            }

            order.PaymentStatus = success ? PaymentStatus.Paid : PaymentStatus.Failed;
            order.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            if (success)
            {
                TempData["Message"] = $"Thanh toán thành công {order.TotalAmount:N0} đ cho đơn {order.OrderCode}.";
            }
            else
            {
                TempData["Error"] = "Thanh toán thất bại (giả lập). Bạn có thể thanh toán lại hoặc hủy đơn.";
            }

            return RedirectToAction("Details", "CustomerOrder", new { id });
        }

        private async Task<Order?> FindPayableOrderAsync(int id, bool tracking = false)
        {
            var customerId = _userManager.GetUserId(User);
            var query = _context.Orders.Include(o => o.Restaurant).AsQueryable();
            if (!tracking)
            {
                query = query.AsNoTracking();
            }

            // Chỉ chủ đơn mới thanh toán được, và chỉ với đơn chọn thanh toán online
            return await query.FirstOrDefaultAsync(o =>
                o.Id == id &&
                o.CustomerId == customerId &&
                o.PaymentMethod == PaymentMethod.OnlineSandbox);
        }

        private async Task<CheckoutViewModel> BuildViewModelAsync(CheckoutInput input, ShoppingCart cart, List<string> warnings)
        {
            var isOpen = await _context.Restaurants
                .Where(r => r.Id == cart.RestaurantId)
                .Select(r => r.IsOpen)
                .FirstOrDefaultAsync();

            return new CheckoutViewModel
            {
                Input = input,
                Cart = cart,
                RestaurantIsOpen = isOpen,
                Warnings = warnings
            };
        }

        // Mã đơn dạng FO2612101530421234 (thời gian + số ngẫu nhiên), đảm bảo không trùng
        private async Task<string> GenerateOrderCodeAsync()
        {
            while (true)
            {
                var code = $"FO{DateTime.Now:yyMMddHHmmss}{Random.Shared.Next(1000, 10000)}";
                if (!await _context.Orders.AnyAsync(o => o.OrderCode == code))
                {
                    return code;
                }
            }
        }
    }
}

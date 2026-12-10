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

namespace FoodOrder.Controllers
{
    // Chỉ Khách hàng đã đăng nhập mới được đặt hàng
    [Authorize(Roles = "Customer")]
    public class CheckoutController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ICartService _cartService;
        private readonly UserManager<ApplicationUser> _userManager;

        public CheckoutController(ApplicationDbContext context, ICartService cartService,
                                  UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _cartService = cartService;
            _userManager = userManager;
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

            return View(await BuildViewModelAsync(input, cart, warnings));
        }

        // POST /Checkout -> tạo đơn hàng (Placed)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index([Bind(Prefix = "Input")] CheckoutInput input)
        {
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

            var customerId = _userManager.GetUserId(User)!;
            var user = await _userManager.GetUserAsync(User);

            var order = new Order
            {
                OrderCode = await GenerateOrderCodeAsync(),
                CustomerId = customerId,
                RestaurantId = restaurant.Id,
                DeliveryAddress = input.DeliveryAddress!.Trim(),
                DeliveryLatitude = user?.Latitude ?? 0,
                DeliveryLongitude = user?.Longitude ?? 0,
                Note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim(),
                SubTotal = cart.SubTotal,
                DeliveryFee = ShoppingCart.DeliveryFee,
                DiscountAmount = 0m,
                TotalAmount = cart.Total,
                PaymentMethod = input.PaymentMethod!.Value,
                PaymentStatus = PaymentStatus.Pending,
                Status = OrderStatus.Placed,
                CreatedAt = DateTime.UtcNow
            };

            foreach (var line in cart.Items)
            {
                order.OrderItems.Add(new OrderItem
                {
                    MenuItemId = line.MenuItemId,
                    Quantity = line.Quantity,
                    UnitPrice = line.UnitPrice,
                    SelectedOptionsJson = CartItemOption.ToJson(line.Options),
                    Note = line.Note
                });
            }

            // Báo cho chủ nhà hàng có đơn mới
            _context.Notifications.Add(new Notification
            {
                UserId = restaurant.OwnerId,
                Title = "Có đơn hàng mới",
                Message = $"Đơn {order.OrderCode} ({order.TotalAmount:N0} đ) vừa được đặt và đang chờ quán xác nhận."
            });

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();      // Order + OrderItems + Notification trong cùng một giao dịch

            _cartService.Clear();

            if (order.PaymentMethod == PaymentMethod.OnlineSandbox)
            {
                return RedirectToAction(nameof(SandboxPayment), new { id = order.Id });
            }

            // Post/Redirect/Get: làm mới trang tiếp theo sẽ không gửi lại đơn hàng
            TempData["Message"] = $"Đặt hàng thành công! Mã đơn của bạn là {order.OrderCode}.";
            return RedirectToAction("Details", "CustomerOrder", new { id = order.Id });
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

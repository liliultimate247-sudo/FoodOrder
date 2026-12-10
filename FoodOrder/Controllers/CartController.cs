using FoodOrder.Data;
using FoodOrder.Models.Enums;
using FoodOrder.Models.Inputs;
using FoodOrder.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Controllers
{
    // Giỏ hàng lưu bằng Session: khách chưa đăng nhập vẫn chọn món được,
    // chỉ khi thanh toán mới cần đăng nhập.
    public class CartController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ICartService _cartService;

        public CartController(ApplicationDbContext context, ICartService cartService)
        {
            _context = context;
            _cartService = cartService;
        }

        // GET /Cart
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var cart = _cartService.GetCart();
            ViewData["Warnings"] = await _cartService.RefreshAsync(cart);
            return View(cart);
        }

        // POST /Cart/Add
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(AddToCartInput input, string? returnUrl)
        {
            var menuItem = await _context.MenuItems
                .AsNoTracking()
                .Include(m => m.Options)
                .Include(m => m.Restaurant)
                .FirstOrDefaultAsync(m => m.Id == input.MenuItemId);

            if (menuItem == null || menuItem.Restaurant.Status != RestaurantStatus.Approved)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                TempData["Error"] = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .FirstOrDefault() ?? "Dữ liệu không hợp lệ.";
                return BackTo(returnUrl, menuItem.RestaurantId);
            }

            if (!menuItem.IsAvailable)
            {
                TempData["Error"] = $"\"{menuItem.Name}\" hiện đã hết món.";
                return BackTo(returnUrl, menuItem.RestaurantId);
            }

            if (!menuItem.Restaurant.IsOpen)
            {
                TempData["Error"] = $"Nhà hàng \"{menuItem.Restaurant.Name}\" đang đóng cửa.";
                return BackTo(returnUrl, menuItem.RestaurantId);
            }

            // Không tin dữ liệu gửi lên: chỉ nhận các tùy chọn thật sự thuộc món này và còn phục vụ
            var selectedOptions = menuItem.Options
                .Where(o => o.IsAvailable && input.OptionIds.Contains(o.Id))
                .ToList();

            var cart = _cartService.GetCart();
            try
            {
                cart.AddItem(menuItem, selectedOptions, input.Quantity, input.Note);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                TempData["Error"] = ex.Message;
                return BackTo(returnUrl, menuItem.RestaurantId);
            }

            _cartService.SaveCart(cart);
            TempData["Message"] = $"Đã thêm {input.Quantity} × \"{menuItem.Name}\" vào giỏ hàng.";
            return BackTo(returnUrl, menuItem.RestaurantId);
        }

        // POST /Cart/Increase, /Cart/Decrease, /Cart/Remove
        // Thay đổi dữ liệu luôn dùng POST: request GET không bao giờ được thay đổi dữ liệu
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Increase(string lineId)
        {
            return ChangeCart(cart => cart.ChangeQuantity(lineId, +1), null);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Decrease(string lineId)
        {
            return ChangeCart(cart => cart.ChangeQuantity(lineId, -1), null);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Remove(string lineId)
        {
            return ChangeCart(cart => cart.Remove(lineId), "Đã xóa món khỏi giỏ hàng.");
        }

        // POST /Cart/Clear
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Clear()
        {
            _cartService.Clear();
            TempData["Message"] = "Đã xóa toàn bộ giỏ hàng.";
            return RedirectToAction(nameof(Index));
        }

        // private: hàm trợ giúp, không phải action (không truy cập được bằng URL)
        private IActionResult ChangeCart(Action<Models.Cart.ShoppingCart> change, string? doneText)
        {
            var cart = _cartService.GetCart();
            try
            {
                change(cart);           // Model tự kiểm tra quy tắc nghiệp vụ
                _cartService.SaveCart(cart);
                if (doneText != null)
                {
                    TempData["Message"] = doneText;
                }
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction(nameof(Index));
        }

        private IActionResult BackTo(string? returnUrl, int restaurantId)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }
            return RedirectToAction("Details", "Restaurant", new { id = restaurantId });
        }
    }
}

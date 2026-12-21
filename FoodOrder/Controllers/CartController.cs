using FoodOrder.Data;
using FoodOrder.Models.Cart;
using FoodOrder.Models.Enums;
using FoodOrder.Models.Inputs;
using FoodOrder.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Controllers
{
    [Authorize(Roles = "Customer")]
    public class CartController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ICartService _cartService;

        public CartController(ApplicationDbContext context, ICartService cartService)
        {
            _context = context;
            _cartService = cartService;
        }

        private bool IsAjaxRequest() =>
            string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase) ||
            Request.Headers.Accept.Any(a => a?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true);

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
            var isAjax = IsAjaxRequest();
            var menuItem = await _context.MenuItems
                .AsNoTracking()
                .Include(m => m.Options)
                .Include(m => m.Restaurant)
                .FirstOrDefaultAsync(m => m.Id == input.MenuItemId);

            if (menuItem == null || menuItem.IsDeleted || menuItem.ApprovalStatus != FoodApprovalStatus.Approved || menuItem.Restaurant.Status != RestaurantStatus.Approved)
            {
                return isAjax
                    ? NotFound(new { success = false, message = "Món ăn không còn tồn tại." })
                    : NotFound();
            }

            if (!ModelState.IsValid)
            {
                var err = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .FirstOrDefault() ?? "Dữ liệu không hợp lệ.";
                if (isAjax) return BadRequest(new { success = false, message = err });
                TempData["Error"] = err;
                return BackTo(returnUrl, menuItem.RestaurantId);
            }

            if (!menuItem.IsAvailable)
            {
                var err = $"\"{menuItem.Name}\" hiện đã hết món.";
                if (isAjax) return BadRequest(new { success = false, message = err });
                TempData["Error"] = err;
                return BackTo(returnUrl, menuItem.RestaurantId);
            }

            if (!menuItem.Restaurant.IsOpen)
            {
                var err = $"Nhà hàng \"{menuItem.Restaurant.Name}\" đang đóng cửa.";
                if (isAjax) return BadRequest(new { success = false, message = err });
                TempData["Error"] = err;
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
                if (isAjax) return BadRequest(new { success = false, message = ex.Message });
                TempData["Error"] = ex.Message;
                return BackTo(returnUrl, menuItem.RestaurantId);
            }

            _cartService.SaveCart(cart);
            var msg = $"Đã thêm {input.Quantity} × \"{menuItem.Name}\" vào giỏ hàng.";
            if (isAjax)
            {
                return Json(new
                {
                    success = true,
                    message = msg,
                    itemName = menuItem.Name,
                    itemImage = menuItem.ImageUrl,
                    totalQuantity = cart.TotalQuantity,
                    subTotal = cart.SubTotal,
                    deliveryFee = ShoppingCart.DeliveryFee,
                    total = cart.Total,
                    restaurantName = cart.RestaurantName
                });
            }

            TempData["Message"] = msg;
            return BackTo(returnUrl, menuItem.RestaurantId);
        }

        // POST /Cart/Increase, /Cart/Decrease, /Cart/Remove
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Increase(string lineId)
        {
            return ChangeCart(lineId, cart => cart.ChangeQuantity(lineId, +1), null);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Decrease(string lineId)
        {
            return ChangeCart(lineId, cart => cart.ChangeQuantity(lineId, -1), null);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Remove(string lineId)
        {
            return ChangeCart(lineId, cart => cart.Remove(lineId), "Đã xóa món khỏi giỏ hàng.");
        }

        // POST /Cart/Clear
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Clear()
        {
            _cartService.Clear();
            if (IsAjaxRequest())
            {
                return Json(new
                {
                    success = true,
                    message = "Đã xóa toàn bộ giỏ hàng.",
                    totalQuantity = 0,
                    subTotal = 0m,
                    total = 0m,
                    isEmpty = true
                });
            }

            TempData["Message"] = "Đã xóa toàn bộ giỏ hàng.";
            return RedirectToAction(nameof(Index));
        }

        private IActionResult ChangeCart(string lineId, Action<ShoppingCart> change, string? doneText)
        {
            var isAjax = IsAjaxRequest();
            var cart = _cartService.GetCart();
            try
            {
                change(cart);
                _cartService.SaveCart(cart);

                if (isAjax)
                {
                    var updatedLine = cart.Items.FirstOrDefault(i => i.LineId == lineId);
                    return Json(new
                    {
                        success = true,
                        message = doneText,
                        lineId,
                        removed = updatedLine == null,
                        lineQuantity = updatedLine?.Quantity ?? 0,
                        lineTotal = updatedLine?.LineTotal ?? 0m,
                        maxQuantity = ShoppingCart.MaxQuantityPerLine,
                        totalQuantity = cart.TotalQuantity,
                        subTotal = cart.SubTotal,
                        deliveryFee = cart.IsEmpty ? 0m : ShoppingCart.DeliveryFee,
                        total = cart.IsEmpty ? 0m : cart.Total,
                        isEmpty = cart.IsEmpty
                    });
                }

                if (doneText != null)
                {
                    TempData["Message"] = doneText;
                }
            }
            catch (InvalidOperationException ex)
            {
                if (isAjax) return BadRequest(new { success = false, message = ex.Message });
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

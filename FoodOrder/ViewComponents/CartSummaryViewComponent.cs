using FoodOrder.Services;
using Microsoft.AspNetCore.Mvc;

namespace FoodOrder.ViewComponents
{
    public sealed record CartSummaryModel(int TotalQuantity, decimal SubTotal);

    // Hiển thị nút Giỏ hàng kèm số lượng & tổng tiền trực tiếp trên thanh điều hướng
    public class CartSummaryViewComponent : ViewComponent
    {
        private readonly ICartService _cartService;

        public CartSummaryViewComponent(ICartService cartService)
        {
            _cartService = cartService;
        }

        public IViewComponentResult Invoke()
        {
            var cart = _cartService.GetCart();
            return View(new CartSummaryModel(cart.TotalQuantity, cart.SubTotal));
        }
    }
}

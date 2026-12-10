using FoodOrder.Services;
using Microsoft.AspNetCore.Mvc;

namespace FoodOrder.ViewComponents
{
    // Hiển thị link "Giỏ hàng" kèm số món trên thanh điều hướng: <vc:cart-summary />
    public class CartSummaryViewComponent : ViewComponent
    {
        private readonly ICartService _cartService;

        public CartSummaryViewComponent(ICartService cartService)
        {
            _cartService = cartService;
        }

        public IViewComponentResult Invoke()
        {
            // Kết xuất Views/Shared/Components/CartSummary/Default.cshtml
            return View(_cartService.GetCart().TotalQuantity);
        }
    }
}

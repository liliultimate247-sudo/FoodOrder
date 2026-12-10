using FoodOrder.Models.Cart;

namespace FoodOrder.Services;

public interface ICartService
{
    ShoppingCart GetCart();
    void SaveCart(ShoppingCart cart);
    void Clear();

    // Đồng bộ giỏ hàng với thực đơn hiện tại (giá, tên, món hết hàng...).
    // Trả về các cảnh báo để hiển thị cho khách; giỏ hàng được lưu lại nếu có thay đổi.
    Task<List<string>> RefreshAsync(ShoppingCart cart);
}

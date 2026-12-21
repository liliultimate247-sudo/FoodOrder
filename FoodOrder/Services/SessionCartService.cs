using FoodOrder.Data;
using FoodOrder.Infrastructure;
using FoodOrder.Models.Cart;
using FoodOrder.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Services;

// Giỏ hàng được lưu trong Session của từng người dùng (key: FoodOrder.Cart)
public class SessionCartService : ICartService
{
    private const string CartSessionKey = "FoodOrder.Cart";

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ApplicationDbContext _context;

    public SessionCartService(IHttpContextAccessor httpContextAccessor, ApplicationDbContext context)
    {
        _httpContextAccessor = httpContextAccessor;
        _context = context;
    }

    private ISession Session => _httpContextAccessor.HttpContext?.Session
        ?? throw new InvalidOperationException("Session chưa được cấu hình (thiếu app.UseSession()).");

    public ShoppingCart GetCart()
    {
        return Session.GetObject<ShoppingCart>(CartSessionKey) ?? new ShoppingCart();
    }

    public void SaveCart(ShoppingCart cart)
    {
        if (cart.IsEmpty)
        {
            Session.Remove(CartSessionKey);
            return;
        }

        Session.SetObject(CartSessionKey, cart);
    }

    public void Clear()
    {
        Session.Remove(CartSessionKey);
    }

    public async Task<List<string>> RefreshAsync(ShoppingCart cart)
    {
        var warnings = new List<string>();
        if (cart.IsEmpty)
        {
            return warnings;
        }

        var menuItemIds = cart.Items.Select(i => i.MenuItemId).Distinct().ToList();
        var menuItems = await _context.MenuItems
            .AsNoTracking()
            .Include(m => m.Options)
            .Include(m => m.Restaurant)
            .Where(m => menuItemIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id);

        var changed = false;
        foreach (var line in cart.Items.ToList())
        {
            if (!menuItems.TryGetValue(line.MenuItemId, out var menuItem)
                || menuItem.IsDeleted
                || menuItem.ApprovalStatus != FoodApprovalStatus.Approved
                || menuItem.RestaurantId != cart.RestaurantId
                || menuItem.Restaurant.Status != RestaurantStatus.Approved)
            {
                warnings.Add($"\"{line.Name}\" không còn được bán hoặc chưa được phê duyệt nên đã bị xóa khỏi giỏ hàng.");
                cart.Remove(line.LineId);
                changed = true;
                continue;
            }

            if (!menuItem.IsAvailable)
            {
                warnings.Add($"\"{line.Name}\" đã hết món nên đã bị xóa khỏi giỏ hàng.");
                cart.Remove(line.LineId);
                changed = true;
                continue;
            }

            var availableOptions = menuItem.Options.Where(o => o.IsAvailable).ToDictionary(o => o.Id);
            if (line.Options.Any(o => !availableOptions.ContainsKey(o.Id)))
            {
                warnings.Add($"Một số tùy chọn của \"{line.Name}\" đã ngừng phục vụ nên món này đã bị xóa khỏi giỏ hàng.");
                cart.Remove(line.LineId);
                changed = true;
                continue;
            }

            // Cập nhật theo giá & tên mới nhất từ thực đơn (không tin dữ liệu cũ trong Session)
            var oldUnitPrice = line.UnitPrice;
            line.Name = menuItem.Name;
            line.ImageUrl = menuItem.ImageUrl;
            line.BasePrice = menuItem.Price;
            foreach (var option in line.Options)
            {
                var current = availableOptions[option.Id];
                option.Name = current.Name;
                option.AdditionalPrice = current.AdditionalPrice;
            }

            if (line.UnitPrice != oldUnitPrice)
            {
                warnings.Add($"Giá của \"{line.Name}\" đã thay đổi từ {oldUnitPrice:N0} đ thành {line.UnitPrice:N0} đ.");
                changed = true;
            }

            cart.RestaurantName = menuItem.Restaurant.Name;
        }

        if (changed)
        {
            SaveCart(cart);
        }

        return warnings;
    }
}

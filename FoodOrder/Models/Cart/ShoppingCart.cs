using FoodOrder.Models.Entities;
using System.Text.Json.Serialization;

namespace FoodOrder.Models.Cart;

// Giỏ hàng lưu trong Session. Model tự kiểm tra các quy tắc nghiệp vụ
// và ném InvalidOperationException / ArgumentException khi vi phạm (giống Order.AddItem trong code mẫu).
public class ShoppingCart
{
    public const int MaxQuantityPerLine = 50;
    public const decimal DeliveryFee = 15000m;

    // Một đơn hàng chỉ thuộc về một nhà hàng nên giỏ hàng cũng chỉ chứa món của một nhà hàng
    public int? RestaurantId { get; set; }
    public string? RestaurantName { get; set; }
    public List<CartItem> Items { get; set; } = new();

    [JsonIgnore]
    public bool IsEmpty => Items.Count == 0;

    [JsonIgnore]
    public int TotalQuantity => Items.Sum(i => i.Quantity);

    [JsonIgnore]
    public decimal SubTotal => Items.Sum(i => i.LineTotal);

    [JsonIgnore]
    public decimal Total => IsEmpty ? 0m : SubTotal + DeliveryFee;

    public CartItem AddItem(MenuItem menuItem, List<MenuOption> selectedOptions, int quantity, string? note)
    {
        if (quantity < 1 || quantity > MaxQuantityPerLine)
        {
            throw new ArgumentException($"Số lượng phải từ 1 đến {MaxQuantityPerLine}.");
        }

        if (!IsEmpty && RestaurantId != menuItem.RestaurantId)
        {
            throw new InvalidOperationException(
                $"Giỏ hàng đang có món của \"{RestaurantName}\". Mỗi đơn chỉ đặt từ một nhà hàng, " +
                "hãy thanh toán hoặc xóa giỏ hàng trước khi chọn món của nhà hàng khác.");
        }

        RestaurantId = menuItem.RestaurantId;
        RestaurantName = menuItem.Restaurant?.Name ?? RestaurantName;

        var lineId = CartItem.BuildLineId(menuItem.Id, selectedOptions.Select(o => o.Id));
        var existing = Items.FirstOrDefault(i => i.LineId == lineId);
        var trimmedNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();

        if (existing != null)
        {
            if (existing.Quantity + quantity > MaxQuantityPerLine)
            {
                throw new InvalidOperationException(
                    $"Mỗi món chỉ được đặt tối đa {MaxQuantityPerLine} phần trong một đơn.");
            }

            existing.Quantity += quantity;
            if (trimmedNote != null)
            {
                existing.Note = trimmedNote;
            }
            return existing;
        }

        var line = new CartItem
        {
            LineId = lineId,
            MenuItemId = menuItem.Id,
            Name = menuItem.Name,
            ImageUrl = menuItem.ImageUrl,
            BasePrice = menuItem.Price,
            Quantity = quantity,
            Note = trimmedNote,
            Options = selectedOptions
                .OrderBy(o => o.Id)
                .Select(o => new CartItemOption { Id = o.Id, Name = o.Name, AdditionalPrice = o.AdditionalPrice })
                .ToList()
        };
        Items.Add(line);
        return line;
    }

    // delta = +1 (tăng) hoặc -1 (giảm). Giảm về 0 thì xóa dòng.
    public void ChangeQuantity(string lineId, int delta)
    {
        var line = FindLine(lineId);
        var newQuantity = line.Quantity + delta;

        if (newQuantity > MaxQuantityPerLine)
        {
            throw new InvalidOperationException(
                $"Mỗi món chỉ được đặt tối đa {MaxQuantityPerLine} phần trong một đơn.");
        }

        if (newQuantity <= 0)
        {
            Remove(lineId);
            return;
        }

        line.Quantity = newQuantity;
    }

    public void Remove(string lineId)
    {
        Items.RemoveAll(i => i.LineId == lineId);
        if (IsEmpty)
        {
            Clear();
        }
    }

    public void Clear()
    {
        Items.Clear();
        RestaurantId = null;
        RestaurantName = null;
    }

    private CartItem FindLine(string lineId)
    {
        return Items.FirstOrDefault(i => i.LineId == lineId)
            ?? throw new InvalidOperationException("Món này không còn trong giỏ hàng.");
    }
}

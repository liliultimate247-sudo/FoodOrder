using System.Text.Json.Serialization;

namespace FoodOrder.Models.Cart;

// Một dòng trong giỏ hàng: cùng một món + cùng bộ tùy chọn = cùng một dòng
public class CartItem
{
    public string LineId { get; set; } = string.Empty;
    public int MenuItemId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public decimal BasePrice { get; set; }
    public int Quantity { get; set; }
    public string? Note { get; set; }
    public List<CartItemOption> Options { get; set; } = new();

    // Các thuộc tính tính toán: không lưu vào Session
    [JsonIgnore]
    public decimal UnitPrice => BasePrice + Options.Sum(o => o.AdditionalPrice);

    [JsonIgnore]
    public decimal LineTotal => UnitPrice * Quantity;

    [JsonIgnore]
    public string OptionsText => string.Join(", ", Options.Select(o => o.Name));

    public static string BuildLineId(int menuItemId, IEnumerable<int> optionIds)
    {
        var sortedIds = optionIds.Distinct().OrderBy(id => id).ToList();
        return sortedIds.Count == 0
            ? menuItemId.ToString()
            : $"{menuItemId}-{string.Join("_", sortedIds)}";
    }
}

using System.Text.Json;

namespace FoodOrder.Models.Cart;

// Một tùy chọn (topping, size...) khách đã chọn cho món trong giỏ.
// Cũng là định dạng được lưu vào OrderItem.SelectedOptionsJson.
public class CartItemOption
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal AdditionalPrice { get; set; }

    public static string? ToJson(List<CartItemOption> options)
    {
        return options.Count == 0 ? null : JsonSerializer.Serialize(options);
    }

    // Đọc lại SelectedOptionsJson của OrderItem; dữ liệu hỏng thì trả về danh sách rỗng
    public static List<CartItemOption> FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<CartItemOption>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<CartItemOption>>(json) ?? new List<CartItemOption>();
        }
        catch (JsonException)
        {
            return new List<CartItemOption>();
        }
    }
}

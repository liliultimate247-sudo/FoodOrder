using System.ComponentModel.DataAnnotations;

namespace FoodOrder.Models.Inputs;

// Dữ liệu gửi lên từ nút "Thêm vào giỏ" ở trang chi tiết nhà hàng
public class AddToCartInput
{
    [Range(1, int.MaxValue)]
    public int MenuItemId { get; set; }

    [Range(1, 50, ErrorMessage = "Số lượng phải từ {1} đến {2}.")]
    public int Quantity { get; set; } = 1;

    // Bound từ các checkbox name="OptionIds"
    public List<int> OptionIds { get; set; } = new();

    [StringLength(300, ErrorMessage = "Ghi chú tối đa {1} ký tự.")]
    public string? Note { get; set; }
}

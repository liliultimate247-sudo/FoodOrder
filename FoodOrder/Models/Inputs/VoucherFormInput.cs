using System.ComponentModel.DataAnnotations;
using FoodOrder.Models.Enums;

namespace FoodOrder.Models.Inputs;

public class VoucherFormInput
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã giảm giá.")]
    [StringLength(30, MinimumLength = 3, ErrorMessage = "Mã giảm giá từ 3 đến 30 ký tự.")]
    [Display(Name = "Mã Voucher")]
    public string Code { get; set; } = string.Empty;

    [StringLength(200, ErrorMessage = "Mô tả tối đa 200 ký tự.")]
    [Display(Name = "Mô tả ưu đãi")]
    public string? Description { get; set; }

    [Display(Name = "Loại giảm giá")]
    public VoucherDiscountType DiscountType { get; set; } = VoucherDiscountType.FixedAmount;

    [Required(ErrorMessage = "Vui lòng nhập mức giảm.")]
    [Range(1, 10000000, ErrorMessage = "Mức giảm phải lớn hơn 0.")]
    [Display(Name = "Giá trị giảm")]
    public decimal DiscountValue { get; set; } = 15000m;

    [Range(0, 10000000, ErrorMessage = "Giảm tối đa không hợp lệ.")]
    [Display(Name = "Giảm tối đa (khi giảm %)")]
    public decimal? MaxDiscountAmount { get; set; }

    [Range(0, 100000000, ErrorMessage = "Đơn tối thiểu phải >= 0.")]
    [Display(Name = "Đơn tối thiểu (đ)")]
    public decimal MinOrderAmount { get; set; } = 50000m;

    [Required(ErrorMessage = "Chọn ngày bắt đầu.")]
    [DataType(DataType.Date)]
    [Display(Name = "Ngày bắt đầu")]
    public DateTime StartDate { get; set; } = DateTime.Today;

    [Required(ErrorMessage = "Chọn ngày kết thúc.")]
    [DataType(DataType.Date)]
    [Display(Name = "Ngày kết thúc")]
    public DateTime EndDate { get; set; } = DateTime.Today.AddDays(30);

    [Range(1, 1000000, ErrorMessage = "Lượt sử dụng từ 1 trở lên.")]
    [Display(Name = "Giới hạn lượt dùng")]
    public int UsageLimit { get; set; } = 100;

    [Display(Name = "Đang kích hoạt")]
    public bool IsActive { get; set; } = true;

    [Display(Name = "Áp dụng cho quán (bỏ trống = Toàn sàn)")]
    public int? RestaurantId { get; set; }
}

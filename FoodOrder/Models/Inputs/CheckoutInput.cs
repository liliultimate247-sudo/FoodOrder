using FoodOrder.Models.Enums;
using System.ComponentModel.DataAnnotations;

namespace FoodOrder.Models.Inputs;

// Input model cho form thanh toán
public class CheckoutInput
{
    [Required(ErrorMessage = "Vui lòng nhập địa chỉ giao hàng.")]
    [StringLength(300, MinimumLength = 10, ErrorMessage = "Địa chỉ giao hàng phải từ {2} đến {1} ký tự.")]
    [Display(Name = "Địa chỉ giao hàng")]
    public string? DeliveryAddress { get; set; }

    public double? DeliveryLatitude { get; set; }
    public double? DeliveryLongitude { get; set; }

    [StringLength(30, ErrorMessage = "Mã giảm giá tối đa 30 ký tự.")]
    [Display(Name = "Mã giảm giá")]
    public string? VoucherCode { get; set; }

    [StringLength(500, ErrorMessage = "Ghi chú tối đa {1} ký tự.")]
    [Display(Name = "Ghi chú cho quán / tài xế")]
    public string? Note { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn phương thức thanh toán.")]
    [EnumDataType(typeof(PaymentMethod), ErrorMessage = "Phương thức thanh toán không hợp lệ.")]
    [Display(Name = "Phương thức thanh toán")]
    public PaymentMethod? PaymentMethod { get; set; } = Enums.PaymentMethod.CashOnDelivery;
}

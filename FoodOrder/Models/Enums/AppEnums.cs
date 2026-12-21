using System.ComponentModel.DataAnnotations;

namespace FoodOrder.Models.Enums;

// [Display(Name = ...)] dùng cho EnumExtensions.GetDisplayName() để hiển thị tiếng Việt trên view
public enum OrderStatus
{
    [Display(Name = "Đã đặt")] Placed = 0,
    [Display(Name = "Quán đã nhận")] Accepted = 1,
    [Display(Name = "Đang chuẩn bị")] Preparing = 2,
    [Display(Name = "Đang giao")] Delivering = 3,
    [Display(Name = "Đã giao")] Delivered = 4,
    [Display(Name = "Đã hủy")] Cancelled = 5
}

public enum PaymentMethod
{
    [Display(Name = "Thanh toán khi nhận hàng (COD)")] CashOnDelivery = 0,
    [Display(Name = "Thanh toán online (Sandbox)")] OnlineSandbox = 1
}

public enum PaymentStatus
{
    [Display(Name = "Chờ thanh toán")] Pending = 0,
    [Display(Name = "Đã thanh toán")] Paid = 1,
    [Display(Name = "Thanh toán thất bại")] Failed = 2,
    [Display(Name = "Đã hoàn tiền")] Refunded = 3
}

public enum RestaurantStatus
{
    [Display(Name = "Chờ duyệt")] PendingApproval = 0,
    [Display(Name = "Đã duyệt")] Approved = 1,
    [Display(Name = "Tạm khóa")] Suspended = 2
}

public enum VoucherDiscountType
{
    [Display(Name = "Giảm số tiền cố định")] FixedAmount = 0,
    [Display(Name = "Giảm theo phần trăm")] Percentage = 1
}


public enum FoodApprovalStatus
{
    [Display(Name = "Chờ duyệt")] Pending = 0,
    [Display(Name = "Đã duyệt")] Approved = 1,
    [Display(Name = "Từ chối")] Rejected = 2
}


public enum VerificationStatus
{
    [Display(Name = "Chưa xác minh")] Unverified = 0,
    [Display(Name = "Chờ duyệt")] Pending = 1,
    [Display(Name = "Đã xác minh")] Verified = 2,
    [Display(Name = "Từ chối")] Rejected = 3
}

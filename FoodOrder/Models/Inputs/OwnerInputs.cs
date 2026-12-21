using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace FoodOrder.Models.Inputs;

// Form hồ sơ quán (đăng ký mới + cập nhật)
public class RestaurantProfileInput
{
    [Required(ErrorMessage = "Vui lòng nhập tên quán")]
    [StringLength(200, ErrorMessage = "Tên quán tối đa 200 ký tự")]
    [Display(Name = "Tên quán")]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Mô tả tối đa 1000 ký tự")]
    [Display(Name = "Giới thiệu")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập địa chỉ")]
    [StringLength(300)]
    [Display(Name = "Địa chỉ")]
    public string Address { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập khu vực")]
    [StringLength(100)]
    [Display(Name = "Khu vực (Quận/Huyện)")]
    public string Area { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập loại ẩm thực")]
    [StringLength(100)]
    [Display(Name = "Loại ẩm thực")]
    public string CuisineType { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại")]
    [RegularExpression(@"^(0|\+84)[0-9]{9,10}$", ErrorMessage = "Số điện thoại không hợp lệ")]
    [Display(Name = "Số điện thoại")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Chọn giờ mở cửa")]
    [Display(Name = "Giờ mở cửa")]
    public TimeOnly OpenTime { get; set; } = new(8, 0);

    [Required(ErrorMessage = "Chọn giờ đóng cửa")]
    [Display(Name = "Giờ đóng cửa")]
    public TimeOnly CloseTime { get; set; } = new(22, 0);

    // Nhận dạng chuỗi và tự parse theo InvariantCulture (dấu chấm),
    // tránh lệch dấu thập phân khi máy chủ chạy văn hóa vi-VN
    [RegularExpression(@"^-?\d{1,3}([.,]\d+)?$", ErrorMessage = "Vĩ độ không hợp lệ (vd: 10.7769)")]
    [Display(Name = "Vĩ độ")]
    public string? Latitude { get; set; }

    [RegularExpression(@"^-?\d{1,3}([.,]\d+)?$", ErrorMessage = "Kinh độ không hợp lệ (vd: 106.7009)")]
    [Display(Name = "Kinh độ")]
    public string? Longitude { get; set; }

    [Display(Name = "Đang mở cửa nhận đơn")]
    public bool IsOpen { get; set; } = true;

    [StringLength(500)]
    [Url(ErrorMessage = "Link ảnh không hợp lệ")]
    [Display(Name = "Link ảnh đại diện")]
    public string? ImageUrl { get; set; }

    [Display(Name = "Hoặc tải ảnh lên")]
    public IFormFile? ImageFile { get; set; }

    // Chỉ để hiển thị ảnh hiện tại khi sửa
    public string? CurrentImageUrl { get; set; }
}

public class CategoryInput
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên danh mục")]
    [StringLength(100, ErrorMessage = "Tên danh mục tối đa 100 ký tự")]
    [Display(Name = "Tên danh mục")]
    public string Name { get; set; } = string.Empty;

    [Range(0, 999, ErrorMessage = "Thứ tự từ 0 đến 999")]
    [Display(Name = "Thứ tự hiển thị")]
    public int DisplayOrder { get; set; }
}

public class MenuItemInput
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên món")]
    [StringLength(200, ErrorMessage = "Tên món tối đa 200 ký tự")]
    [Display(Name = "Tên món")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn danh mục")]
    [Display(Name = "Danh mục")]
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập giá")]
    [Range(1000, 100_000_000, ErrorMessage = "Giá từ 1.000 đ đến 100.000.000 đ")]
    [Display(Name = "Giá (đ)")]
    public decimal? Price { get; set; }

    [StringLength(1000, ErrorMessage = "Mô tả tối đa 1000 ký tự")]
    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    [StringLength(500)]
    [Url(ErrorMessage = "Link ảnh không hợp lệ")]
    [Display(Name = "Link ảnh")]
    public string? ImageUrl { get; set; }

    [Display(Name = "Hoặc tải ảnh lên")]
    public IFormFile? ImageFile { get; set; }

    [Display(Name = "Còn món")]
    public bool IsAvailable { get; set; } = true;

    public string? CurrentImageUrl { get; set; }
}


public class BulkMenuItemRowInput
{
    [Required(ErrorMessage = "Vui lòng nhập tên món")]
    [StringLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn danh mục")]
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập giá")]
    [Range(1000, 100_000_000, ErrorMessage = "Giá từ 1.000 đ đến 100.000.000 đ")]
    public decimal? Price { get; set; }

    [StringLength(1000)]
    public string? Description { get; set; }

    public bool IsAvailable { get; set; } = true;
}

public class BulkMenuItemInput
{
    public List<BulkMenuItemRowInput> Items { get; set; } = new() { new BulkMenuItemRowInput() };
}

public class CertificationInput
{
    [Required(ErrorMessage = "Vui lòng nhập số giấy phép kinh doanh")]
    [StringLength(100)]
    [Display(Name = "Số giấy phép kinh doanh")]
    public string BusinessLicenseNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập số chứng nhận ATTP")]
    [StringLength(100)]
    [Display(Name = "Số chứng nhận VSATTP")]
    public string FoodSafetyCertNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Chọn ngày cấp")]
    [DataType(DataType.Date)]
    [Display(Name = "Ngày cấp")]
    public DateTime IssuedDate { get; set; } = DateTime.Today;

    [Required(ErrorMessage = "Chọn ngày hết hạn")]
    [DataType(DataType.Date)]
    [Display(Name = "Ngày hết hạn")]
    public DateTime ExpiryDate { get; set; } = DateTime.Today.AddYears(1);

    [Display(Name = "Tài liệu chứng nhận (.jpg, .png, .webp, .pdf <= 5MB)")]
    public IFormFile? DocumentFile { get; set; }

    public string? CurrentDocumentUrl { get; set; }
}

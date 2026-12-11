namespace FoodOrder.Infrastructure;

// Lưu ảnh tải lên vào wwwroot/uploads/<folder>/ và trả về đường dẫn web (/uploads/...)
public static class ImageUploadHelper
{
    public const long MaxBytes = 2 * 1024 * 1024; // 2 MB
    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };

    // Trả về thông báo lỗi (tiếng Việt) nếu file không hợp lệ, null nếu hợp lệ
    public static string? Validate(IFormFile file)
    {
        if (file.Length == 0)
        {
            return "File ảnh rỗng.";
        }
        if (file.Length > MaxBytes)
        {
            return "Ảnh tối đa 2 MB.";
        }
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext) || !file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            return "Chỉ chấp nhận ảnh .jpg, .jpeg, .png, .webp, .gif.";
        }
        return null;
    }

    public static async Task<string> SaveAsync(IFormFile file, IWebHostEnvironment env, string folder)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var dir = Path.Combine(env.WebRootPath, "uploads", folder);
        Directory.CreateDirectory(dir);

        // Tên file ngẫu nhiên: không dùng tên gốc của người dùng
        var fileName = $"{Guid.NewGuid():N}{ext}";
        await using (var stream = new FileStream(Path.Combine(dir, fileName), FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }
        return $"/uploads/{folder}/{fileName}";
    }

    // Xóa ảnh cũ nếu là ảnh do hệ thống lưu (không xóa link ngoài)
    public static void DeleteIfLocal(string? url, IWebHostEnvironment env)
    {
        if (string.IsNullOrEmpty(url) || !url.StartsWith("/uploads/", StringComparison.Ordinal))
        {
            return;
        }
        var path = Path.GetFullPath(Path.Combine(env.WebRootPath, url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)));
        var root = Path.GetFullPath(Path.Combine(env.WebRootPath, "uploads"));
        if (path.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(path))
        {
            File.Delete(path);
        }
    }
}

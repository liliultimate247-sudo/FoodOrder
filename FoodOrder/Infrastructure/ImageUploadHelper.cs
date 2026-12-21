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

        // Kiểm tra magic bytes để chặn file giả mạo đuôi ảnh
        Span<byte> header = stackalloc byte[12];
        using var stream = file.OpenReadStream();
        var bytesRead = stream.Read(header);
        if (!IsValidImageHeader(header[..bytesRead], ext))
        {
            return "File tải lên không phải là ảnh hợp lệ.";
        }

        return null;
    }

    private static bool IsValidImageHeader(ReadOnlySpan<byte> header, string ext)
    {
        if (header.Length < 4) return false;
        return ext switch
        {
            ".jpg" or ".jpeg" => header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".png" => header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47,
            ".gif" => header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38,
            ".webp" => header.Length >= 12
                && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46
                && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
            _ => false
        };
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

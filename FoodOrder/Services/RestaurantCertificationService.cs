using FoodOrder.Common;
using FoodOrder.Infrastructure;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Repositories;
using Microsoft.AspNetCore.Hosting;

namespace FoodOrder.Services;

public class RestaurantCertificationService : IRestaurantCertificationService
{
    private const long MaxDocumentBytes = 5 * 1024 * 1024; // 5 MB
    private static readonly string[] AllowedDocumentExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".pdf" };

    private readonly IRestaurantCertificationRepository _repository;
    private readonly IWebHostEnvironment _env;

    public RestaurantCertificationService(
        IRestaurantCertificationRepository repository,
        IWebHostEnvironment env)
    {
        _repository = repository;
        _env = env;
    }

    public async Task<OperationResult<RestaurantCertification>> OwnerSubmitOrUpdateAsync(
        int restaurantId,
        string ownerId,
        SubmitCertificationRequest request)
    {
        var restaurant = await _repository.GetRestaurantByOwnerAsync(restaurantId, ownerId);
        if (restaurant == null)
        {
            return OperationResult<RestaurantCertification>.Fail("Không tìm thấy nhà hàng hoặc bạn không có quyền thao tác.", OperationErrorCode.Forbidden);
        }

        if (string.IsNullOrWhiteSpace(request.BusinessLicenseNumber) || string.IsNullOrWhiteSpace(request.FoodSafetyCertNumber))
        {
            return OperationResult<RestaurantCertification>.Fail("Vui lòng nhập đầy đủ số giấy phép kinh doanh và chứng nhận ATTP.", OperationErrorCode.Validation);
        }

        if (request.ExpiryDate <= request.IssuedDate)
        {
            return OperationResult<RestaurantCertification>.Fail("Ngày hết hạn phải sau ngày cấp.", OperationErrorCode.Validation);
        }

        string? uploadedDocUrl = null;
        if (request.DocumentFile != null)
        {
            if (request.DocumentFile.Length == 0)
            {
                return OperationResult<RestaurantCertification>.Fail("File chứng nhận rỗng.", OperationErrorCode.Validation);
            }
            if (request.DocumentFile.Length > MaxDocumentBytes)
            {
                return OperationResult<RestaurantCertification>.Fail("File chứng nhận tối đa 5 MB.", OperationErrorCode.Validation);
            }

            var ext = Path.GetExtension(request.DocumentFile.FileName).ToLowerInvariant();
            if (!AllowedDocumentExtensions.Contains(ext))
            {
                return OperationResult<RestaurantCertification>.Fail("Chỉ chấp nhận file .jpg, .png, .webp hoặc .pdf.", OperationErrorCode.Validation);
            }

            uploadedDocUrl = await ImageUploadHelper.SaveAsync(request.DocumentFile, _env, "certifications");
        }

        var existing = await _repository.GetLatestByRestaurantAsync(restaurantId);
        if (existing != null)
        {
            if (uploadedDocUrl != null)
            {
                ImageUploadHelper.DeleteIfLocal(existing.DocumentUrl, _env);
                existing.DocumentUrl = uploadedDocUrl;
            }

            existing.BusinessLicenseNumber = request.BusinessLicenseNumber.Trim();
            existing.FoodSafetyCertNumber = request.FoodSafetyCertNumber.Trim();
            existing.IssuedDate = request.IssuedDate;
            existing.ExpiryDate = request.ExpiryDate;
            existing.Status = VerificationStatus.Pending;
            existing.ReviewedByAdminId = null;
            existing.ReviewedAt = null;
            existing.AdminNote = null;

            await _repository.SaveChangesAsync();
            return OperationResult<RestaurantCertification>.Ok(existing);
        }

        var cert = new RestaurantCertification
        {
            RestaurantId = restaurantId,
            BusinessLicenseNumber = request.BusinessLicenseNumber.Trim(),
            FoodSafetyCertNumber = request.FoodSafetyCertNumber.Trim(),
            IssuedDate = request.IssuedDate,
            ExpiryDate = request.ExpiryDate,
            DocumentUrl = uploadedDocUrl,
            Status = VerificationStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        await _repository.AddAsync(cert);
        await _repository.SaveChangesAsync();
        return OperationResult<RestaurantCertification>.Ok(cert);
    }

    public async Task<OperationResult> AdminApproveAsync(int certificationId, string adminId, string? adminNote = null)
    {
        var cert = await _repository.GetByIdAsync(certificationId);
        if (cert == null)
        {
            return OperationResult.Fail("Không tìm thấy hồ sơ chứng nhận.", OperationErrorCode.NotFound);
        }

        cert.Status = VerificationStatus.Verified;
        cert.ReviewedByAdminId = adminId;
        cert.ReviewedAt = DateTime.UtcNow;
        cert.AdminNote = adminNote?.Trim();

        await _repository.SaveChangesAsync();
        return OperationResult.Ok();
    }

    public async Task<OperationResult> AdminRejectAsync(int certificationId, string adminId, string adminNote)
    {
        if (string.IsNullOrWhiteSpace(adminNote))
        {
            return OperationResult.Fail("Vui lòng nhập lý do từ chối chứng nhận.", OperationErrorCode.Validation);
        }

        var cert = await _repository.GetByIdAsync(certificationId);
        if (cert == null)
        {
            return OperationResult.Fail("Không tìm thấy hồ sơ chứng nhận.", OperationErrorCode.NotFound);
        }

        cert.Status = VerificationStatus.Rejected;
        cert.ReviewedByAdminId = adminId;
        cert.ReviewedAt = DateTime.UtcNow;
        cert.AdminNote = adminNote.Trim();

        await _repository.SaveChangesAsync();
        return OperationResult.Ok();
    }
}

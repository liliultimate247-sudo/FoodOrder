using FoodOrder.Common;
using FoodOrder.Models.Entities;
using Microsoft.AspNetCore.Http;

namespace FoodOrder.Services;

public record SubmitCertificationRequest(
    string BusinessLicenseNumber,
    string FoodSafetyCertNumber,
    DateTime IssuedDate,
    DateTime ExpiryDate,
    IFormFile? DocumentFile);

public interface IRestaurantCertificationService
{
    Task<OperationResult<RestaurantCertification>> OwnerSubmitOrUpdateAsync(int restaurantId, string ownerId, SubmitCertificationRequest request);
    Task<OperationResult> AdminApproveAsync(int certificationId, string adminId, string? adminNote = null);
    Task<OperationResult> AdminRejectAsync(int certificationId, string adminId, string adminNote);
}

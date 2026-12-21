using FoodOrder.Common;
using FoodOrder.Models.Entities;

namespace FoodOrder.Services;

public record CreateMenuItemRequest(int CategoryId, string Name, string? Description, decimal Price, string? ImageUrl, bool IsAvailable = true);
public record UpdateMenuItemRequest(int CategoryId, string Name, string? Description, decimal Price, string? ImageUrl, bool IsAvailable);

public interface IMenuItemApprovalService
{
    Task<OperationResult<List<MenuItem>>> OwnerCreateMenuItemsAsync(int restaurantId, string ownerId, IReadOnlyList<CreateMenuItemRequest> requests);
    Task<OperationResult<MenuItem>> OwnerUpdateMenuItemAsync(int menuItemId, string ownerId, UpdateMenuItemRequest request);
    Task<OperationResult> AdminApproveMenuItemAsync(int menuItemId, string adminId, string? adminEmail = null);
    Task<OperationResult> AdminRejectMenuItemAsync(int menuItemId, string adminId, string rejectionReason, string? adminEmail = null);
}

using FoodOrder.Common;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Repositories;

namespace FoodOrder.Services;

public class MenuItemApprovalService : IMenuItemApprovalService
{
    private readonly IMenuItemRepository _repository;

    public MenuItemApprovalService(IMenuItemRepository repository)
    {
        _repository = repository;
    }

    public async Task<OperationResult<List<MenuItem>>> OwnerCreateMenuItemsAsync(
        int restaurantId,
        string ownerId,
        IReadOnlyList<CreateMenuItemRequest> requests)
    {
        if (requests.Count == 0)
        {
            return OperationResult<List<MenuItem>>.Fail("Danh sách món ăn không được trống.", OperationErrorCode.Validation);
        }

        var restaurant = await _repository.GetRestaurantByOwnerAsync(restaurantId, ownerId);
        if (restaurant == null)
        {
            return OperationResult<List<MenuItem>>.Fail("Không tìm thấy nhà hàng hoặc bạn không có quyền thao tác.", OperationErrorCode.Forbidden);
        }

        var now = DateTime.UtcNow;
        var items = new List<MenuItem>(requests.Count);

        foreach (var req in requests)
        {
            if (string.IsNullOrWhiteSpace(req.Name) || req.Price < 0)
            {
                return OperationResult<List<MenuItem>>.Fail("Tên món không được trống và giá phải >= 0.", OperationErrorCode.Validation);
            }

            if (!await _repository.CategoryBelongsToRestaurantAsync(req.CategoryId, restaurantId))
            {
                return OperationResult<List<MenuItem>>.Fail("Danh mục không thuộc nhà hàng này.", OperationErrorCode.Validation);
            }

            items.Add(new MenuItem
            {
                RestaurantId = restaurantId,
                CategoryId = req.CategoryId,
                Name = req.Name.Trim(),
                Description = req.Description?.Trim(),
                Price = req.Price,
                ImageUrl = req.ImageUrl,
                IsAvailable = req.IsAvailable,
                ApprovalStatus = FoodApprovalStatus.Pending,
                SubmittedAt = now,
                CreatedAt = now
            });
        }

        await _repository.AddRangeAsync(items);
        await _repository.SaveChangesAsync();

        return OperationResult<List<MenuItem>>.Ok(items);
    }

    public async Task<OperationResult<MenuItem>> OwnerUpdateMenuItemAsync(
        int menuItemId,
        string ownerId,
        UpdateMenuItemRequest request)
    {
        var item = await _repository.GetByIdWithRestaurantAsync(menuItemId);
        if (item == null)
        {
            return OperationResult<MenuItem>.Fail("Không tìm thấy món ăn.", OperationErrorCode.NotFound);
        }

        if (!string.Equals(item.Restaurant.OwnerId, ownerId, StringComparison.Ordinal))
        {
            return OperationResult<MenuItem>.Fail("Bạn không có quyền chỉnh sửa món ăn của nhà hàng khác.", OperationErrorCode.Forbidden);
        }

        if (string.IsNullOrWhiteSpace(request.Name) || request.Price < 0)
        {
            return OperationResult<MenuItem>.Fail("Tên món không được trống và giá phải >= 0.", OperationErrorCode.Validation);
        }

        if (!await _repository.CategoryBelongsToRestaurantAsync(request.CategoryId, item.RestaurantId))
        {
            return OperationResult<MenuItem>.Fail("Danh mục không thuộc nhà hàng này.", OperationErrorCode.Validation);
        }

        item.CategoryId = request.CategoryId;
        item.Name = request.Name.Trim();
        item.Description = request.Description?.Trim();
        item.Price = request.Price;
        item.ImageUrl = request.ImageUrl ?? item.ImageUrl;
        item.IsAvailable = request.IsAvailable;

        // Nếu sửa món đã duyệt (hoặc bị từ chối), đưa về Pending để Admin duyệt lại
        if (item.ApprovalStatus != FoodApprovalStatus.Pending)
        {
            item.ApprovalStatus = FoodApprovalStatus.Pending;
            item.SubmittedAt = DateTime.UtcNow;
            item.RejectionReason = null;
            item.RejectedAt = null;
        }

        await _repository.SaveChangesAsync();
        return OperationResult<MenuItem>.Ok(item);
    }

    public async Task<OperationResult> AdminApproveMenuItemAsync(int menuItemId, string adminId, string? adminEmail = null)
    {
        var item = await _repository.GetByIdWithRestaurantAsync(menuItemId);
        if (item == null)
        {
            return OperationResult.Fail("Không tìm thấy món ăn.", OperationErrorCode.NotFound);
        }

        var now = DateTime.UtcNow;
        item.ApprovalStatus = FoodApprovalStatus.Approved;
        item.ApprovedBy = adminEmail ?? adminId;
        item.ApprovedAt = now;
        item.ReviewedByAdminId = adminId;
        item.ReviewedAt = now;
        item.RejectionReason = null;
        item.RejectedAt = null;

        await _repository.SaveChangesAsync();
        return OperationResult.Ok();
    }

    public async Task<OperationResult> AdminRejectMenuItemAsync(int menuItemId, string adminId, string rejectionReason, string? adminEmail = null)
    {
        if (string.IsNullOrWhiteSpace(rejectionReason))
        {
            return OperationResult.Fail("Vui lòng nhập lý do từ chối món ăn.", OperationErrorCode.Validation);
        }

        var item = await _repository.GetByIdWithRestaurantAsync(menuItemId);
        if (item == null)
        {
            return OperationResult.Fail("Không tìm thấy món ăn.", OperationErrorCode.NotFound);
        }

        var now = DateTime.UtcNow;
        item.ApprovalStatus = FoodApprovalStatus.Rejected;
        item.ApprovedBy = adminEmail ?? adminId;
        item.ReviewedByAdminId = adminId;
        item.ReviewedAt = now;
        item.RejectedAt = now;
        item.RejectionReason = rejectionReason.Trim();

        await _repository.SaveChangesAsync();
        return OperationResult.Ok();
    }
}

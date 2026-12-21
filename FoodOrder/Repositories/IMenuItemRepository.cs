using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;

namespace FoodOrder.Repositories;

public interface IMenuItemRepository
{
    Task<List<MenuItem>> GetPublicMenuItemsAsync(int? restaurantId = null);
    Task<List<MenuItem>> GetByRestaurantAsync(int restaurantId, FoodApprovalStatus? status = null);
    Task<List<MenuItem>> GetByApprovalStatusAsync(FoodApprovalStatus? status = null);
    Task<MenuItem?> GetByIdWithRestaurantAsync(int id);
    Task<Restaurant?> GetRestaurantByOwnerAsync(int restaurantId, string ownerId);
    Task<bool> CategoryBelongsToRestaurantAsync(int categoryId, int restaurantId);
    Task AddRangeAsync(IEnumerable<MenuItem> items);
    Task SaveChangesAsync();
}

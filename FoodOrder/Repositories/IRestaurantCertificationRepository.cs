using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;

namespace FoodOrder.Repositories;

public interface IRestaurantCertificationRepository
{
    Task<Restaurant?> GetRestaurantByOwnerAsync(int restaurantId, string ownerId);
    Task<RestaurantCertification?> GetLatestByRestaurantAsync(int restaurantId);
    Task<RestaurantCertification?> GetByIdAsync(int id);
    Task<List<RestaurantCertification>> GetByStatusAsync(VerificationStatus? status = null);
    Task AddAsync(RestaurantCertification certification);
    Task SaveChangesAsync();
}

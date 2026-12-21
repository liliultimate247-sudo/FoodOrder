using FoodOrder.Data;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Repositories;

public class RestaurantCertificationRepository : IRestaurantCertificationRepository
{
    private readonly ApplicationDbContext _context;

    public RestaurantCertificationRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<Restaurant?> GetRestaurantByOwnerAsync(int restaurantId, string ownerId) =>
        _context.Restaurants
            .FirstOrDefaultAsync(r => r.Id == restaurantId && r.OwnerId == ownerId);

    public Task<RestaurantCertification?> GetLatestByRestaurantAsync(int restaurantId) =>
        _context.RestaurantCertifications
            .Include(rc => rc.Restaurant)
            .Where(rc => rc.RestaurantId == restaurantId)
            .OrderByDescending(rc => rc.CreatedAt)
            .FirstOrDefaultAsync();

    public Task<RestaurantCertification?> GetByIdAsync(int id) =>
        _context.RestaurantCertifications
            .Include(rc => rc.Restaurant)
            .FirstOrDefaultAsync(rc => rc.Id == id);

    public async Task<List<RestaurantCertification>> GetByStatusAsync(VerificationStatus? status = null)
    {
        var query = _context.RestaurantCertifications
            .AsNoTracking()
            .Include(rc => rc.Restaurant)
                .ThenInclude(r => r.Owner)
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(rc => rc.Status == status.Value);
        }

        return await query
            .OrderBy(rc => rc.Status)
            .ThenByDescending(rc => rc.CreatedAt)
            .ToListAsync();
    }

    public async Task AddAsync(RestaurantCertification certification) =>
        await _context.RestaurantCertifications.AddAsync(certification);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}

using FoodOrder.Data;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Repositories;

public class MenuItemRepository : IMenuItemRepository
{
    private readonly ApplicationDbContext _context;

    public MenuItemRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<MenuItem>> GetPublicMenuItemsAsync(int? restaurantId = null)
    {
        var query = _context.MenuItems
            .AsNoTracking()
            .Include(m => m.Restaurant)
            .Include(m => m.Category)
            .Where(m => !m.IsDeleted
                && m.ApprovalStatus == FoodApprovalStatus.Approved
                && m.Restaurant.Status == RestaurantStatus.Approved
                && m.Restaurant.IsOpen);

        if (restaurantId.HasValue)
        {
            query = query.Where(m => m.RestaurantId == restaurantId.Value);
        }

        return await query
            .OrderBy(m => m.Category.DisplayOrder)
            .ThenBy(m => m.Name)
            .ToListAsync();
    }

    public async Task<List<MenuItem>> GetByRestaurantAsync(int restaurantId, FoodApprovalStatus? status = null)
    {
        var query = _context.MenuItems
            .AsNoTracking()
            .Include(m => m.Category)
            .Where(m => m.RestaurantId == restaurantId && !m.IsDeleted);

        if (status.HasValue)
        {
            query = query.Where(m => m.ApprovalStatus == status.Value);
        }

        return await query
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync();
    }

    public async Task<List<MenuItem>> GetByApprovalStatusAsync(FoodApprovalStatus? status = null)
    {
        var query = _context.MenuItems
            .AsNoTracking()
            .Include(m => m.Restaurant)
            .Include(m => m.Category)
            .Where(m => !m.IsDeleted);

        if (status.HasValue)
        {
            query = query.Where(m => m.ApprovalStatus == status.Value);
        }

        return await query
            .OrderBy(m => m.ApprovalStatus)
            .ThenByDescending(m => m.SubmittedAt ?? m.CreatedAt)
            .ToListAsync();
    }

    public Task<MenuItem?> GetByIdWithRestaurantAsync(int id) =>
        _context.MenuItems
            .Include(m => m.Restaurant)
            .FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted);

    public Task<Restaurant?> GetRestaurantByOwnerAsync(int restaurantId, string ownerId) =>
        _context.Restaurants
            .FirstOrDefaultAsync(r => r.Id == restaurantId && r.OwnerId == ownerId);

    public Task<bool> CategoryBelongsToRestaurantAsync(int categoryId, int restaurantId) =>
        _context.Categories
            .AnyAsync(c => c.Id == categoryId && c.RestaurantId == restaurantId);

    public async Task AddRangeAsync(IEnumerable<MenuItem> items) =>
        await _context.MenuItems.AddRangeAsync(items);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}

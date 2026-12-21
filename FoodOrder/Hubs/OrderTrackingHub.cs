using System.Security.Claims;
using FoodOrder.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Hubs;

[Authorize]
public class OrderTrackingHub : Hub
{
    private readonly ApplicationDbContext _context;

    public OrderTrackingHub(ApplicationDbContext context)
    {
        _context = context;
    }

    public override async Task OnConnectedAsync()
    {
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user-{userId}");
        }
        if (Context.User?.IsInRole("Driver") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, "drivers-online");
        }
        await base.OnConnectedAsync();
    }

    public async Task JoinOrderGroup(int orderId)
    {
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId) || orderId <= 0) return;

        var isAdmin = Context.User?.IsInRole("Admin") == true;
        if (!isAdmin)
        {
            var allowed = await _context.Orders.AsNoTracking()
                .AnyAsync(o => o.Id == orderId && (
                    o.CustomerId == userId
                    || o.Restaurant.OwnerId == userId
                    || (o.Driver != null && o.Driver.UserId == userId)));
            if (!allowed) return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, $"order-{orderId}");
    }

    public async Task UpdateDriverLocation(int orderId, double lat, double lng)
    {
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId) || orderId <= 0) return;
        if (Math.Abs(lat) > 90 || Math.Abs(lng) > 180) return;

        var driver = await _context.DriverProfiles
            .FirstOrDefaultAsync(d => d.UserId == userId && d.IsApproved);
        if (driver == null) return;

        var ownsOrder = await _context.Orders.AsNoTracking()
            .AnyAsync(o => o.Id == orderId && o.DriverId == driver.Id);
        if (!ownsOrder) return;

        driver.CurrentLatitude = lat;
        driver.CurrentLongitude = lng;
        driver.LastLocationUpdate = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        await Clients.Group($"order-{orderId}").SendAsync("DriverLocationUpdated", new
        {
            orderId,
            lat,
            lng,
            updatedAt = driver.LastLocationUpdate.Value.ToLocalTime().ToString("HH:mm:ss")
        });
    }
}

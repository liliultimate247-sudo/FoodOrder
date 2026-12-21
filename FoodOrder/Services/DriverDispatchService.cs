using FoodOrder.Data;
using FoodOrder.Hubs;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace FoodOrder.Services;

public record DispatchOfferResult(bool Offered, string? DriverName, double DistanceKm);

public interface IDriverDispatchService
{
    Task<DispatchOfferResult> OfferToNearestDriverAsync(int orderId, int? declinedDriverId = null);
}

public class DriverDispatchService : IDriverDispatchService
{
    private const int MaxActiveDeliveries = 3;
    private readonly ApplicationDbContext _context;
    private readonly IHubContext<OrderTrackingHub> _hub;
    private readonly IMemoryCache _cache;

    public DriverDispatchService(ApplicationDbContext context, IHubContext<OrderTrackingHub> hub, IMemoryCache cache)
    {
        _context = context;
        _hub = hub;
        _cache = cache;
    }

    public async Task<DispatchOfferResult> OfferToNearestDriverAsync(int orderId, int? declinedDriverId = null)
    {
        var order = await _context.Orders.AsNoTracking()
            .Include(o => o.Restaurant)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order == null
            || order.DriverId != null
            || (order.Status != OrderStatus.Accepted && order.Status != OrderStatus.Preparing)
            || (order.PaymentMethod == PaymentMethod.OnlineSandbox && order.PaymentStatus != PaymentStatus.Paid))
        {
            return new DispatchOfferResult(false, null, 0);
        }

        var cacheKey = $"dispatch:declined:{orderId}";
        var declinedSet = _cache.Get<HashSet<int>>(cacheKey) ?? new HashSet<int>();
        if (declinedDriverId.HasValue)
        {
            declinedSet.Add(declinedDriverId.Value);
            _cache.Set(cacheKey, declinedSet, TimeSpan.FromMinutes(30));
        }

        var activeCounts = await _context.Orders.AsNoTracking()
            .Where(o => o.DriverId != null && o.Status != OrderStatus.Delivered && o.Status != OrderStatus.Cancelled)
            .GroupBy(o => o.DriverId!.Value)
            .Select(g => new { DriverId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.DriverId, x => x.Count);

        var candidates = await _context.DriverProfiles.AsNoTracking()
            .Include(d => d.User)
            .Where(d => d.IsApproved && d.IsAvailable && d.User.IsActive)
            .ToListAsync();

        var restLat = order.Restaurant.Latitude != 0 ? order.Restaurant.Latitude : 10.7769;
        var restLng = order.Restaurant.Longitude != 0 ? order.Restaurant.Longitude : 106.7009;

        var best = candidates
            .Where(d => !declinedSet.Contains(d.Id))
            .Where(d => !activeCounts.TryGetValue(d.Id, out var c) || c < MaxActiveDeliveries)
            .Select(d =>
            {
                var dLat = d.CurrentLatitude ?? 10.7769 + (d.Id % 5) * 0.003;
                var dLng = d.CurrentLongitude ?? 106.7009 + (d.Id % 5) * 0.003;
                var km = DeliveryFeeCalculator.CalculateDistanceKm(dLat, dLng, restLat, restLng);
                return new { Driver = d, DistanceKm = km };
            })
            .OrderBy(x => x.DistanceKm)
            .FirstOrDefault();

        if (best == null)
        {
            return new DispatchOfferResult(false, null, 0);
        }

        var note = new Notification
        {
            UserId = best.Driver.UserId,
            Title = $"Đơn mới gần bạn ({best.DistanceKm:0.0} km)",
            Message = $"Đơn #{order.OrderCode} tại {order.Restaurant.Name} — phí giao +{order.DeliveryFee:N0} đ. Hãy nhận trong 30 giây!"
        };
        _context.Notifications.Add(note);
        await _context.SaveChangesAsync();

        await _hub.Clients.Group($"user-{best.Driver.UserId}").SendAsync("ReceiveDispatchOffer", new
        {
            orderId = order.Id,
            orderCode = order.OrderCode,
            restaurantName = order.Restaurant.Name,
            restaurantAddress = order.Restaurant.Address,
            deliveryAddress = order.DeliveryAddress,
            deliveryFee = order.DeliveryFee,
            totalAmount = order.TotalAmount,
            distanceKm = best.DistanceKm,
            countdownSeconds = 30
        });

        await _hub.Clients.Group($"user-{best.Driver.UserId}").SendAsync("NotificationReceived", new
        {
            id = note.Id,
            title = note.Title,
            message = note.Message,
            createdAt = note.CreatedAt.ToLocalTime().ToString("HH:mm dd/MM")
        });

        return new DispatchOfferResult(true, best.Driver.User.FullName, best.DistanceKm);
    }
}

using FoodOrder.Data;
using FoodOrder.Hubs;
using FoodOrder.Infrastructure;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Models.ViewModels;
using FoodOrder.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Controllers
{
    // Đơn hàng của Khách: lịch sử, trạng thái hiện tại, hủy đơn khi quán chưa nhận
    [Authorize(Roles = "Customer")]
    public class CustomerOrderController : Controller
    {
        private const int PageSize = 10;

        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IHubContext<OrderTrackingHub> _hubContext;
        private readonly IEmailNotificationService _emailService;

        public CustomerOrderController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IHubContext<OrderTrackingHub> hubContext,
            IEmailNotificationService emailService)
        {
            _context = context;
            _userManager = userManager;
            _hubContext = hubContext;
            _emailService = emailService;
        }

        // GET /CustomerOrder?filter=active|delivering|delivered|cancelled&page=2
        [HttpGet]
        public async Task<IActionResult> Index(string? filter, int page = 1)
        {
            if (page < 1)
            {
                page = 1;
            }

            var customerId = _userManager.GetUserId(User);
            var baseQuery = _context.Orders
                .AsNoTracking()
                .Where(o => o.CustomerId == customerId);

            var allCount = await baseQuery.CountAsync();
            var processingCount = await baseQuery.CountAsync(o =>
                o.Status == OrderStatus.Placed
                || o.Status == OrderStatus.Accepted
                || o.Status == OrderStatus.Preparing);
            var deliveringCount = await baseQuery.CountAsync(o => o.Status == OrderStatus.Delivering);
            var deliveredCount = await baseQuery.CountAsync(o => o.Status == OrderStatus.Delivered);
            var cancelledCount = await baseQuery.CountAsync(o => o.Status == OrderStatus.Cancelled);

            var query = baseQuery
                .Include(o => o.Restaurant)
                .Include(o => o.Driver)
                    .ThenInclude(d => d!.User)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.MenuItem)
                .Include(o => o.Reviews)
                .AsQueryable();

            query = filter switch
            {
                "active" => query.Where(o =>
                    o.Status == OrderStatus.Placed
                    || o.Status == OrderStatus.Accepted
                    || o.Status == OrderStatus.Preparing),
                "delivering" => query.Where(o => o.Status == OrderStatus.Delivering),
                "delivered" => query.Where(o => o.Status == OrderStatus.Delivered),
                "cancelled" => query.Where(o => o.Status == OrderStatus.Cancelled),
                _ => query
            };
            if (filter is not ("active" or "delivering" or "delivered" or "cancelled"))
            {
                filter = null;
            }

            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }

            var orders = await query
                .OrderByDescending(o => o.CreatedAt)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .AsSplitQuery()
                .ToListAsync();

            return View(new CustomerOrderListViewModel
            {
                Filter = filter,
                Orders = orders,
                AllCount = allCount,
                ProcessingCount = processingCount,
                DeliveringCount = deliveringCount,
                DeliveredCount = deliveredCount,
                CancelledCount = cancelledCount,
                Page = page,
                PageSize = PageSize,
                TotalPages = totalPages
            });
        }

        // GET /CustomerOrder/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var customerId = _userManager.GetUserId(User);
            var order = await _context.Orders
                .AsNoTracking()
                .Include(o => o.Restaurant)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.MenuItem)
                .Include(o => o.Driver)
                    .ThenInclude(d => d!.User)
                .Include(o => o.Reviews)
                .AsSplitQuery()
                .FirstOrDefaultAsync(o => o.Id == id && o.CustomerId == customerId);

            // Đơn của người khác cũng trả về 404 để không lộ thông tin
            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }

        // POST /CustomerOrder/Cancel/5 -> chỉ hủy được khi quán chưa nhận đơn (Placed)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var customerId = _userManager.GetUserId(User);
            var order = await _context.Orders
                .AsNoTracking()
                .Include(o => o.Restaurant)
                .FirstOrDefaultAsync(o => o.Id == id && o.CustomerId == customerId);

            if (order == null)
            {
                return NotFound();
            }

            if (order.Status != OrderStatus.Placed)
            {
                TempData["Error"] = $"Không thể hủy đơn đang ở trạng thái \"{order.Status.GetDisplayName()}\". Chỉ hủy được khi quán chưa nhận đơn.";
                return RedirectToAction(nameof(Details), new { id });
            }

            // Cập nhật có điều kiện Status == Placed ngay trong câu lệnh UPDATE:
            // nếu quán vừa nhận đơn cùng lúc thì không có dòng nào bị đổi.
            var affected = await _context.Orders
                .Where(o => o.Id == id && o.CustomerId == customerId && o.Status == OrderStatus.Placed)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(o => o.Status, OrderStatus.Cancelled)
                    .SetProperty(o => o.PaymentStatus,
                        o => o.PaymentStatus == PaymentStatus.Paid ? PaymentStatus.Refunded : o.PaymentStatus)
                    .SetProperty(o => o.UpdatedAt, DateTime.UtcNow));

            if (affected == 0)
            {
                TempData["Error"] = "Quán vừa nhận đơn nên không thể hủy nữa.";
                return RedirectToAction(nameof(Details), new { id });
            }

            _context.Notifications.Add(new Notification
            {
                UserId = order.Restaurant.OwnerId,
                Title = "Đơn hàng đã bị hủy",
                Message = $"Khách hàng đã hủy đơn {order.OrderCode}."
            });
            await _context.SaveChangesAsync();

            await _hubContext.Clients.Group($"user-{order.Restaurant.OwnerId}")
                .SendAsync("NotificationReceived", new
                {
                    title = "Đơn hàng đã bị hủy",
                    message = $"Khách hàng đã hủy đơn {order.OrderCode}."
                });
            await _hubContext.Clients.Group($"order-{order.Id}")
                .SendAsync("OrderStatusChanged", new
                {
                    orderId = order.Id,
                    status = OrderStatus.Cancelled.ToString(),
                    statusLabel = OrderStatus.Cancelled.GetDisplayName()
                });

            var user = await _userManager.GetUserAsync(User);
            if (!string.IsNullOrWhiteSpace(user?.Email))
            {
                await _emailService.SendOrderStatusEmailAsync(
                    user.Email,
                    user.FullName ?? user.Email,
                    order.OrderCode,
                    order.Restaurant.Name,
                    OrderStatus.Cancelled,
                    order.TotalAmount,
                    $"Bạn đã hủy thành công đơn hàng {order.OrderCode}.");
            }

            TempData["Message"] = order.PaymentStatus == PaymentStatus.Paid
                ? $"Đã hủy đơn {order.OrderCode}. Số tiền {order.TotalAmount:N0} đ sẽ được hoàn lại (giả lập)."
                : $"Đã hủy đơn {order.OrderCode}.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // POST /CustomerOrder/Review/5 -> chỉ cho phép đánh giá khi đơn đã giao (Delivered)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Review(int id, int rating, string? comment)
        {
            var customerId = _userManager.GetUserId(User)!;
            var order = await _context.Orders
                .Include(o => o.Restaurant)
                .FirstOrDefaultAsync(o => o.Id == id && o.CustomerId == customerId);

            if (order == null)
            {
                return NotFound();
            }

            if (order.Status != OrderStatus.Delivered)
            {
                TempData["Error"] = "Chỉ có thể đánh giá quán sau khi đơn hàng đã giao thành công.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (rating < 1 || rating > 5)
            {
                TempData["Error"] = "Số sao đánh giá phải từ 1 đến 5.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (await _context.Reviews.AnyAsync(r => r.OrderId == id && r.RestaurantId != null))
            {
                TempData["Error"] = "Bạn đã đánh giá nhà hàng cho đơn hàng này rồi.";
                return RedirectToAction(nameof(Details), new { id });
            }

            _context.Reviews.Add(new Review
            {
                OrderId = order.Id,
                CustomerId = customerId,
                RestaurantId = order.RestaurantId,
                Rating = rating,
                Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
                CreatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            var stats = await _context.Reviews
                .Where(r => r.RestaurantId == order.RestaurantId)
                .GroupBy(r => r.RestaurantId)
                .Select(g => new { Count = g.Count(), Avg = g.Average(r => (double)r.Rating) })
                .FirstOrDefaultAsync();

            if (stats != null)
            {
                order.Restaurant.TotalReviews = stats.Count;
                order.Restaurant.AverageRating = Math.Round(stats.Avg, 1);
                await _context.SaveChangesAsync();
            }

            TempData["Message"] = "Cảm ơn bạn đã gửi đánh giá cho nhà hàng!";
            return RedirectToAction(nameof(Details), new { id });
        }

        // POST /CustomerOrder/ReviewDriver/5 -> chỉ cho phép đánh giá tài xế khi đơn đã giao (Delivered)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReviewDriver(int id, int driverRating, string? driverComment)
        {
            var customerId = _userManager.GetUserId(User)!;
            var order = await _context.Orders
                .Include(o => o.Driver)
                .FirstOrDefaultAsync(o => o.Id == id && o.CustomerId == customerId);

            if (order == null)
            {
                return NotFound();
            }

            if (order.Status != OrderStatus.Delivered)
            {
                TempData["Error"] = "Chỉ có thể đánh giá tài xế sau khi đơn hàng đã giao thành công.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (order.DriverId == null || order.Driver == null)
            {
                TempData["Error"] = "Đơn hàng này không có thông tin tài xế để đánh giá.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (driverRating < 1 || driverRating > 5)
            {
                TempData["Error"] = "Số sao đánh giá tài xế phải từ 1 đến 5.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (await _context.Reviews.AnyAsync(r => r.OrderId == id && r.DriverId != null))
            {
                TempData["Error"] = "Bạn đã đánh giá tài xế cho đơn hàng này rồi.";
                return RedirectToAction(nameof(Details), new { id });
            }

            _context.Reviews.Add(new Review
            {
                OrderId = order.Id,
                CustomerId = customerId,
                DriverId = order.DriverId,
                Rating = driverRating,
                Comment = string.IsNullOrWhiteSpace(driverComment) ? null : driverComment.Trim(),
                CreatedAt = DateTime.UtcNow
            });

            _context.Notifications.Add(new Notification
            {
                UserId = order.Driver.UserId,
                Title = "Bạn nhận được đánh giá mới",
                Message = $"Khách hàng đã đánh giá {driverRating}★ cho đơn {order.OrderCode}."
            });

            await _context.SaveChangesAsync();

            TempData["Message"] = "Cảm ơn bạn đã gửi đánh giá cho tài xế!";
            return RedirectToAction(nameof(Details), new { id });
        }
    }
}

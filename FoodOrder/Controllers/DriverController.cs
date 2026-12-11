using FoodOrder.Data;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace FoodOrder.Controllers
{
    [Authorize(Roles = "Driver")]
    public class DriverController : Controller
    {
        private const int HistoryPageSize = 10;

        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<DriverController> _logger;

        public DriverController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, ILogger<DriverController> logger)
        {
            _context = context;
            _userManager = userManager;
            _logger = logger;
        }

        // Đơn có thể nhận: quán đã nhận/đang chuẩn bị và chưa có tài xế.
        // Placed, Delivering, Delivered, Cancelled đều bị loại bởi điều kiện Status.
        private static readonly Expression<Func<Order, bool>> IsAvailable = o =>
            o.DriverId == null &&
            (o.Status == OrderStatus.Accepted || o.Status == OrderStatus.Preparing);

        private static readonly Expression<Func<Order, DriverOrderCardViewModel>> ToCard = o => new DriverOrderCardViewModel
        {
            Id = o.Id,
            OrderCode = o.OrderCode,
            RestaurantName = o.Restaurant.Name,
            RestaurantAddress = o.Restaurant.Address,
            RestaurantPhone = o.Restaurant.Phone,
            CustomerName = o.Customer.FullName,
            CustomerPhone = o.Customer.PhoneNumber,
            DeliveryAddress = o.DeliveryAddress,
            Note = o.Note,
            TotalAmount = o.TotalAmount,
            PaymentMethod = o.PaymentMethod,
            Status = o.Status,
            DriverId = o.DriverId,
            CreatedAt = o.CreatedAt,
            DriverAssignedAt = o.DriverAssignedAt,
            DeliveredAt = o.DeliveredAt
        };

        // Lấy DriverProfile.Id của tài khoản đang đăng nhập (từ cookie Identity, không từ input).
        // Chỉ tài xế đã được Admin duyệt và tài khoản còn hoạt động mới hợp lệ.
        private async Task<int?> GetCurrentDriverIdAsync()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return null;

            return await _context.DriverProfiles
                .AsNoTracking()
                .Where(d => d.UserId == userId && d.IsApproved && d.User.IsActive)
                .Select(d => (int?)d.Id)
                .FirstOrDefaultAsync();
        }

        private IActionResult NotApproved() => View("NotApproved");

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var driverId = await GetCurrentDriverIdAsync();
            if (driverId == null) return NotApproved();

            var mine = _context.Orders.AsNoTracking().Where(o => o.DriverId == driverId);
            var available = _context.Orders.AsNoTracking().Where(IsAvailable);

            var vm = new DriverDashboardViewModel
            {
                DriverName = await _context.Users.Where(u => u.Id == _userManager.GetUserId(User))
                    .Select(u => u.FullName).FirstOrDefaultAsync() ?? string.Empty,
                DeliveredCount = await mine.CountAsync(o => o.Status == OrderStatus.Delivered),
                DeliveringCount = await mine.CountAsync(o => o.Status == OrderStatus.Delivering),
                AvailableCount = await available.CountAsync(),
                AvailableOrders = await available.OrderBy(o => o.CreatedAt).Take(5).Select(ToCard).ToListAsync(),
                MyOrders = await mine
                    .Where(o => o.Status != OrderStatus.Delivered && o.Status != OrderStatus.Cancelled)
                    .OrderBy(o => o.DriverAssignedAt).Select(ToCard).ToListAsync()
            };
            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> AvailableOrders()
        {
            if (await GetCurrentDriverIdAsync() == null) return NotApproved();

            var orders = await _context.Orders.AsNoTracking()
                .Where(IsAvailable)
                .OrderBy(o => o.CreatedAt)
                .Select(ToCard)
                .ToListAsync();
            return View(orders);
        }

        [HttpGet]
        public async Task<IActionResult> MyDeliveries()
        {
            var driverId = await GetCurrentDriverIdAsync();
            if (driverId == null) return NotApproved();

            var orders = await _context.Orders.AsNoTracking()
                .Where(o => o.DriverId == driverId &&
                            o.Status != OrderStatus.Delivered && o.Status != OrderStatus.Cancelled)
                .OrderBy(o => o.DriverAssignedAt)
                .Select(ToCard)
                .ToListAsync();
            return View(orders);
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var driverId = await GetCurrentDriverIdAsync();
            if (driverId == null) return NotApproved();

            // Chỉ xem được đơn của mình hoặc đơn đang chờ nhận.
            var order = await _context.Orders.AsNoTracking()
                .Where(o => o.Id == id && (o.DriverId == driverId ||
                    (o.DriverId == null && (o.Status == OrderStatus.Accepted || o.Status == OrderStatus.Preparing))))
                .Select(o => new DriverOrderDetailsViewModel
                {
                    SubTotal = o.SubTotal,
                    DeliveryFee = o.DeliveryFee,
                    DiscountAmount = o.DiscountAmount,
                    Items = o.OrderItems.Select(i => new DriverOrderItemViewModel
                    {
                        Name = i.MenuItem.Name,
                        Quantity = i.Quantity,
                        UnitPrice = i.UnitPrice,
                        Note = i.Note
                    }).ToList()
                })
                .FirstOrDefaultAsync();
            if (order == null) return NotFound();

            order.Order = await _context.Orders.AsNoTracking().Where(o => o.Id == id).Select(ToCard).FirstAsync();
            order.IsMine = order.Order.DriverId == driverId;
            return View(order);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AcceptOrder(int id)
        {
            var driverId = await GetCurrentDriverIdAsync();
            if (driverId == null) return NotApproved();
            if (!ModelState.IsValid || id <= 0) return BadRequest();

            try
            {
                var now = DateTime.UtcNow;
                // UPDATE ... WHERE Id=@id AND DriverId IS NULL AND Status IN (Accepted, Preparing)
                // Một câu lệnh nguyên tử: khi 2 tài xế bấm cùng lúc, SQL Server khóa dòng,
                // tài xế thứ 2 sẽ thấy DriverId đã khác NULL và không cập nhật được dòng nào.
                var affected = await _context.Orders
                    .Where(o => o.Id == id)
                    .Where(IsAvailable)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(o => o.DriverId, driverId)
                        .SetProperty(o => o.DriverAssignedAt, now)
                        .SetProperty(o => o.UpdatedAt, now));

                if (affected == 1)
                {
                    TempData["Success"] = "Nhận đơn thành công. Đơn đã được chuyển vào danh sách đang phụ trách.";
                    return RedirectToAction(nameof(MyDeliveries));
                }

                TempData["Error"] = await ExplainFailureAsync(id, driverId.Value, "nhận");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AcceptOrder failed for order {OrderId}", id);
                TempData["Error"] = "Có lỗi xảy ra khi nhận đơn. Vui lòng thử lại.";
            }
            return RedirectToAction(nameof(AvailableOrders));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> StartDelivery(int id) =>
            ChangeStatusAsync(id, OrderStatus.Preparing, OrderStatus.Delivering,
                "Đã bắt đầu giao hàng.");

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> CompleteDelivery(int id) =>
            ChangeStatusAsync(id, OrderStatus.Delivering, OrderStatus.Delivered,
                "Hoàn thành đơn hàng. Cảm ơn bạn!");

        // Chuyển trạng thái nguyên tử: chỉ khi đơn thuộc tài xế hiện tại và đang ở đúng trạng thái trước đó.
        private async Task<IActionResult> ChangeStatusAsync(int id, OrderStatus from, OrderStatus to, string successMessage)
        {
            var driverId = await GetCurrentDriverIdAsync();
            if (driverId == null) return NotApproved();
            if (!ModelState.IsValid || id <= 0) return BadRequest();

            try
            {
                var now = DateTime.UtcNow;
                var query = _context.Orders.Where(o => o.Id == id && o.DriverId == driverId && o.Status == from);
                var affected = to == OrderStatus.Delivered
                    ? await query.ExecuteUpdateAsync(s => s
                        .SetProperty(o => o.Status, to)
                        .SetProperty(o => o.DeliveredAt, now)
                        .SetProperty(o => o.UpdatedAt, now))
                    : await query.ExecuteUpdateAsync(s => s
                        .SetProperty(o => o.Status, to)
                        .SetProperty(o => o.UpdatedAt, now));

                if (affected == 1)
                {
                    TempData["Success"] = successMessage;
                    return to == OrderStatus.Delivered
                        ? RedirectToAction(nameof(History))
                        : RedirectToAction(nameof(Details), new { id });
                }

                TempData["Error"] = await ExplainFailureAsync(id, driverId.Value, "cập nhật");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Change status {From}->{To} failed for order {OrderId}", from, to, id);
                TempData["Error"] = "Có lỗi xảy ra khi cập nhật trạng thái. Vui lòng thử lại.";
            }
            return RedirectToAction(nameof(MyDeliveries));
        }

        private async Task<string> ExplainFailureAsync(int id, int driverId, string action)
        {
            var o = await _context.Orders.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new { x.Status, x.DriverId })
                .FirstOrDefaultAsync();

            if (o == null) return "Đơn hàng không tồn tại.";
            if (o.DriverId != null && o.DriverId != driverId) return "Đơn hàng đã có tài xế khác phụ trách.";
            return o.Status switch
            {
                OrderStatus.Cancelled => "Đơn hàng đã bị hủy.",
                OrderStatus.Delivered => "Đơn hàng đã được giao.",
                OrderStatus.Placed => "Nhà hàng chưa xác nhận đơn hàng.",
                OrderStatus.Accepted when o.DriverId == driverId => "Nhà hàng chưa chuẩn bị món, chưa thể bắt đầu giao.",
                _ => $"Không thể {action} đơn ở trạng thái \"{OrderStatusDisplay.Label(o.Status)}\"."
            };
        }

        [HttpGet]
        public async Task<IActionResult> History(string? searchCode, DateTime? fromDate, DateTime? toDate, int page = 1)
        {
            var driverId = await GetCurrentDriverIdAsync();
            if (driverId == null) return NotApproved();
            if (page < 1) page = 1;

            var query = _context.Orders.AsNoTracking()
                .Where(o => o.DriverId == driverId && o.Status == OrderStatus.Delivered);

            var code = searchCode?.Trim();
            if (!string.IsNullOrEmpty(code))
                query = query.Where(o => o.OrderCode.Contains(code));

            // Ngày người dùng chọn là giờ địa phương; dữ liệu lưu UTC.
            if (fromDate.HasValue)
            {
                var fromUtc = DateTime.SpecifyKind(fromDate.Value.Date, DateTimeKind.Local).ToUniversalTime();
                query = query.Where(o => o.DeliveredAt >= fromUtc);
            }
            if (toDate.HasValue)
            {
                var toUtc = DateTime.SpecifyKind(toDate.Value.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime();
                query = query.Where(o => o.DeliveredAt < toUtc);
            }

            var total = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(total / (double)HistoryPageSize);
            if (totalPages > 0 && page > totalPages) page = totalPages;

            var vm = new DriverHistoryViewModel
            {
                SearchCode = code,
                FromDate = fromDate,
                ToDate = toDate,
                TotalCount = total,
                Page = page,
                PageSize = HistoryPageSize,
                TotalPages = totalPages,
                Orders = await query.OrderByDescending(o => o.DeliveredAt)
                    .Skip((page - 1) * HistoryPageSize).Take(HistoryPageSize)
                    .Select(ToCard).ToListAsync()
            };
            return View(vm);
        }
    }
}

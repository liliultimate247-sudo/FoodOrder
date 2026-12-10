using FoodOrder.Data;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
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

        public CustomerOrderController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET /CustomerOrder?filter=active&page=2
        [HttpGet]
        public async Task<IActionResult> Index(string? filter, int page = 1)
        {
            if (page < 1)
            {
                page = 1;
            }

            var customerId = _userManager.GetUserId(User);
            var query = _context.Orders
                .AsNoTracking()
                .Include(o => o.Restaurant)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.MenuItem)
                .Where(o => o.CustomerId == customerId);

            query = filter switch
            {
                "active" => query.Where(o => o.Status != OrderStatus.Delivered && o.Status != OrderStatus.Cancelled),
                "delivered" => query.Where(o => o.Status == OrderStatus.Delivered),
                "cancelled" => query.Where(o => o.Status == OrderStatus.Cancelled),
                _ => query
            };
            if (filter is not ("active" or "delivered" or "cancelled"))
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

            TempData["Message"] = order.PaymentStatus == PaymentStatus.Paid
                ? $"Đã hủy đơn {order.OrderCode}. Số tiền {order.TotalAmount:N0} đ sẽ được hoàn lại (giả lập)."
                : $"Đã hủy đơn {order.OrderCode}.";
            return RedirectToAction(nameof(Details), new { id });
        }
    }
}

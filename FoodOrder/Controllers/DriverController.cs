using FoodOrder.Data;
using FoodOrder.Hubs;
using FoodOrder.Models.Cart;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Models.ViewModels;
using FoodOrder.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace FoodOrder.Controllers
{
    [Authorize(Roles = "Driver")]
    public class DriverController : Controller
    {
        private const int HistoryPageSize = 10;
        private const int MaxActiveDeliveries = 3;

        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<DriverController> _logger;
        private readonly IHubContext<OrderTrackingHub> _hub;
        private readonly IDriverDispatchService _dispatchService;
        private readonly IEmailNotificationService _emailService;

        public DriverController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            ILogger<DriverController> logger,
            IHubContext<OrderTrackingHub> hub,
            IDriverDispatchService dispatchService,
            IEmailNotificationService emailService)
        {
            _context = context;
            _userManager = userManager;
            _logger = logger;
            _hub = hub;
            _dispatchService = dispatchService;
            _emailService = emailService;
        }

        private sealed record CurrentDriverInfo(
            int Id,
            string UserId,
            string FullName,
            string VehicleType,
            string LicensePlate,
            bool IsAvailable,
            decimal WalletBalance);

        // Đơn có thể nhận: quán đã nhận/đang chuẩn bị, chưa có tài xế,
        // và là đơn COD hoặc đơn online đã thanh toán thành công.
        private static readonly Expression<Func<Order, bool>> IsAvailableOrder = o =>
            o.DriverId == null &&
            (o.Status == OrderStatus.Accepted || o.Status == OrderStatus.Preparing) &&
            (o.PaymentMethod == PaymentMethod.CashOnDelivery || o.PaymentStatus == PaymentStatus.Paid);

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
            DeliveryFee = o.DeliveryFee,
            TotalAmount = o.TotalAmount,
            PaymentMethod = o.PaymentMethod,
            PaymentStatus = o.PaymentStatus,
            Status = o.Status,
            DriverId = o.DriverId,
            CreatedAt = o.CreatedAt,
            DriverAssignedAt = o.DriverAssignedAt,
            DeliveredAt = o.DeliveredAt
        };

        // Lấy thông tin tài xế đang đăng nhập từ Identity cookie.
        // Chỉ tài xế đã được Admin duyệt và tài khoản còn hoạt động mới được vào kênh giao hàng.
        private async Task<CurrentDriverInfo?> GetCurrentDriverAsync()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return null;

            return await _context.DriverProfiles
                .AsNoTracking()
                .Where(d => d.UserId == userId && d.IsApproved && d.User.IsActive)
                .Select(d => new CurrentDriverInfo(
                    d.Id,
                    d.UserId,
                    d.User.FullName,
                    d.VehicleType,
                    d.LicensePlate,
                    d.IsAvailable,
                    d.WalletBalance))
                .FirstOrDefaultAsync();
        }

        private void SetDriverNavContext(CurrentDriverInfo driver)
        {
            ViewData["DriverIsAvailable"] = driver.IsAvailable;
            ViewData["DriverWalletBalance"] = driver.WalletBalance;
            ViewData["DriverApproved"] = true;
        }

        private async Task<IActionResult> NotApprovedAsync()
        {
            var userId = _userManager.GetUserId(User);
            var user = string.IsNullOrEmpty(userId)
                ? null
                : await _context.Users.AsNoTracking()
                    .Where(u => u.Id == userId)
                    .Select(u => new { u.IsActive })
                    .FirstOrDefaultAsync();
            var profile = string.IsNullOrEmpty(userId)
                ? null
                : await _context.DriverProfiles.AsNoTracking()
                    .Where(d => d.UserId == userId)
                    .Select(d => new { d.IsApproved, d.VehicleType, d.LicensePlate })
                    .FirstOrDefaultAsync();

            ViewData["IsAccountActive"] = user?.IsActive ?? false;
            ViewData["HasProfile"] = profile != null;
            ViewData["IsProfileApproved"] = profile?.IsApproved ?? false;
            ViewData["VehicleInfo"] = profile != null ? $"{profile.VehicleType} · {profile.LicensePlate}" : null;
            return View("NotApproved");
        }

        private IActionResult RedirectBack(string? returnUrl, string fallbackAction, object? routeValues = null)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }
            return RedirectToAction(fallbackAction, routeValues);
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var driver = await GetCurrentDriverAsync();
            if (driver == null) return await NotApprovedAsync();
            SetDriverNavContext(driver);

            var mine = _context.Orders.AsNoTracking().Where(o => o.DriverId == driver.Id);
            var available = _context.Orders.AsNoTracking().Where(IsAvailableOrder);

            var todayStartUtc = DateTime.SpecifyKind(DateTime.Today, DateTimeKind.Local).ToUniversalTime();
            var daysSinceMonday = ((int)DateTime.Today.DayOfWeek + 6) % 7;
            var weekStartUtc = DateTime.SpecifyKind(DateTime.Today.AddDays(-daysSinceMonday), DateTimeKind.Local).ToUniversalTime();

            var delivered = mine.Where(o => o.Status == OrderStatus.Delivered);
            var ratingStats = await _context.Reviews.AsNoTracking()
                .Where(r => r.DriverId == driver.Id)
                .GroupBy(r => r.DriverId)
                .Select(g => new { Count = g.Count(), Avg = g.Average(r => (double)r.Rating) })
                .FirstOrDefaultAsync();

            var myActiveOrders = await mine
                .Where(o => o.Status != OrderStatus.Delivered && o.Status != OrderStatus.Cancelled)
                .OrderBy(o => o.DriverAssignedAt)
                .Select(ToCard)
                .ToListAsync();

            var vm = new DriverDashboardViewModel
            {
                DriverName = driver.FullName,
                VehicleType = driver.VehicleType,
                LicensePlate = driver.LicensePlate,
                IsAvailable = driver.IsAvailable,
                WalletBalance = driver.WalletBalance,
                TodayEarnings = await delivered.Where(o => o.DeliveredAt >= todayStartUtc).SumAsync(o => (decimal?)o.DeliveryFee) ?? 0m,
                WeekEarnings = await delivered.Where(o => o.DeliveredAt >= weekStartUtc).SumAsync(o => (decimal?)o.DeliveryFee) ?? 0m,
                TotalEarnings = await delivered.SumAsync(o => (decimal?)o.DeliveryFee) ?? 0m,
                DeliveredCount = await delivered.CountAsync(),
                DeliveringCount = myActiveOrders.Count(o => o.Status == OrderStatus.Delivering),
                ActiveOrderCount = myActiveOrders.Count,
                MaxActiveDeliveries = MaxActiveDeliveries,
                AvailableCount = await available.CountAsync(),
                AverageRating = ratingStats != null ? Math.Round(ratingStats.Avg, 1) : 0,
                ReviewCount = ratingStats?.Count ?? 0,
                AvailableOrders = await available.OrderBy(o => o.CreatedAt).Take(5).Select(ToCard).ToListAsync(),
                MyOrders = myActiveOrders
            };
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleAvailability(string? returnUrl)
        {
            var driver = await GetCurrentDriverAsync();
            if (driver == null) return await NotApprovedAsync();

            var newStatus = !driver.IsAvailable;
            await _context.DriverProfiles
                .Where(d => d.Id == driver.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.IsAvailable, newStatus));

            TempData["Success"] = newStatus
                ? "Bạn đã bật trạng thái Trực tuyến và sẵn sàng nhận đơn."
                : "Bạn đã chuyển sang Ngoại tuyến. Bạn vẫn có thể hoàn tất các đơn đang phụ trách.";
            return RedirectBack(returnUrl, nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var user = await _context.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.IsActive })
                .FirstOrDefaultAsync();
            if (user == null || !user.IsActive) return await NotApprovedAsync();

            var profile = await _context.DriverProfiles.AsNoTracking()
                .FirstOrDefaultAsync(d => d.UserId == userId);

            var vm = new DriverProfileViewModel
            {
                HasProfile = profile != null,
                VehicleType = profile?.VehicleType ?? "Xe máy",
                LicensePlate = profile?.LicensePlate ?? string.Empty,
                IsApproved = profile?.IsApproved ?? false,
                IsAvailable = profile?.IsAvailable ?? false,
                WalletBalance = profile?.WalletBalance ?? 0m
            };

            if (profile != null)
            {
                if (profile.IsApproved)
                {
                    ViewData["DriverIsAvailable"] = profile.IsAvailable;
                    ViewData["DriverWalletBalance"] = profile.WalletBalance;
                    ViewData["DriverApproved"] = true;
                }

                vm.DeliveredCount = await _context.Orders.AsNoTracking()
                    .CountAsync(o => o.DriverId == profile.Id && o.Status == OrderStatus.Delivered);

                var reviewQuery = _context.Reviews.AsNoTracking()
                    .Where(r => r.DriverId == profile.Id);

                vm.ReviewCount = await reviewQuery.CountAsync();
                if (vm.ReviewCount > 0)
                {
                    vm.AverageRating = Math.Round(await reviewQuery.AverageAsync(r => (double)r.Rating), 1);
                    vm.RecentReviews = await reviewQuery
                        .OrderByDescending(r => r.CreatedAt)
                        .Take(10)
                        .Select(r => new DriverReviewItemViewModel
                        {
                            OrderCode = r.Order.OrderCode,
                            CustomerName = r.Customer.FullName,
                            Rating = r.Rating,
                            Comment = r.Comment,
                            CreatedAt = r.CreatedAt
                        })
                        .ToListAsync();
                }
            }

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(DriverProfileViewModel model)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var user = await _context.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.IsActive })
                .FirstOrDefaultAsync();
            if (user == null || !user.IsActive) return await NotApprovedAsync();

            var profile = await _context.DriverProfiles.FirstOrDefaultAsync(d => d.UserId == userId);

            if (!ModelState.IsValid)
            {
                model.HasProfile = profile != null;
                model.IsApproved = profile?.IsApproved ?? false;
                model.IsAvailable = profile?.IsAvailable ?? false;
                model.WalletBalance = profile?.WalletBalance ?? 0m;
                if (profile?.IsApproved == true)
                {
                    ViewData["DriverIsAvailable"] = profile.IsAvailable;
                    ViewData["DriverWalletBalance"] = profile.WalletBalance;
                    ViewData["DriverApproved"] = true;
                }
                return View(model);
            }

            if (profile == null)
            {
                profile = new DriverProfile
                {
                    UserId = userId,
                    VehicleType = model.VehicleType.Trim(),
                    LicensePlate = model.LicensePlate.Trim().ToUpperInvariant(),
                    IsApproved = false,
                    IsAvailable = false,
                    WalletBalance = 0m
                };
                _context.DriverProfiles.Add(profile);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Đã tạo hồ sơ tài xế thành công. Vui lòng chờ quản trị viên phê duyệt để bắt đầu nhận đơn.";
            }
            else
            {
                profile.VehicleType = model.VehicleType.Trim();
                profile.LicensePlate = model.LicensePlate.Trim().ToUpperInvariant();
                await _context.SaveChangesAsync();

                TempData["Success"] = "Đã cập nhật thông tin phương tiện thành công.";
            }

            return RedirectToAction(nameof(Profile));
        }

        [HttpGet]
        public async Task<IActionResult> AvailableOrders()
        {
            var driver = await GetCurrentDriverAsync();
            if (driver == null) return await NotApprovedAsync();
            SetDriverNavContext(driver);

            ViewData["ActiveOrderCount"] = await _context.Orders.AsNoTracking()
                .CountAsync(o => o.DriverId == driver.Id && o.Status != OrderStatus.Delivered && o.Status != OrderStatus.Cancelled);
            ViewData["MaxActiveDeliveries"] = MaxActiveDeliveries;

            var orders = await _context.Orders.AsNoTracking()
                .Where(IsAvailableOrder)
                .OrderBy(o => o.CreatedAt)
                .Select(ToCard)
                .ToListAsync();
            return View(orders);
        }

        [HttpGet]
        public async Task<IActionResult> MyDeliveries()
        {
            var driver = await GetCurrentDriverAsync();
            if (driver == null) return await NotApprovedAsync();
            SetDriverNavContext(driver);

            var orders = await _context.Orders.AsNoTracking()
                .Where(o => o.DriverId == driver.Id &&
                            o.Status != OrderStatus.Delivered && o.Status != OrderStatus.Cancelled)
                .OrderBy(o => o.DriverAssignedAt)
                .Select(ToCard)
                .ToListAsync();
            return View(orders);
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var driver = await GetCurrentDriverAsync();
            if (driver == null) return await NotApprovedAsync();
            SetDriverNavContext(driver);

            // Chỉ xem được đơn của mình hoặc đơn đang chờ nhận hợp lệ.
            var raw = await _context.Orders.AsNoTracking()
                .Where(o => o.Id == id && (o.DriverId == driver.Id ||
                    (o.DriverId == null &&
                     (o.Status == OrderStatus.Accepted || o.Status == OrderStatus.Preparing) &&
                     (o.PaymentMethod == PaymentMethod.CashOnDelivery || o.PaymentStatus == PaymentStatus.Paid))))
                .Select(o => new
                {
                    Card = new DriverOrderCardViewModel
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
                        DeliveryFee = o.DeliveryFee,
                        TotalAmount = o.TotalAmount,
                        PaymentMethod = o.PaymentMethod,
                        PaymentStatus = o.PaymentStatus,
                        Status = o.Status,
                        DriverId = o.DriverId,
                        CreatedAt = o.CreatedAt,
                        DriverAssignedAt = o.DriverAssignedAt,
                        DeliveredAt = o.DeliveredAt
                    },
                    o.SubTotal,
                    o.DeliveryFee,
                    o.DiscountAmount,
                    RestLat = o.Restaurant.Latitude,
                    RestLng = o.Restaurant.Longitude,
                    o.DeliveryLatitude,
                    o.DeliveryLongitude,
                    DriverLat = o.Driver != null ? o.Driver.CurrentLatitude : null,
                    DriverLng = o.Driver != null ? o.Driver.CurrentLongitude : null,
                    Items = o.OrderItems.Select(i => new
                    {
                        i.MenuItem.Name,
                        i.Quantity,
                        i.UnitPrice,
                        i.Note,
                        i.SelectedOptionsJson
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            if (raw == null) return NotFound();

            var vm = new DriverOrderDetailsViewModel
            {
                Order = raw.Card,
                SubTotal = raw.SubTotal,
                DeliveryFee = raw.DeliveryFee,
                DiscountAmount = raw.DiscountAmount,
                IsMine = raw.Card.DriverId == driver.Id,
                DriverIsAvailable = driver.IsAvailable,
                RestaurantLatitude = raw.RestLat != 0 ? raw.RestLat : 10.7769,
                RestaurantLongitude = raw.RestLng != 0 ? raw.RestLng : 106.7009,
                DeliveryLatitude = raw.DeliveryLatitude != 0 ? raw.DeliveryLatitude : 10.7825,
                DeliveryLongitude = raw.DeliveryLongitude != 0 ? raw.DeliveryLongitude : 106.6958,
                DriverLatitude = raw.DriverLat,
                DriverLongitude = raw.DriverLng,
                Items = raw.Items.Select(i => new DriverOrderItemViewModel
                {
                    Name = i.Name,
                    Quantity = i.Quantity,
                    UnitPrice = i.UnitPrice,
                    Note = i.Note,
                    Options = CartItemOption.FromJson(i.SelectedOptionsJson).Select(opt => opt.Name).ToList()
                }).ToList()
            };
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AcceptOrder(int id)
        {
            var driver = await GetCurrentDriverAsync();
            if (driver == null) return await NotApprovedAsync();
            if (!ModelState.IsValid || id <= 0) return BadRequest();

            if (!driver.IsAvailable)
            {
                TempData["Error"] = "Bạn đang ở chế độ Ngoại tuyến. Hãy bật Trực tuyến để nhận đơn mới.";
                return RedirectToAction(nameof(AvailableOrders));
            }

            var activeCount = await _context.Orders.AsNoTracking()
                .CountAsync(o => o.DriverId == driver.Id && o.Status != OrderStatus.Delivered && o.Status != OrderStatus.Cancelled);
            if (activeCount >= MaxActiveDeliveries)
            {
                TempData["Error"] = $"Bạn chỉ có thể phụ trách tối đa {MaxActiveDeliveries} đơn cùng lúc. Vui lòng hoàn thành đơn hiện tại trước khi nhận thêm.";
                return RedirectToAction(nameof(MyDeliveries));
            }

            try
            {
                var now = DateTime.UtcNow;
                // UPDATE nguyên tử chống 2 tài xế bấm nhận cùng lúc.
                var affected = await _context.Orders
                    .Where(o => o.Id == id)
                    .Where(IsAvailableOrder)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(o => o.DriverId, driver.Id)
                        .SetProperty(o => o.DriverAssignedAt, now)
                        .SetProperty(o => o.UpdatedAt, now));

                if (affected == 1)
                {
                    var orderInfo = await _context.Orders.AsNoTracking()
                        .Where(o => o.Id == id)
                        .Select(o => new { o.OrderCode, o.CustomerId, OwnerId = o.Restaurant.OwnerId })
                        .FirstOrDefaultAsync();
                    if (orderInfo != null)
                    {
                        _context.Notifications.AddRange(
                            new Notification
                            {
                                UserId = orderInfo.CustomerId,
                                Title = "Tài xế đã nhận đơn",
                                Message = $"Tài xế {driver.FullName} ({driver.LicensePlate}) đã nhận giao đơn {orderInfo.OrderCode} của bạn."
                            },
                            new Notification
                            {
                                UserId = orderInfo.OwnerId,
                                Title = "Tài xế đã nhận giao đơn",
                                Message = $"Tài xế {driver.FullName} ({driver.LicensePlate}) đã nhận đơn {orderInfo.OrderCode}."
                            });
                        await _context.SaveChangesAsync();
                    }

                    TempData["Success"] = "Nhận đơn thành công. Đơn đã được chuyển vào danh sách đang phụ trách.";
                    return RedirectToAction(nameof(MyDeliveries));
                }

                TempData["Error"] = await ExplainFailureAsync(id, driver.Id, "nhận");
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
        public async Task<IActionResult> DeclineDispatch(int id)
        {
            var driver = await GetCurrentDriverAsync();
            if (driver == null) return await NotApprovedAsync();

            var next = await _dispatchService.OfferToNearestDriverAsync(id, declinedDriverId: driver.Id);
            TempData["Success"] = next.Offered
                ? $"Đã từ chối lời mời nhận đơn. Hệ thống đã chuyển điều phối sang tài xế gần kế tiếp."
                : "Đã từ chối lời mời nhận đơn. Đơn được đưa về danh sách chờ nhận.";
            return RedirectToAction(nameof(AvailableOrders));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReleaseOrder(int id)
        {
            var driver = await GetCurrentDriverAsync();
            if (driver == null) return await NotApprovedAsync();
            if (!ModelState.IsValid || id <= 0) return BadRequest();

            try
            {
                var orderInfo = await _context.Orders.AsNoTracking()
                    .Where(o => o.Id == id && o.DriverId == driver.Id)
                    .Select(o => new { o.OrderCode, OwnerId = o.Restaurant.OwnerId })
                    .FirstOrDefaultAsync();

                var now = DateTime.UtcNow;
                // Chỉ được hủy nhận đơn trước khi bắt đầu giao (Accepted hoặc Preparing).
                var affected = await _context.Orders
                    .Where(o => o.Id == id && o.DriverId == driver.Id &&
                                (o.Status == OrderStatus.Accepted || o.Status == OrderStatus.Preparing))
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(o => o.DriverId, (int?)null)
                        .SetProperty(o => o.DriverAssignedAt, (DateTime?)null)
                        .SetProperty(o => o.UpdatedAt, now));

                if (affected == 1)
                {
                    if (orderInfo != null)
                    {
                        _context.Notifications.Add(new Notification
                        {
                            UserId = orderInfo.OwnerId,
                            Title = "Tài xế đã hủy nhận đơn",
                            Message = $"Tài xế {driver.FullName} đã nhả đơn {orderInfo.OrderCode}. Đơn đang chờ tài xế khác nhận."
                        });
                        await _context.SaveChangesAsync();
                    }

                    TempData["Success"] = "Đã nhả đơn thành công. Đơn đã quay lại danh sách chờ tài xế khác nhận.";
                    return RedirectToAction(nameof(AvailableOrders));
                }

                TempData["Error"] = await ExplainFailureAsync(id, driver.Id, "hủy nhận");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ReleaseOrder failed for order {OrderId}", id);
                TempData["Error"] = "Có lỗi xảy ra khi hủy nhận đơn. Vui lòng thử lại.";
            }
            return RedirectToAction(nameof(MyDeliveries));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartDelivery(int id)
        {
            var driver = await GetCurrentDriverAsync();
            if (driver == null) return await NotApprovedAsync();
            if (!ModelState.IsValid || id <= 0) return BadRequest();

            try
            {
                var now = DateTime.UtcNow;
                var affected = await _context.Orders
                    .Where(o => o.Id == id && o.DriverId == driver.Id && o.Status == OrderStatus.Preparing)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(o => o.Status, OrderStatus.Delivering)
                        .SetProperty(o => o.UpdatedAt, now));

                if (affected == 1)
                {
                    var orderInfo = await _context.Orders.AsNoTracking()
                        .Where(o => o.Id == id)
                        .Select(o => new
                        {
                            o.OrderCode,
                            o.CustomerId,
                            CustomerEmail = o.Customer.Email,
                            CustomerName = o.Customer.FullName,
                            RestaurantName = o.Restaurant.Name,
                            o.TotalAmount,
                            OwnerId = o.Restaurant.OwnerId
                        })
                        .FirstOrDefaultAsync();
                    if (orderInfo != null)
                    {
                        var custNote = new Notification
                        {
                            UserId = orderInfo.CustomerId,
                            Title = "Đơn hàng đang được giao",
                            Message = $"Tài xế {driver.FullName} đã lấy hàng và đang giao đơn {orderInfo.OrderCode} đến bạn."
                        };
                        _context.Notifications.AddRange(
                            custNote,
                            new Notification
                            {
                                UserId = orderInfo.OwnerId,
                                Title = "Tài xế đã lấy hàng",
                                Message = $"Tài xế {driver.FullName} đã lấy món và bắt đầu giao đơn {orderInfo.OrderCode}."
                            });
                        await _context.SaveChangesAsync();

                        await _hub.Clients.Group($"order-{id}").SendAsync("OrderStatusChanged", new { orderId = id, orderCode = orderInfo.OrderCode, status = "Delivering", statusLabel = OrderStatus.Delivering.GetDisplayName() });
                        await _hub.Clients.Group($"user-{orderInfo.CustomerId}").SendAsync("NotificationReceived", new { title = custNote.Title, message = custNote.Message, createdAt = DateTime.Now.ToString("HH:mm dd/MM") });
                        await _emailService.SendOrderStatusEmailAsync(orderInfo.CustomerEmail, orderInfo.CustomerName, orderInfo.OrderCode, orderInfo.RestaurantName, OrderStatus.Delivering, orderInfo.TotalAmount, $"Tài xế {driver.FullName} ({driver.LicensePlate}) đang trên đường giao món tới bạn.");
                    }

                    TempData["Success"] = "Đã bắt đầu giao hàng.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                TempData["Error"] = await ExplainFailureAsync(id, driver.Id, "bắt đầu giao");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "StartDelivery failed for order {OrderId}", id);
                TempData["Error"] = "Có lỗi xảy ra khi cập nhật trạng thái. Vui lòng thử lại.";
            }
            return RedirectToAction(nameof(MyDeliveries));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CompleteDelivery(int id)
        {
            var driver = await GetCurrentDriverAsync();
            if (driver == null) return await NotApprovedAsync();
            if (!ModelState.IsValid || id <= 0) return BadRequest();

            try
            {
                var now = DateTime.UtcNow;
                await using var tx = await _context.Database.BeginTransactionAsync();

                var affected = await _context.Orders
                    .Where(o => o.Id == id && o.DriverId == driver.Id && o.Status == OrderStatus.Delivering)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(o => o.Status, OrderStatus.Delivered)
                        .SetProperty(o => o.DeliveredAt, now)
                        .SetProperty(o => o.UpdatedAt, now)
                        .SetProperty(o => o.PaymentStatus,
                            o => o.PaymentMethod == PaymentMethod.CashOnDelivery ? PaymentStatus.Paid : o.PaymentStatus));

                if (affected == 1)
                {
                    var orderInfo = await _context.Orders.AsNoTracking()
                        .Where(o => o.Id == id)
                        .Select(o => new
                        {
                            o.OrderCode,
                            o.DeliveryFee,
                            o.PaymentMethod,
                            o.TotalAmount,
                            o.CustomerId,
                            CustomerEmail = o.Customer.Email,
                            CustomerName = o.Customer.FullName,
                            RestaurantName = o.Restaurant.Name,
                            OwnerId = o.Restaurant.OwnerId
                        })
                        .FirstAsync();

                    // Cộng phí giao hàng vào ví thu nhập của tài xế trong cùng transaction.
                    await _context.DriverProfiles
                        .Where(d => d.Id == driver.Id)
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(d => d.WalletBalance, d => d.WalletBalance + orderInfo.DeliveryFee));

                    var deliveredNote = new Notification
                    {
                        UserId = orderInfo.CustomerId,
                        Title = "Đơn hàng đã giao thành công",
                        Message = $"Đơn {orderInfo.OrderCode} đã được giao thành công. Bạn có thể đánh giá nhà hàng và tài xế ngay bây giờ!"
                    };
                    _context.Notifications.AddRange(
                        deliveredNote,
                        new Notification
                        {
                            UserId = orderInfo.OwnerId,
                            Title = "Đơn hàng đã hoàn tất",
                            Message = $"Tài xế {driver.FullName} đã giao thành công đơn {orderInfo.OrderCode}."
                        });
                    await _context.SaveChangesAsync();
                    await tx.CommitAsync();

                    await _hub.Clients.Group($"order-{id}").SendAsync("OrderStatusChanged", new { orderId = id, orderCode = orderInfo.OrderCode, status = "Delivered", statusLabel = OrderStatus.Delivered.GetDisplayName() });
                    await _hub.Clients.Group($"user-{orderInfo.CustomerId}").SendAsync("NotificationReceived", new { title = deliveredNote.Title, message = deliveredNote.Message, createdAt = DateTime.Now.ToString("HH:mm dd/MM") });
                    await _emailService.SendOrderStatusEmailAsync(orderInfo.CustomerEmail, orderInfo.CustomerName, orderInfo.OrderCode, orderInfo.RestaurantName, OrderStatus.Delivered, orderInfo.TotalAmount, "Chúc bạn ngon miệng! Bạn có thể vào trang chi tiết đơn để đánh giá nhà hàng và tài xế.");

                    var codText = orderInfo.PaymentMethod == PaymentMethod.CashOnDelivery
                        ? $" Đã xác nhận thu tiền COD {orderInfo.TotalAmount:N0} đ."
                        : string.Empty;
                    TempData["Success"] = $"Hoàn thành đơn {orderInfo.OrderCode}! Ví tài xế được cộng +{orderInfo.DeliveryFee:N0} đ.{codText}";
                    return RedirectToAction(nameof(History));
                }

                await tx.RollbackAsync();
                TempData["Error"] = await ExplainFailureAsync(id, driver.Id, "hoàn thành");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "CompleteDelivery failed for order {OrderId}", id);
                TempData["Error"] = "Có lỗi xảy ra khi hoàn thành đơn hàng. Vui lòng thử lại.";
            }
            return RedirectToAction(nameof(MyDeliveries));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> FailDelivery(int id, string? reason)
        {
            var driver = await GetCurrentDriverAsync();
            if (driver == null) return await NotApprovedAsync();
            if (!ModelState.IsValid || id <= 0) return BadRequest();

            var cleanReason = reason?.Trim();
            if (string.IsNullOrWhiteSpace(cleanReason))
            {
                TempData["Error"] = "Vui lòng nhập hoặc chọn lý do giao hàng thất bại.";
                return RedirectToAction(nameof(Details), new { id });
            }
            if (cleanReason.Length > 200)
            {
                cleanReason = cleanReason[..200];
            }

            try
            {
                var orderInfo = await _context.Orders.AsNoTracking()
                    .Where(o => o.Id == id && o.DriverId == driver.Id)
                    .Select(o => new
                    {
                        o.OrderCode,
                        o.Note,
                        o.PaymentStatus,
                        o.CustomerId,
                        OwnerId = o.Restaurant.OwnerId
                    })
                    .FirstOrDefaultAsync();

                if (orderInfo == null)
                {
                    TempData["Error"] = await ExplainFailureAsync(id, driver.Id, "báo giao thất bại");
                    return RedirectToAction(nameof(MyDeliveries));
                }

                var failureTag = $"[Giao thất bại: {cleanReason}]";
                var updatedNote = string.IsNullOrWhiteSpace(orderInfo.Note)
                    ? failureTag
                    : $"{orderInfo.Note} | {failureTag}";
                if (updatedNote.Length > 500)
                {
                    updatedNote = updatedNote[..500];
                }

                var now = DateTime.UtcNow;
                var affected = await _context.Orders
                    .Where(o => o.Id == id && o.DriverId == driver.Id && o.Status == OrderStatus.Delivering)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(o => o.Status, OrderStatus.Cancelled)
                        .SetProperty(o => o.Note, updatedNote)
                        .SetProperty(o => o.PaymentStatus,
                            o => o.PaymentStatus == PaymentStatus.Paid ? PaymentStatus.Refunded : o.PaymentStatus)
                        .SetProperty(o => o.UpdatedAt, now));

                if (affected == 1)
                {
                    _context.Notifications.AddRange(
                        new Notification
                        {
                            UserId = orderInfo.CustomerId,
                            Title = "Giao hàng không thành công",
                            Message = $"Đơn {orderInfo.OrderCode} đã bị hủy do giao không thành công. Lý do: {cleanReason}."
                        },
                        new Notification
                        {
                            UserId = orderInfo.OwnerId,
                            Title = "Đơn giao không thành công",
                            Message = $"Tài xế {driver.FullName} báo giao thất bại đơn {orderInfo.OrderCode}. Lý do: {cleanReason}."
                        });
                    await _context.SaveChangesAsync();

                    TempData["Success"] = $"Đã ghi nhận giao thất bại cho đơn {orderInfo.OrderCode}.";
                    return RedirectToAction(nameof(MyDeliveries));
                }

                TempData["Error"] = await ExplainFailureAsync(id, driver.Id, "báo giao thất bại");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "FailDelivery failed for order {OrderId}", id);
                TempData["Error"] = "Có lỗi xảy ra khi báo giao thất bại. Vui lòng thử lại.";
            }
            return RedirectToAction(nameof(MyDeliveries));
        }

        private async Task<string> ExplainFailureAsync(int id, int driverId, string action)
        {
            var o = await _context.Orders.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new { x.Status, x.DriverId, x.PaymentMethod, x.PaymentStatus })
                .FirstOrDefaultAsync();

            if (o == null) return "Đơn hàng không tồn tại.";
            if (o.DriverId != null && o.DriverId != driverId) return "Đơn hàng đã có tài xế khác phụ trách.";
            if (o.DriverId == null && o.PaymentMethod == PaymentMethod.OnlineSandbox && o.PaymentStatus != PaymentStatus.Paid)
                return "Đơn thanh toán online chưa được thanh toán thành công nên chưa thể nhận giao.";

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
            var driver = await GetCurrentDriverAsync();
            if (driver == null) return await NotApprovedAsync();
            SetDriverNavContext(driver);
            if (page < 1) page = 1;

            var query = _context.Orders.AsNoTracking()
                .Where(o => o.DriverId == driver.Id && o.Status == OrderStatus.Delivered);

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
            var totalEarnings = await query.SumAsync(o => (decimal?)o.DeliveryFee) ?? 0m;
            var totalPages = (int)Math.Ceiling(total / (double)HistoryPageSize);
            if (totalPages > 0 && page > totalPages) page = totalPages;

            var vm = new DriverHistoryViewModel
            {
                SearchCode = code,
                FromDate = fromDate,
                ToDate = toDate,
                TotalCount = total,
                TotalEarnings = totalEarnings,
                WalletBalance = driver.WalletBalance,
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

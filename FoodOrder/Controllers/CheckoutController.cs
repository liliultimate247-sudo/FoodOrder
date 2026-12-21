using System.Collections.Concurrent;
using FoodOrder.Data;
using FoodOrder.Hubs;
using FoodOrder.Infrastructure;
using FoodOrder.Models.Cart;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using FoodOrder.Models.Inputs;
using FoodOrder.Models.ViewModels;
using FoodOrder.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace FoodOrder.Controllers
{
    // Chỉ Khách hàng đã đăng nhập mới được đặt hàng
    [Authorize(Roles = "Customer")]
    public class CheckoutController : Controller
    {
        private const string IdempotencySessionKey = "CheckoutIdempotencyKey";
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> IdempotencyLocks = new();

        private readonly ApplicationDbContext _context;
        private readonly ICartService _cartService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IMemoryCache _cache;
        private readonly IHubContext<OrderTrackingHub> _hubContext;
        private readonly IEmailNotificationService _emailService;

        public CheckoutController(
            ApplicationDbContext context,
            ICartService cartService,
            UserManager<ApplicationUser> userManager,
            IMemoryCache cache,
            IHubContext<OrderTrackingHub> hubContext,
            IEmailNotificationService emailService)
        {
            _context = context;
            _cartService = cartService;
            _userManager = userManager;
            _cache = cache;
            _hubContext = hubContext;
            _emailService = emailService;
        }

        // GET /Checkout -> form nhập địa chỉ, ghi chú, chọn phương thức thanh toán, mã giảm giá & phí ship theo km
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var cart = _cartService.GetCart();
            var warnings = await _cartService.RefreshAsync(cart);
            if (cart.IsEmpty)
            {
                TempData["Error"] = warnings.FirstOrDefault() ?? "Giỏ hàng đang trống, hãy chọn món trước khi thanh toán.";
                return RedirectToAction("Index", "Cart");
            }

            var user = await _userManager.GetUserAsync(User);
            var input = new CheckoutInput
            {
                DeliveryAddress = user?.Address,
                DeliveryLatitude = user?.Latitude is double uLat && Math.Abs(uLat) > 0.0001 ? uLat : null,
                DeliveryLongitude = user?.Longitude is double uLng && Math.Abs(uLng) > 0.0001 ? uLng : null,
                PaymentMethod = PaymentMethod.CashOnDelivery
            };

            var key = Guid.NewGuid().ToString("N");
            HttpContext.Session.SetString(IdempotencySessionKey, key);
            ViewData["IdempotencyKey"] = key;
            return View(await BuildViewModelAsync(input, cart, warnings));
        }

        // GET /Checkout/EstimateDeliveryFee?lat=10.77&lng=106.70
        [HttpGet]
        public async Task<IActionResult> EstimateDeliveryFee(double lat, double lng)
        {
            var cart = _cartService.GetCart();
            if (cart.IsEmpty || !cart.RestaurantId.HasValue)
            {
                return Json(new { ok = false, deliveryFee = DeliveryFeeCalculator.BaseFee, distanceKm = 0.0 });
            }

            var restaurant = await _context.Restaurants.AsNoTracking()
                .Where(r => r.Id == cart.RestaurantId.Value)
                .Select(r => new { r.Latitude, r.Longitude })
                .FirstOrDefaultAsync();

            if (restaurant == null)
            {
                return Json(new { ok = false, deliveryFee = DeliveryFeeCalculator.BaseFee, distanceKm = 0.0 });
            }

            var (fee, km) = DeliveryFeeCalculator.Estimate(restaurant.Latitude, restaurant.Longitude, lat, lng);
            return Json(new
            {
                ok = true,
                distanceKm = km,
                deliveryFee = fee,
                subTotal = cart.SubTotal
            });
        }

        // POST /Checkout/ApplyVoucher -> kiểm tra & tính thử giảm giá (AJAX)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApplyVoucher(string? code, double? lat, double? lng)
        {
            var cart = _cartService.GetCart();
            await _cartService.RefreshAsync(cart);
            if (cart.IsEmpty || !cart.RestaurantId.HasValue)
            {
                return Json(new { ok = false, message = "Giỏ hàng đang trống." });
            }

            var restaurant = await _context.Restaurants.AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == cart.RestaurantId.Value);
            if (restaurant == null)
            {
                return Json(new { ok = false, message = "Không tìm thấy thông tin nhà hàng." });
            }

            var deliveryFee = DeliveryFeeCalculator.BaseFee;
            var distanceKm = 0.0;
            if (lat.HasValue && lng.HasValue)
            {
                (deliveryFee, distanceKm) = DeliveryFeeCalculator.Estimate(restaurant.Latitude, restaurant.Longitude, lat.Value, lng.Value);
            }

            if (string.IsNullOrWhiteSpace(code))
            {
                return Json(new
                {
                    ok = true,
                    code = "",
                    discountAmount = 0m,
                    deliveryFee,
                    distanceKm,
                    subTotal = cart.SubTotal,
                    finalTotal = Math.Max(0m, cart.SubTotal + deliveryFee),
                    message = "Đã gỡ mã giảm giá."
                });
            }

            var (voucher, discount, error) = await EvaluateVoucherAsync(code, restaurant.Id, cart.SubTotal);
            if (voucher == null)
            {
                return Json(new
                {
                    ok = false,
                    discountAmount = 0m,
                    deliveryFee,
                    distanceKm,
                    subTotal = cart.SubTotal,
                    finalTotal = Math.Max(0m, cart.SubTotal + deliveryFee),
                    message = error ?? "Mã giảm giá không hợp lệ."
                });
            }

            var finalTotal = Math.Max(0m, cart.SubTotal + deliveryFee - discount);
            return Json(new
            {
                ok = true,
                code = voucher.Code,
                discountAmount = discount,
                deliveryFee,
                distanceKm,
                subTotal = cart.SubTotal,
                finalTotal,
                message = $"Áp dụng mã {voucher.Code} thành công — giảm {discount:N0} đ!"
            });
        }

        // POST /Checkout -> tạo đơn hàng (Placed)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index([Bind(Prefix = "Input")] CheckoutInput input, string? idempotencyKey)
        {
            var customerId = _userManager.GetUserId(User)!;
            var sessionKey = HttpContext.Session.GetString(IdempotencySessionKey);
            var effectiveKey = !string.IsNullOrWhiteSpace(idempotencyKey) ? idempotencyKey.Trim() : sessionKey;

            if (string.IsNullOrWhiteSpace(effectiveKey))
            {
                TempData["Error"] = "Phiên thanh toán không hợp lệ hoặc đã hết hạn. Vui lòng thử lại.";
                return RedirectToAction(nameof(Index));
            }

            var cacheKey = $"idem:{customerId}:{effectiveKey}";
            var keyLock = IdempotencyLocks.GetOrAdd(cacheKey, _ => new SemaphoreSlim(1, 1));
            await keyLock.WaitAsync();
            try
            {
                if (_cache.TryGetValue<(int OrderId, PaymentMethod Method)>(cacheKey, out var cachedResult))
                {
                    return RedirectToOrderResult(cachedResult.OrderId, cachedResult.Method);
                }

                if (!string.Equals(effectiveKey, sessionKey, StringComparison.Ordinal))
                {
                    TempData["Error"] = "Yêu cầu thanh toán không hợp lệ hoặc đã được xử lý.";
                    return RedirectToAction(nameof(Index));
                }

                ViewData["IdempotencyKey"] = effectiveKey;
                var cart = _cartService.GetCart();
                var warnings = await _cartService.RefreshAsync(cart);
                if (cart.IsEmpty)
                {
                    TempData["Error"] = warnings.FirstOrDefault() ?? "Giỏ hàng đang trống, hãy chọn món trước khi thanh toán.";
                    return RedirectToAction("Index", "Cart");
                }

                // Giá/món vừa thay đổi: hiện lại form để khách xác nhận lại tổng tiền
                if (warnings.Any())
                {
                    ModelState.AddModelError(string.Empty, "Giỏ hàng vừa được cập nhật theo thực đơn mới, vui lòng kiểm tra lại trước khi đặt.");
                }

                var restaurant = await _context.Restaurants
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r => r.Id == cart.RestaurantId && r.Status == RestaurantStatus.Approved);

                if (restaurant == null)
                {
                    _cartService.Clear();
                    TempData["Error"] = "Nhà hàng không còn hoạt động, giỏ hàng đã được làm trống.";
                    return RedirectToAction("Index", "Cart");
                }

                if (!restaurant.IsOpen)
                {
                    ModelState.AddModelError(string.Empty, $"Nhà hàng \"{restaurant.Name}\" đang đóng cửa, chưa thể đặt hàng.");
                }

                if (!ModelState.IsValid)
                {
                    return View(await BuildViewModelAsync(input, cart, warnings));
                }

                var user = await _userManager.GetUserAsync(User);

                // Lấy lại giá hiện tại từ Database + kiểm tra món chưa bị xóa và đã được Admin duyệt
                var menuItemIds = cart.Items.Select(i => i.MenuItemId).Distinct().ToList();
                var dbMenuItems = await _context.MenuItems
                    .AsNoTracking()
                    .Include(m => m.Options)
                    .Where(m => menuItemIds.Contains(m.Id))
                    .ToDictionaryAsync(m => m.Id);

                decimal subTotal = 0m;
                var orderItems = new List<OrderItem>();

                foreach (var line in cart.Items)
                {
                    if (line.Quantity <= 0 ||
                        !dbMenuItems.TryGetValue(line.MenuItemId, out var dbItem) ||
                        dbItem.RestaurantId != restaurant.Id ||
                        dbItem.IsDeleted ||
                        dbItem.ApprovalStatus != FoodApprovalStatus.Approved ||
                        !dbItem.IsAvailable)
                    {
                        ModelState.AddModelError(string.Empty, $"Món \"{line.Name}\" hiện không còn khả dụng hoặc chưa được duyệt bán.");
                        return View(await BuildViewModelAsync(input, cart, warnings));
                    }

                    var selectedOptionIds = line.Options.Select(o => o.Id).ToHashSet();
                    var dbOptions = dbItem.Options
                        .Where(o => selectedOptionIds.Contains(o.Id) && o.IsAvailable)
                        .ToList();

                    var unitPrice = dbItem.Price + dbOptions.Sum(o => o.AdditionalPrice);
                    subTotal += unitPrice * line.Quantity;

                    var optionSnapshots = dbOptions.Select(o => new CartItemOption
                    {
                        Id = o.Id,
                        Name = o.Name,
                        AdditionalPrice = o.AdditionalPrice
                    }).ToList();

                    orderItems.Add(new OrderItem
                    {
                        MenuItemId = dbItem.Id,
                        Quantity = line.Quantity,
                        UnitPrice = unitPrice,
                        SelectedOptionsJson = CartItemOption.ToJson(optionSnapshots),
                        Note = line.Note
                    });
                }

                // Tính phí giao hàng theo khoảng cách GPS (nếu có tọa độ hợp lệ, ngược lại dùng phí cơ bản)
                var destLat = input.DeliveryLatitude ?? user?.Latitude ?? 0;
                var destLng = input.DeliveryLongitude ?? user?.Longitude ?? 0;
                var (deliveryFee, _) = DeliveryFeeCalculator.Estimate(restaurant.Latitude, restaurant.Longitude, destLat, destLng);

                // Kiểm tra Voucher server-side
                Voucher? appliedVoucher = null;
                decimal discountAmount = 0m;
                if (!string.IsNullOrWhiteSpace(input.VoucherCode))
                {
                    var (voucher, discount, voucherError) = await EvaluateVoucherAsync(input.VoucherCode, restaurant.Id, subTotal);
                    if (voucher == null)
                    {
                        ModelState.AddModelError("Input.VoucherCode", voucherError ?? "Mã giảm giá không hợp lệ.");
                        return View(await BuildViewModelAsync(input, cart, warnings));
                    }
                    appliedVoucher = voucher;
                    discountAmount = discount;
                }

                var totalAmount = Math.Max(0m, subTotal + deliveryFee - discountAmount);

                var order = new Order
                {
                    OrderCode = await GenerateOrderCodeAsync(),
                    CustomerId = customerId,
                    RestaurantId = restaurant.Id,
                    VoucherId = appliedVoucher?.Id,
                    DeliveryAddress = input.DeliveryAddress!.Trim(),
                    DeliveryLatitude = destLat,
                    DeliveryLongitude = destLng,
                    Note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim(),
                    SubTotal = subTotal,
                    DeliveryFee = deliveryFee,
                    DiscountAmount = discountAmount,
                    TotalAmount = totalAmount,
                    PaymentMethod = input.PaymentMethod!.Value,
                    PaymentStatus = PaymentStatus.Pending,
                    Status = OrderStatus.Placed,
                    CreatedAt = DateTime.UtcNow,
                    OrderItems = orderItems
                };

                var ownerNotifyTitle = "Có đơn hàng mới";
                var ownerNotifyMsg = $"Đơn {order.OrderCode} ({order.TotalAmount:N0} đ) vừa được đặt và đang chờ quán xác nhận.";
                _context.Notifications.Add(new Notification
                {
                    UserId = restaurant.OwnerId,
                    Title = ownerNotifyTitle,
                    Message = ownerNotifyMsg
                });

                await using var tx = await _context.Database.BeginTransactionAsync();

                // Tăng UsedCount nguyên tử để tránh vượt quá UsageLimit khi nhiều khách đặt cùng lúc
                if (appliedVoucher != null)
                {
                    var nowUtc = DateTime.UtcNow;
                    var voucherUpdated = await _context.Vouchers
                        .Where(v => v.Id == appliedVoucher.Id
                            && v.IsActive
                            && v.StartDate <= nowUtc
                            && v.EndDate >= nowUtc
                            && v.UsedCount < v.UsageLimit)
                        .ExecuteUpdateAsync(s => s.SetProperty(v => v.UsedCount, v => v.UsedCount + 1));

                    if (voucherUpdated == 0)
                    {
                        await tx.RollbackAsync();
                        ModelState.AddModelError("Input.VoucherCode", $"Mã giảm giá \"{appliedVoucher.Code}\" vừa hết lượt sử dụng.");
                        return View(await BuildViewModelAsync(input, cart, warnings));
                    }
                }

                _context.Orders.Add(order);
                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                _cache.Set(cacheKey, (order.Id, order.PaymentMethod), TimeSpan.FromMinutes(15));
                HttpContext.Session.Remove(IdempotencySessionKey);
                _cartService.Clear();

                // Realtime SignalR tới chủ quán + Email xác nhận tới khách
                await _hubContext.Clients.Group($"user-{restaurant.OwnerId}")
                    .SendAsync("NotificationReceived", new { title = ownerNotifyTitle, message = ownerNotifyMsg });

                if (!string.IsNullOrWhiteSpace(user?.Email))
                {
                    var noteText = order.PaymentMethod == PaymentMethod.OnlineSandbox
                        ? $"Bạn đã đặt đơn {order.OrderCode} tại {restaurant.Name}. Vui lòng hoàn tất thanh toán online để quán tiếp nhận."
                        : $"Bạn đã đặt đơn {order.OrderCode} tại {restaurant.Name}. Quán sẽ xác nhận đơn hàng trong ít phút.";
                    await _emailService.SendOrderStatusEmailAsync(
                        user.Email,
                        user.FullName ?? user.Email,
                        order.OrderCode,
                        restaurant.Name,
                        order.Status,
                        order.TotalAmount,
                        noteText);
                }

                if (order.PaymentMethod != PaymentMethod.OnlineSandbox)
                {
                    TempData["Message"] = $"Đặt hàng thành công! Mã đơn của bạn là {order.OrderCode}.";
                }
                return RedirectToOrderResult(order.Id, order.PaymentMethod);
            }
            finally
            {
                keyLock.Release();
            }
        }

        private IActionResult RedirectToOrderResult(int orderId, PaymentMethod method)
        {
            if (method == PaymentMethod.OnlineSandbox)
            {
                return RedirectToAction(nameof(SandboxPayment), new { id = orderId });
            }
            return RedirectToAction("Details", "CustomerOrder", new { id = orderId });
        }

        // GET /Checkout/SandboxPayment/5 -> cổng thanh toán giả lập
        [HttpGet]
        public async Task<IActionResult> SandboxPayment(int id)
        {
            var order = await FindPayableOrderAsync(id);
            if (order == null)
            {
                return NotFound();
            }

            if (order.PaymentStatus == PaymentStatus.Paid || order.Status == OrderStatus.Cancelled)
            {
                TempData["Error"] = "Đơn hàng này không cần thanh toán nữa.";
                return RedirectToAction("Details", "CustomerOrder", new { id });
            }

            return View(order);
        }

        // POST /Checkout/SandboxPayment/5 (success=true: thanh toán thành công, false: mô phỏng thất bại)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SandboxPayment(int id, bool success)
        {
            var order = await FindPayableOrderAsync(id, tracking: true);
            if (order == null)
            {
                return NotFound();
            }

            if (order.PaymentStatus == PaymentStatus.Paid || order.Status == OrderStatus.Cancelled)
            {
                TempData["Error"] = "Đơn hàng này không cần thanh toán nữa.";
                return RedirectToAction("Details", "CustomerOrder", new { id });
            }

            order.PaymentStatus = success ? PaymentStatus.Paid : PaymentStatus.Failed;
            order.UpdatedAt = DateTime.UtcNow;

            if (success)
            {
                _context.Notifications.Add(new Notification
                {
                    UserId = order.Restaurant.OwnerId,
                    Title = "Đơn online đã thanh toán",
                    Message = $"Đơn {order.OrderCode} ({order.TotalAmount:N0} đ) đã thanh toán online thành công. Quán có thể nhận đơn ngay!"
                });
            }

            await _context.SaveChangesAsync();

            if (success)
            {
                await _hubContext.Clients.Group($"user-{order.Restaurant.OwnerId}")
                    .SendAsync("NotificationReceived", new
                    {
                        title = "Đơn online đã thanh toán",
                        message = $"Đơn {order.OrderCode} đã thanh toán thành công."
                    });

                var user = await _userManager.GetUserAsync(User);
                if (!string.IsNullOrWhiteSpace(user?.Email))
                {
                    await _emailService.SendOrderStatusEmailAsync(
                        user.Email,
                        user.FullName ?? user.Email,
                        order.OrderCode,
                        order.Restaurant.Name,
                        order.Status,
                        order.TotalAmount,
                        $"Thanh toán online {order.TotalAmount:N0} đ cho đơn {order.OrderCode} đã hoàn tất. Quán sẽ xác nhận đơn ngay!");
                }

                TempData["Message"] = $"Thanh toán thành công {order.TotalAmount:N0} đ cho đơn {order.OrderCode}.";
            }
            else
            {
                TempData["Error"] = "Thanh toán thất bại (giả lập). Bạn có thể thanh toán lại hoặc hủy đơn.";
            }

            return RedirectToAction("Details", "CustomerOrder", new { id });
        }

        private async Task<Order?> FindPayableOrderAsync(int id, bool tracking = false)
        {
            var customerId = _userManager.GetUserId(User);
            var query = _context.Orders.Include(o => o.Restaurant).AsQueryable();
            if (!tracking)
            {
                query = query.AsNoTracking();
            }

            // Chỉ chủ đơn mới thanh toán được, và chỉ với đơn chọn thanh toán online
            return await query.FirstOrDefaultAsync(o =>
                o.Id == id &&
                o.CustomerId == customerId &&
                o.PaymentMethod == PaymentMethod.OnlineSandbox);
        }

        private async Task<(Voucher? Voucher, decimal Discount, string? Error)> EvaluateVoucherAsync(string? rawCode, int restaurantId, decimal subTotal)
        {
            var code = (rawCode ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(code))
            {
                return (null, 0m, "Vui lòng nhập mã giảm giá.");
            }

            var nowUtc = DateTime.UtcNow;
            var voucher = await _context.Vouchers.AsNoTracking()
                .FirstOrDefaultAsync(v => v.Code == code);

            if (voucher == null)
            {
                return (null, 0m, $"Không tìm thấy mã giảm giá \"{code}\".");
            }
            if (!voucher.IsActive)
            {
                return (null, 0m, $"Mã \"{code}\" hiện đang tạm dừng.");
            }
            if (voucher.RestaurantId.HasValue && voucher.RestaurantId.Value != restaurantId)
            {
                return (null, 0m, $"Mã \"{code}\" chỉ áp dụng cho nhà hàng khác.");
            }
            if (nowUtc < voucher.StartDate)
            {
                return (null, 0m, $"Mã \"{code}\" chưa đến thời gian áp dụng.");
            }
            if (nowUtc > voucher.EndDate)
            {
                return (null, 0m, $"Mã \"{code}\" đã hết hạn sử dụng.");
            }
            if (voucher.UsedCount >= voucher.UsageLimit)
            {
                return (null, 0m, $"Mã \"{code}\" đã hết lượt sử dụng.");
            }
            if (subTotal < voucher.MinOrderAmount)
            {
                return (null, 0m, $"Đơn tối thiểu để dùng mã \"{code}\" là {voucher.MinOrderAmount:N0} đ.");
            }

            decimal discount = voucher.DiscountType == VoucherDiscountType.Percentage
                ? Math.Round(subTotal * voucher.DiscountValue / 100m, 0)
                : voucher.DiscountValue;

            if (voucher.DiscountType == VoucherDiscountType.Percentage && voucher.MaxDiscountAmount.HasValue && voucher.MaxDiscountAmount.Value > 0)
            {
                discount = Math.Min(discount, voucher.MaxDiscountAmount.Value);
            }

            discount = Math.Min(discount, subTotal);
            return (voucher, discount, null);
        }

        private async Task<CheckoutViewModel> BuildViewModelAsync(CheckoutInput input, ShoppingCart cart, List<string> warnings)
        {
            var restaurant = await _context.Restaurants.AsNoTracking()
                .Where(r => r.Id == cart.RestaurantId)
                .Select(r => new { r.Id, r.IsOpen, r.Latitude, r.Longitude })
                .FirstOrDefaultAsync();

            var nowUtc = DateTime.UtcNow;
            var availableVouchers = restaurant == null
                ? new List<Voucher>()
                : await _context.Vouchers.AsNoTracking()
                    .Where(v => v.IsActive
                        && v.StartDate <= nowUtc
                        && v.EndDate >= nowUtc
                        && v.UsedCount < v.UsageLimit
                        && (v.RestaurantId == null || v.RestaurantId == restaurant.Id))
                    .OrderByDescending(v => v.RestaurantId.HasValue)
                    .ThenBy(v => v.MinOrderAmount)
                    .Take(8)
                    .ToListAsync();

            var (fee, km) = restaurant != null && input.DeliveryLatitude.HasValue && input.DeliveryLongitude.HasValue
                ? DeliveryFeeCalculator.Estimate(restaurant.Latitude, restaurant.Longitude, input.DeliveryLatitude.Value, input.DeliveryLongitude.Value)
                : (DeliveryFeeCalculator.BaseFee, 0.0);

            decimal discountAmount = 0m;
            if (!string.IsNullOrWhiteSpace(input.VoucherCode) && restaurant != null)
            {
                var (v, d, _) = await EvaluateVoucherAsync(input.VoucherCode, restaurant.Id, cart.SubTotal);
                if (v != null) discountAmount = d;
            }

            return new CheckoutViewModel
            {
                Input = input,
                Cart = cart,
                RestaurantIsOpen = restaurant?.IsOpen ?? false,
                RestaurantLatitude = restaurant?.Latitude ?? 0,
                RestaurantLongitude = restaurant?.Longitude ?? 0,
                EstimatedDistanceKm = km,
                EstimatedDeliveryFee = fee,
                DiscountAmount = discountAmount,
                AvailableVouchers = availableVouchers,
                Warnings = warnings
            };
        }

        // Mã đơn dạng FO2612101530421234 (thời gian + số ngẫu nhiên), đảm bảo không trùng
        private async Task<string> GenerateOrderCodeAsync()
        {
            while (true)
            {
                var code = $"FO{DateTime.Now:yyMMddHHmmss}{Random.Shared.Next(1000, 10000)}";
                if (!await _context.Orders.AnyAsync(o => o.OrderCode == code))
                {
                    return code;
                }
            }
        }
    }
}

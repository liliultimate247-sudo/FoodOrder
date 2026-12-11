// =====================================================================
// TẠM THỜI - CHỈ ĐỂ CHẠY THỬ KHI CHƯA CÓ AccountController CỦA PHÚC.
// Chỉ hoạt động ở môi trường Development. XÓA FILE NÀY TRƯỚC KHI MERGE.
// =====================================================================
using FoodOrder.Data;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Controllers;

public class DevTestController(ApplicationDbContext db, UserManager<ApplicationUser> um,
    RoleManager<IdentityRole> rm, SignInManager<ApplicationUser> sm, IWebHostEnvironment env) : Controller
{
    private static readonly (string Email, string Name, string Role)[] Accounts =
    {
        ("driver1@test.local", "Tài xế Một", "Driver"),
        ("driver2@test.local", "Tài xế Hai", "Driver"),
        ("driver3@test.local", "Tài xế Chưa Duyệt", "Driver"),
        ("customer1@test.local", "Khách Hàng A", "Customer"),
        ("owner1@test.local", "Chủ Quán", "RestaurantOwner"),
    };

    public override void OnActionExecuting(ActionExecutingContext ctx)
    {
        if (!env.IsDevelopment()) ctx.Result = NotFound();
    }

    // Trang chọn tài khoản để đăng nhập nhanh: /DevTest
    public async Task<IActionResult> Index()
    {
        var seeded = await db.Orders.AnyAsync();
        var rows = string.Join("", Accounts.Select(a =>
            $"<a class='list-group-item list-group-item-action d-flex justify-content-between' href='/DevTest/Login?email={a.Email}'>" +
            $"<span><strong>{a.Name}</strong><br><small class='text-muted'>{a.Email}</small></span><span class='badge bg-secondary align-self-center'>{a.Role}</span></a>"));
        var html = $@"<!DOCTYPE html><html lang='vi'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width, initial-scale=1'>
<title>Đăng nhập thử</title><link rel='stylesheet' href='/lib/bootstrap/dist/css/bootstrap.min.css'></head>
<body class='bg-light'><div class='container py-4' style='max-width:480px'>
<div class='alert alert-warning small'>Trang <strong>tạm thời</strong> để chạy thử (chỉ Development). Đang đăng nhập: <strong>{User.Identity?.Name ?? "chưa"}</strong></div>
{(seeded ? "" : "<a class='btn btn-primary w-100 mb-3' href='/DevTest/Seed'>1. Nạp dữ liệu mẫu</a>")}
<h1 class='h5'>Chọn tài khoản để đăng nhập</h1><div class='list-group mb-3'>{rows}</div>
<div class='d-flex gap-2'><a class='btn btn-outline-secondary flex-fill' href='/DevTest/Logout'>Đăng xuất</a>
<a class='btn btn-outline-primary flex-fill' href='/'>Trang chủ</a></div></div></body></html>";
        return Content(html, "text/html; charset=utf-8");
    }

    public async Task<IActionResult> Login(string email)
    {
        var u = await um.FindByEmailAsync(email);
        if (u == null) return RedirectToAction(nameof(Index));
        await sm.SignOutAsync();
        await sm.SignInAsync(u, false);
        return Redirect(await um.IsInRoleAsync(u, "Driver") ? "/Driver" : "/");
    }

    public async Task<IActionResult> Logout()
    {
        await sm.SignOutAsync();
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Seed()
    {
        foreach (var r in new[] { "Admin", "Customer", "RestaurantOwner", "Driver" })
            if (!await rm.RoleExistsAsync(r)) await rm.CreateAsync(new IdentityRole(r));
        if (await db.Orders.AnyAsync()) return RedirectToAction(nameof(Index));

        var users = new Dictionary<string, ApplicationUser>();
        foreach (var (email, name, role) in Accounts)
        {
            var u = await um.FindByEmailAsync(email);
            if (u == null)
            {
                u = new ApplicationUser { UserName = email, Email = email, FullName = name, PhoneNumber = "09010000" + users.Count };
                await um.CreateAsync(u, "Test123");
                await um.AddToRoleAsync(u, role);
            }
            users[email] = u;
        }

        var p1 = new DriverProfile { UserId = users["driver1@test.local"].Id, LicensePlate = "59A-11111", IsApproved = true };
        var p2 = new DriverProfile { UserId = users["driver2@test.local"].Id, LicensePlate = "59A-22222", IsApproved = true };
        db.DriverProfiles.AddRange(p1, p2, new DriverProfile { UserId = users["driver3@test.local"].Id, LicensePlate = "59A-33333" });

        var owner = users["owner1@test.local"].Id;
        Restaurant R(string name, string addr, string area, string cuisine, double rating) => new()
        {
            OwnerId = owner, Name = name, Address = addr, Area = area, CuisineType = cuisine, Phone = "0281234567",
            Description = $"{name} - món ngon {cuisine.ToLower()} giao tận nơi.", AverageRating = rating, Status = RestaurantStatus.Approved
        };
        var r1 = R("Cơm Tấm Sài Gòn", "12 Lê Lợi, Q1", "Quận 1", "Việt Nam", 4.6);
        var r2 = R("Phở Hà Nội", "45 Hai Bà Trưng, Q3", "Quận 3", "Việt Nam", 4.4);
        var r3 = R("Pizza Corner", "88 Võ Văn Tần, Q3", "Quận 3", "Ý", 4.1);
        var cat1 = new Category { Restaurant = r1, Name = "Cơm" };
        var cat2 = new Category { Restaurant = r2, Name = "Phở" };
        var cat3 = new Category { Restaurant = r3, Name = "Pizza" };
        var m1 = new MenuItem { Restaurant = r1, Category = cat1, Name = "Cơm sườn bì chả", Price = 45000 };
        var m2 = new MenuItem { Restaurant = r2, Category = cat2, Name = "Phở bò tái", Price = 55000 };
        var m3 = new MenuItem { Restaurant = r3, Category = cat3, Name = "Pizza hải sản", Price = 150000 };
        db.AddRange(r1, r2, r3, cat1, cat2, cat3, m1, m2, m3);
        await db.SaveChangesAsync();

        var customer = users["customer1@test.local"].Id;
        int n = 0;
        Order O(OrderStatus s, MenuItem mi, DriverProfile? d = null, DateTime? delivered = null)
        {
            n++;
            var sub = mi.Price * 2;
            return new Order
            {
                OrderCode = $"FO{DateTime.Now:yyMMdd}{n:000}", CustomerId = customer, RestaurantId = mi.RestaurantId, Driver = d, Status = s,
                DeliveryAddress = $"{n} Nguyễn Huệ, Q1, TP.HCM", Note = n % 2 == 0 ? "Gọi trước khi tới" : null,
                PaymentMethod = n % 3 == 0 ? PaymentMethod.OnlineSandbox : PaymentMethod.CashOnDelivery,
                SubTotal = sub, DeliveryFee = 15000, TotalAmount = sub + 15000,
                CreatedAt = DateTime.UtcNow.AddMinutes(-n * 7),
                DriverAssignedAt = d != null ? (delivered ?? DateTime.UtcNow).AddMinutes(-40) : null,
                DeliveredAt = delivered,
                OrderItems = { new OrderItem { MenuItemId = mi.Id, Quantity = 2, UnitPrice = mi.Price, Note = n % 2 == 1 ? "Ít cay" : null } }
            };
        }
        db.Orders.AddRange(
            O(OrderStatus.Placed, m1),            // không hiện cho tài xế
            O(OrderStatus.Accepted, m1),          // có thể nhận
            O(OrderStatus.Preparing, m2),         // có thể nhận
            O(OrderStatus.Preparing, m3),         // có thể nhận
            O(OrderStatus.Cancelled, m2),         // không hiện
            O(OrderStatus.Accepted, m2, p2),      // của tài xế 2
            O(OrderStatus.Delivering, m3, p2),    // của tài xế 2
            O(OrderStatus.Delivered, m1, p1, DateTime.UtcNow.AddDays(-10)),
            O(OrderStatus.Delivered, m2, p1, DateTime.UtcNow.AddDays(-3)),
            O(OrderStatus.Delivered, m3, p2, DateTime.UtcNow.AddDays(-1)));
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}

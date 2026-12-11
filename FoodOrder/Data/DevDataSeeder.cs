using FoodOrder.Models.Entities;
using Microsoft.AspNetCore.Identity;

namespace FoodOrder.Data;

// TẠM THỜI (chỉ chạy ở Development): tạo các quyền và tài khoản mẫu để đăng nhập thử.
// Nhánh làm chức năng Đăng nhập/Đăng ký thật sẽ thay thế file này.
public static class DevDataSeeder
{
    public static readonly string[] Roles = { "Customer", "RestaurantOwner", "Driver", "Admin" };

    // (Email, Mật khẩu, Họ tên, Quyền, SĐT)
    public static readonly (string Email, string Password, string FullName, string Role, string Phone)[] DemoUsers =
    {
        ("owner@foodorder.local", "Owner123", "Chủ quán Demo", "RestaurantOwner", "0901000001"),
        ("customer@foodorder.local", "Customer123", "Khách hàng Demo", "Customer", "0901000002"),
        ("driver@foodorder.local", "Driver123", "Tài xế Demo", "Driver", "0901000003"),
        ("admin@foodorder.local", "Admin123", "Quản trị Demo", "Admin", "0901000004")
    };

    public static async Task SeedAsync(IServiceProvider services)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var role in Roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        foreach (var demo in DemoUsers)
        {
            var user = await userManager.FindByEmailAsync(demo.Email);
            if (user == null)
            {
                user = new ApplicationUser
                {
                    UserName = demo.Email,
                    Email = demo.Email,
                    EmailConfirmed = true,
                    FullName = demo.FullName,
                    PhoneNumber = demo.Phone
                };
                var result = await userManager.CreateAsync(user, demo.Password);
                if (!result.Succeeded)
                {
                    continue;
                }
            }
            if (!await userManager.IsInRoleAsync(user, demo.Role))
            {
                await userManager.AddToRoleAsync(user, demo.Role);
            }
        }
    }
}

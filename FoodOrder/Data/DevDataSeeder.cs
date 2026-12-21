using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Data;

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
        var db = services.GetRequiredService<ApplicationDbContext>();

        foreach (var role in Roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // 1. Tài khoản demo mặc định (Admin, Owner, Customer, Driver)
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
                    PhoneNumber = demo.Phone,
                    IsActive = true
                };
                if ((await userManager.CreateAsync(user, demo.Password)).Succeeded)
                {
                    await userManager.AddToRoleAsync(user, demo.Role);
                }
            }
            else if (!await userManager.IsInRoleAsync(user, demo.Role))
            {
                await userManager.AddToRoleAsync(user, demo.Role);
            }

            if (demo.Role == "Driver" && !await db.DriverProfiles.AnyAsync(d => d.UserId == user.Id))
            {
                db.DriverProfiles.Add(new DriverProfile
                {
                    UserId = user.Id,
                    VehicleType = "Xe máy",
                    LicensePlate = "59X1-00001",
                    IsApproved = true,
                    IsAvailable = true
                });
            }
        }

        // 2. 10 tài khoản Khách hàng (customer1..customer10)
        for (int i = 1; i <= 10; i++)
        {
            var email = $"customer{i}@foodorder.local";
            var u = await userManager.FindByEmailAsync(email);
            if (u == null)
            {
                u = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FullName = $"Khách hàng {i}",
                    PhoneNumber = $"09020000{i:D2}",
                    Address = $"{10 + i} Nguyễn Huệ, Quận 1, TP.HCM",
                    IsActive = true
                };
                if ((await userManager.CreateAsync(u, "Customer123")).Succeeded)
                {
                    await userManager.AddToRoleAsync(u, "Customer");
                }
            }
        }

        // 3. 10 tài khoản Tài xế (driver1..driver10) + DriverProfile
        for (int i = 1; i <= 10; i++)
        {
            var email = $"driver{i}@foodorder.local";
            var u = await userManager.FindByEmailAsync(email);
            if (u == null)
            {
                u = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FullName = $"Tài xế {i}",
                    PhoneNumber = $"09030000{i:D2}",
                    Address = $"{20 + i} Lê Lợi, Quận 1, TP.HCM",
                    IsActive = true
                };
                if ((await userManager.CreateAsync(u, "Driver123")).Succeeded)
                {
                    await userManager.AddToRoleAsync(u, "Driver");
                }
            }
            if (u != null && !await db.DriverProfiles.AnyAsync(d => d.UserId == u.Id))
            {
                db.DriverProfiles.Add(new DriverProfile
                {
                    UserId = u.Id,
                    VehicleType = i % 2 == 0 ? "Xe tay ga" : "Xe máy",
                    LicensePlate = $"59X1-{10000 + i}",
                    IsApproved = true,
                    IsAvailable = true
                });
            }
        }

        // 4. 10 tài khoản Chủ nhà hàng (owner1..owner10) + Nhà hàng + Danh mục + Món ăn + Chứng nhận
        var cuisines = new[] { "Món Việt", "Cơm văn phòng", "Bún - Phở", "Trà sữa", "Đồ ăn nhanh" };
        var areas = new[] { "Quận 1", "Quận 3", "Quận 5", "Quận 7", "Bình Thạnh" };
        var restaurantImages = new[]
        {
            "/images/restaurants/bun-thit-nuong.jpg",
            "/images/restaurants/com-van-phong.jpg",
            "/images/restaurants/pho-gia-truyen.jpg",
            "/images/restaurants/tiem-nuoc-tra-sua.jpg",
            "/images/restaurants/bep-an-vat.jpg"
        };
        var featuredDishImages = new[]
        {
            "/images/menu/bun-thit-nuong.jpg",
            "/images/menu/com-tam.jpg",
            "/images/menu/pho.jpg",
            "/images/menu/tra-sua.jpg",
            "/images/sarab/menu/1.jpg"
        };
        var secondaryDishImages = new[]
        {
            "/images/menu/bun-bo-hue.jpg",
            "/images/menu/com-van-phong.jpg",
            "/images/menu/mi-tron.jpg",
            "/images/menu/cafe.jpg",
            "/images/sarab/menu/2.jpg"
        };

        // Tên quán & món ăn thực tế tương ứng từng loại ẩm thực (index 1..10)
        var partnerCatalog = new (string RestName, string RestDesc, string MainDish, string PendingDish)[]
        {
            ("Cơm Tấm Văn Phòng Sài Gòn", "Cơm tấm sườn nướng than hoa và cơm văn phòng nóng hổi mỗi trưa.", "Cơm Sườn Bì Chả Đặc Biệt", "Cơm Gà Xối Mỡ Giòn Rụm"),
            ("Phở Bò Gia Truyền Hà Nội", "Nước dùng ninh xương bò 12 giờ đậm đà chuẩn vị Bắc.", "Phở Bò Tái Nạm Đặc Biệt", "Bún Bò Huế Giò Heo"),
            ("Tiệm Trà Sữa Đường Đen", "Trà ủ tươi mỗi ngày kết hợp trân châu đường đen nấu chậm.", "Trà Sữa Trân Châu Đường Đen", "Trà Đào Cam Sả Mát Lạnh"),
            ("Bếp Burger & Gà Rán Giòn", "Burger bò nướng lửa và gà rán giòn rụm kèm khoai tây chiên.", "Burger Bò Phô Mai Kép", "Pizza Hải Sản Phô Mai"),
            ("Bún Thịt Nướng Cô Ba", "Thịt nướng sả thơm lừng, chả giò rế giòn tan và nước mắm chua ngọt.", "Bún Thịt Nướng Chả Giò", "Bánh Cuốn Nóng Chả Lụa"),
            ("Bếp Cơm Trưa Văn Phòng 365", "Thực đơn cơm trưa văn phòng đổi mới mỗi ngày, đầy đủ dinh dưỡng.", "Cơm Ba Rọi Kho Tiêu Trứng Chiên", "Cơm Sườn Nướng Mật Ong"),
            ("Bún Bò Huế O Lan", "Bún bò Huế chuẩn vị cố đô với mắm ruốc thơm nồng và chả cua.", "Bún Bò Huế Đặc Biệt", "Mì Trộn Xá Xíu Trứng Lòng Đào"),
            ("Trà Sữa & Cà Phê Phố Thị", "Trà sữa oolong kem cheese béo mịn và cà phê rang xay nguyên chất.", "Trà Sữa Oolong Kem Cheese", "Cà Phê Sữa Đá Sài Gòn"),
            ("Gà Rán & Mì Ý Xịn", "Gà rán phủ sốt cay Hàn Quốc và mì Ý sốt bò bằm đậm vị.", "Gà Rán Sốt Cay Hàn Quốc", "Mì Ý Sốt Bò Bằm Phô Mai"),
            ("Quán Ăn Gia Đình Hương Việt", "Món Việt truyền thống ấm cúng, nguyên liệu tươi chọn lọc mỗi sáng.", "Cơm Tấm Sườn Cốt Lết Nướng", "Bún Chả Hà Nội Truyền Thống")
        };

        for (int i = 1; i <= 10; i++)
        {
            var email = $"owner{i}@foodorder.local";
            var ou = await userManager.FindByEmailAsync(email);
            if (ou == null)
            {
                ou = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FullName = $"Chủ quán {i}",
                    PhoneNumber = $"09040000{i:D2}",
                    Address = $"{100 + i} Hai Bà Trưng, {areas[i % areas.Length]}, TP.HCM",
                    IsActive = true
                };
                if ((await userManager.CreateAsync(ou, "Owner123")).Succeeded)
                {
                    await userManager.AddToRoleAsync(ou, "RestaurantOwner");
                }
            }

            var styleIdx = i % cuisines.Length;
            var catalog = partnerCatalog[i - 1];
            if (ou != null && !await db.Restaurants.AnyAsync(r => r.OwnerId == ou.Id))
            {
                var cuisine = cuisines[styleIdx];
                var area = areas[i % areas.Length];
                var rest = new Restaurant
                {
                    OwnerId = ou.Id,
                    Name = catalog.RestName,
                    Description = catalog.RestDesc,
                    Address = $"{100 + i} Hai Bà Trưng, {area}, TP.HCM",
                    Area = area,
                    CuisineType = cuisine,
                    Phone = $"09040000{i:D2}",
                    ImageUrl = restaurantImages[styleIdx],
                    AverageRating = Math.Round(4.3 + (i % 6) * 0.1, 1),
                    TotalReviews = 18 + i * 7,
                    Status = i <= 8 ? RestaurantStatus.Approved : RestaurantStatus.PendingApproval,
                    IsOpen = i % 5 != 0
                };
                db.Restaurants.Add(rest);
                await db.SaveChangesAsync();

                var cat = new Category { RestaurantId = rest.Id, Name = cuisine, DisplayOrder = 1 };
                db.Categories.Add(cat);
                await db.SaveChangesAsync();

                var mainItem = new MenuItem
                {
                    RestaurantId = rest.Id,
                    CategoryId = cat.Id,
                    Name = catalog.MainDish,
                    Description = $"Món bán chạy nhất tại {rest.Name}, nguyên liệu chọn lọc tươi ngon.",
                    Price = 40000m + (i * 5000m),
                    ImageUrl = featuredDishImages[styleIdx],
                    AverageRating = Math.Round(4.5 + (i % 5) * 0.1, 1),
                    IsAvailable = true,
                    ApprovalStatus = FoodApprovalStatus.Approved
                };
                var secondItem = new MenuItem
                {
                    RestaurantId = rest.Id,
                    CategoryId = cat.Id,
                    Name = catalog.PendingDish,
                    Description = $"Món mới ra mắt tại {rest.Name}, đang chờ quản trị viên phê duyệt.",
                    Price = 35000m + (i * 3000m),
                    ImageUrl = secondaryDishImages[styleIdx],
                    IsAvailable = true,
                    ApprovalStatus = FoodApprovalStatus.Pending,
                    SubmittedAt = DateTime.UtcNow
                };
                db.MenuItems.AddRange(mainItem, secondItem);
                await db.SaveChangesAsync();

                db.MenuOptions.AddRange(
                    new MenuOption { MenuItemId = mainItem.Id, Name = "Size Lớn (Thêm 30% phần ăn)", AdditionalPrice = 12000m, IsAvailable = true },
                    new MenuOption { MenuItemId = mainItem.Id, Name = "Thêm topping đặc biệt", AdditionalPrice = 10000m, IsAvailable = true },
                    new MenuOption { MenuItemId = mainItem.Id, Name = "Ít dầu / Ít ngọt", AdditionalPrice = 0m, IsAvailable = true }
                );

                // 6 quán đầu đã nộp hồ sơ kiểm định (3 đã xác minh, 3 chờ duyệt)
                if (i <= 6)
                {
                    db.RestaurantCertifications.Add(new RestaurantCertification
                    {
                        RestaurantId = rest.Id,
                        BusinessLicenseNumber = $"GPKD-2026-{i:D3}",
                        FoodSafetyCertNumber = $"ATTP-2026-{i:D3}",
                        IssuedDate = DateTime.UtcNow.AddMonths(-2),
                        ExpiryDate = DateTime.UtcNow.AddYears(1),
                        Status = i <= 3 ? VerificationStatus.Verified : VerificationStatus.Pending,
                        CreatedAt = DateTime.UtcNow
                    });
                }
                await db.SaveChangesAsync();
            }
        }

        // Chuyển tên các quán/món mẫu cũ dạng "Quán Ăn Đối Tác #i" sang tên theo món ăn thực tế
        for (int i = 1; i <= partnerCatalog.Length; i++)
        {
            var catalog = partnerCatalog[i - 1];
            var legacyRest = await db.Restaurants.FirstOrDefaultAsync(r => r.Name == $"Quán Ăn Đối Tác #{i}");
            if (legacyRest != null)
            {
                legacyRest.Name = catalog.RestName;
                legacyRest.Description = catalog.RestDesc;
            }

            var legacyMain = await db.MenuItems.FirstOrDefaultAsync(m => m.Name == $"Món Đặc Trưng #{i}");
            if (legacyMain != null)
            {
                legacyMain.Name = catalog.MainDish;
                legacyMain.Description = $"Món bán chạy nhất tại {catalog.RestName}, nguyên liệu chọn lọc tươi ngon.";
            }

            var legacyPending = await db.MenuItems.FirstOrDefaultAsync(m => m.Name == $"Món Mới Chờ Duyệt #{i}");
            if (legacyPending != null)
            {
                legacyPending.Name = catalog.PendingDish;
                legacyPending.Description = $"Món mới ra mắt tại {catalog.RestName}, đang chờ quản trị viên phê duyệt.";
            }
        }

        // Bổ sung ảnh sắc nét cho các nhà hàng & món ăn mẫu đang chưa có ImageUrl trong DB hiện tại
        var restaurantsMissingImg = await db.Restaurants.Where(r => string.IsNullOrEmpty(r.ImageUrl)).ToListAsync();
        foreach (var r in restaurantsMissingImg)
        {
            var idx = Math.Max(0, Array.IndexOf(cuisines, r.CuisineType));
            r.ImageUrl = restaurantImages[idx % restaurantImages.Length];
            if (r.AverageRating == 0)
            {
                r.AverageRating = Math.Round(4.4 + (r.Id % 5) * 0.1, 1);
                r.TotalReviews = 15 + (r.Id * 5);
            }
        }

        var itemsMissingImg = await db.MenuItems
            .Include(m => m.Restaurant)
            .Where(m => string.IsNullOrEmpty(m.ImageUrl))
            .ToListAsync();
        foreach (var m in itemsMissingImg)
        {
            var idx = Math.Max(0, Array.IndexOf(cuisines, m.Restaurant.CuisineType));
            m.ImageUrl = m.ApprovalStatus == FoodApprovalStatus.Approved
                ? featuredDishImages[idx % featuredDishImages.Length]
                : secondaryDishImages[idx % secondaryDishImages.Length];
            if (string.IsNullOrWhiteSpace(m.Description))
            {
                m.Description = $"Món ngon đặc trưng được chế biến nóng hổi mỗi ngày tại {m.Restaurant.Name}.";
            }
        }

        // Bổ sung tùy chọn mẫu cho món đã duyệt nếu chưa có tùy chọn nào
        var approvedItemsNoOptions = await db.MenuItems
            .Where(m => m.ApprovalStatus == FoodApprovalStatus.Approved && !m.Options.Any())
            .ToListAsync();
        foreach (var m in approvedItemsNoOptions)
        {
            db.MenuOptions.AddRange(
                new MenuOption { MenuItemId = m.Id, Name = "Size Lớn (Thêm 30% phần ăn)", AdditionalPrice = 12000m, IsAvailable = true },
                new MenuOption { MenuItemId = m.Id, Name = "Thêm topping đặc biệt", AdditionalPrice = 10000m, IsAvailable = true },
                new MenuOption { MenuItemId = m.Id, Name = "Ít dầu / Ít ngọt", AdditionalPrice = 0m, IsAvailable = true }
            );
        }

        await db.SaveChangesAsync();
    }
}

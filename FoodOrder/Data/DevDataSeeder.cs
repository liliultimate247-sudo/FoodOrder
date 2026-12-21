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

        // 5. Dữ liệu mẫu thực đơn & đơn hàng nhiều tháng cho Dashboard Chủ quán (idempotent)
        await SeedOwnerDashboardDemoAsync(db, userManager);

        // 6. Bổ sung thực đơn phong phú (8-10 món/quán, có món phổ biến giao nhau) + Voucher ưu đãi cho tất cả nhà hàng
        await SeedRichCatalogForAllRestaurantsAsync(db);

        // 7. Đảm bảo tài khoản khách hàng demo (customer@foodorder.local) có đủ đơn Đang xử lý & Đang giao để test UI
        await EnsureDemoCustomerLiveOrdersAsync(db, userManager);
    }

    private static async Task EnsureDemoCustomerLiveOrdersAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        var demoCustomer = await userManager.FindByEmailAsync("customer@foodorder.local");
        if (demoCustomer == null) return;

        var hasDelivering = await db.Orders.AnyAsync(o => o.CustomerId == demoCustomer.Id && o.Status == OrderStatus.Delivering);
        if (hasDelivering) return;

        var approvedRests = await db.Restaurants
            .Include(r => r.MenuItems.Where(m => !m.IsDeleted && m.ApprovalStatus == FoodApprovalStatus.Approved && m.IsAvailable))
            .Where(r => r.Status == RestaurantStatus.Approved)
            .OrderBy(r => r.Id)
            .Take(3)
            .ToListAsync();
        if (approvedRests.Count == 0) return;

        var driver = await db.DriverProfiles.AsNoTracking().OrderBy(d => d.Id).FirstOrDefaultAsync();
        var nowUtc = DateTime.UtcNow;

        var livePlans = new (int RestIdx, OrderStatus Status, int MinsAgo, bool WithDriver, string Note)[]
        {
            (0, OrderStatus.Delivering, 18, true, "Giao ở sảnh lễ tân gọi mình xuống nhận nhé!"),
            (1 % approvedRests.Count, OrderStatus.Preparing, 10, false, "Ít hành lá, cho thêm tương ớt riêng"),
            (2 % approvedRests.Count, OrderStatus.Placed, 3, false, "Ít đá, 70% đường giúp mình")
        };

        int seq = 1;
        foreach (var plan in livePlans)
        {
            var rest = approvedRests[plan.RestIdx];
            var items = rest.MenuItems.Take(2).ToList();
            if (items.Count == 0) continue;

            var subTotal = items.Sum(m => m.Price);
            var deliveryFee = 15000m;
            var created = nowUtc.AddMinutes(-plan.MinsAgo);

            var order = new Order
            {
                OrderCode = $"FODEMO{DateTime.Today:yyMMdd}{seq:D2}",
                CustomerId = demoCustomer.Id,
                RestaurantId = rest.Id,
                DriverId = plan.WithDriver ? driver?.Id : null,
                DeliveryAddress = "88 Nguyễn Huệ, Phường Bến Nghé, Quận 1, TP.HCM",
                DeliveryLatitude = 10.7745,
                DeliveryLongitude = 106.7032,
                Note = plan.Note,
                SubTotal = subTotal,
                DeliveryFee = deliveryFee,
                DiscountAmount = 0m,
                TotalAmount = subTotal + deliveryFee,
                PaymentMethod = plan.Status == OrderStatus.Delivering ? PaymentMethod.OnlineSandbox : PaymentMethod.CashOnDelivery,
                PaymentStatus = plan.Status == OrderStatus.Delivering ? PaymentStatus.Paid : PaymentStatus.Pending,
                Status = plan.Status,
                CreatedAt = created,
                UpdatedAt = plan.Status == OrderStatus.Placed ? null : created.AddMinutes(4),
                DriverAssignedAt = plan.WithDriver ? created.AddMinutes(8) : null
            };

            foreach (var m in items)
            {
                order.OrderItems.Add(new OrderItem
                {
                    MenuItemId = m.Id,
                    Quantity = 1,
                    UnitPrice = m.Price
                });
            }

            db.Orders.Add(order);
            seq++;
        }

        await db.SaveChangesAsync();
    }

    private static async Task SeedRichCatalogForAllRestaurantsAsync(ApplicationDbContext db)
    {
        var restaurants = await db.Restaurants.OrderBy(r => r.Id).ToListAsync();
        if (restaurants.Count == 0) return;

        // Kho món đa dạng theo nhóm ẩm thực + các món phổ biến có thể xuất hiện ở nhiều quán để test tìm kiếm kiểu GrabFood
        var comMenu = new (string Group, string Name, string Desc, decimal Price, string Img)[]
        {
            ("main", "Cơm Tấm Sườn Bì Chả Đặc Biệt", "Sườn nướng mật ong than hoa, bì sợi giòn, chả trứng hấp béo thơm.", 58000m, "/images/menu/com-tam.jpg"),
            ("main", "Cơm Sườn Cốt Lết Nướng Trứng Ốp La", "Sườn cốt lết ướp đậm đà nướng xém cạnh kèm trứng lòng đào.", 52000m, "/images/menu/com-van-phong.jpg"),
            ("main", "Cơm Gà Xối Mỡ Da Giòn", "Đùi gà góc tư chiên giòn rụm ăn kèm cơm chiên đỏ tơi hạt.", 55000m, "/images/sarab/menu/1.jpg"),
            ("main", "Cơm Ba Rọi Kho Tiêu Trứng Chiên", "Ba rọi kho tiêu sánh đậm vị nhà làm kèm rau củ luộc.", 48000m, "/images/menu/com-van-phong.jpg"),
            ("main", "Cơm Bò Lúc Lắc Khoai Tây", "Bò Mỹ xào lửa lớn mềm mọng cùng ớt chuông và sốt tiêu đen.", 68000m, "/images/sarab/menu/3.jpg"),
            ("side", "Canh Rong Biển Thịt Bằm", "Canh nóng thanh mát nấu cùng thịt nạc băm và gừng sợi.", 18000m, "/images/menu/pho.jpg"),
            ("side", "Chả Trứng Hấp Nóng (Phần Thêm)", "Chả trứng thịt bằm nấm mèo hấp mềm béo.", 20000m, "/images/sarab/menu/2.jpg"),
            ("drink", "Trà Đào Cam Sả Mát Lạnh", "Trà ủ tươi hương sả thơm mát, đào miếng giòn ngọt.", 28000m, "/images/menu/tra-sua.jpg"),
            ("drink", "Cà Phê Sữa Đá Sài Gòn", "Cà phê phin đậm đà pha sữa đặc thơm béo.", 25000m, "/images/menu/cafe.jpg")
        };

        var bunPhoMenu = new (string Group, string Name, string Desc, decimal Price, string Img)[]
        {
            ("main", "Phở Bò Tái Nạm Gầu Đặc Biệt", "Nước dùng ninh xương 12 giờ thanh ngọt, thịt bò mềm thơm.", 59000m, "/images/menu/pho.jpg"),
            ("main", "Bún Bò Huế Giò Heo Chả Cua", "Chuẩn vị cố đô thơm mùi sả và mắm ruốc, đầy đặn giò chả.", 56000m, "/images/menu/bun-bo-hue.jpg"),
            ("main", "Bún Thịt Nướng Chả Giò Rế", "Thịt nướng sả than hoa, chả giò giòn rụm và nước mắm chua ngọt.", 49000m, "/images/menu/bun-thit-nuong.jpg"),
            ("main", "Phở Bò Viên Gân Sợi Mềm", "Bò viên giòn sần sật hòa quyện nước dùng đậm đà.", 52000m, "/images/menu/pho.jpg"),
            ("main", "Mì Trộn Xá Xíu Trứng Lòng Đào", "Mì trứng trộn sốt dầu hào béo thơm kèm xá xíu mềm.", 46000m, "/images/menu/mi-tron.jpg"),
            ("side", "Quẩy Giòn & Trứng Chần", "Bánh quẩy nóng giòn ăn kèm trứng gà chần béo bùi.", 18000m, "/images/sarab/menu/4.jpg"),
            ("side", "Chả Giò Hải Sản Chiên Giòn (4 cuốn)", "Chả giò cuốn tôm thịt rán vàng giòn tan.", 35000m, "/images/sarab/menu/2.jpg"),
            ("drink", "Trà Tắc Mật Ong Giải Nhiệt", "Tắc tươi thơm lừng pha mật ong nguyên chất mát lạnh.", 22000m, "/images/menu/nuoc-ngot.jpg"),
            ("drink", "Trà Đào Cam Sả Mát Lạnh", "Trà đào hương cam sả thanh mát giải ngán bữa ăn.", 29000m, "/images/menu/tra-sua.jpg")
        };

        var fastFoodMenu = new (string Group, string Name, string Desc, decimal Price, string Img)[]
        {
            ("main", "Burger Bò Phô Mai Kép", "2 lớp bò nướng lửa thơm lừng phủ phô mai Cheddar tan chảy.", 65000m, "/images/sarab/menu/1.jpg"),
            ("main", "Gà Rán Sốt Cay Hàn Quốc (3 miếng)", "Gà chiên vỏ giòn áo sốt gochujang cay ngọt hấp dẫn.", 62000m, "/images/sarab/menu/5.jpg"),
            ("main", "Mì Ý Sốt Bò Bằm Phô Mai", "Mì Ý dai chuẩn kết hợp sốt cà chua bò bằm phủ Parmesan.", 55000m, "/images/menu/mi-y.jpg"),
            ("main", "Pizza Hải Sản Phô Mai Size M", "Đế bánh nướng giòn phủ tôm mực tươi và phô mai Mozzarella.", 89000m, "/images/sarab/menu/6.jpg"),
            ("main", "Cơm Gà Rán Giòn Sốt Phô Mai", "Cơm nóng ăn kèm ức gà chiên giòn rưới sốt phô mai béo.", 49000m, "/images/menu/com-van-phong.jpg"),
            ("side", "Khoai Tây Chiên Lắc Phô Mai", "Khoai tây cắt sợi chiên vàng rụm lắc bột phô mai mặn ngọt.", 32000m, "/images/sarab/menu/3.jpg"),
            ("side", "Gà Viên Popcorn Sốt Tương Ớt", "Gà viên giòn tan chấm tương ớt mayonnaise béo ngậy.", 36000m, "/images/sarab/menu/4.jpg"),
            ("drink", "Coca-Cola / Pepsi Tươi Ly Lớn", "Nước ngọt có ga mát lạnh kèm đá viên.", 20000m, "/images/menu/nuoc-ngot.jpg"),
            ("drink", "Trà Sữa Trân Châu Đường Đen", "Trà sữa béo thơm kết hợp trân châu đường đen dẻo mềm.", 38000m, "/images/menu/tra-sua.jpg")
        };

        var drinkMenu = new (string Group, string Name, string Desc, decimal Price, string Img)[]
        {
            ("main", "Trà Sữa Trân Châu Đường Đen", "Sữa tươi thanh trùng hòa quyện trân châu nấu đường đen 3 giờ.", 42000m, "/images/menu/tra-sua.jpg"),
            ("main", "Trà Sữa Oolong Kem Cheese", "Trà Oolong rang đậm hương phủ lớp kem phô mai mặn béo mịn.", 45000m, "/images/menu/tra-sua.jpg"),
            ("main", "Trà Đào Cam Sả Mát Lạnh", "Trà đen ủ tươi cùng đào ngâm giòn, cam vàng và sả đập dập.", 38000m, "/images/menu/nuoc-ngot.jpg"),
            ("main", "Cà Phê Sữa Đá Sài Gòn", "Cà phê Robusta rang mộc đậm đà hòa sữa đặc ngọt dịu.", 29000m, "/images/menu/cafe.jpg"),
            ("main", "Bạc Xỉu Kem Muối Biển", "Sữa tươi cà phê béo nhẹ phủ lớp kem muối đánh bông.", 36000m, "/images/menu/cafe.jpg"),
            ("main", "Trà Vải Hoa Hồng Hạt Chia", "Vải thiều mọng nước kết hợp trà hoa hồng thơm thanh.", 39000m, "/images/menu/nuoc-ngot.jpg"),
            ("side", "Bánh Mì Chảo / Mì Trộn Trứng Lòng Đào", "Món ăn nhẹ đậm vị chống đói buổi chiều cùng trà sữa.", 42000m, "/images/menu/mi-tron.jpg"),
            ("side", "Gà Rán Viên Lắc Phô Mai", "Ăn vặt giòn rụm nhâm nhi cùng hội bạn.", 35000m, "/images/sarab/menu/5.jpg"),
            ("side", "Bánh Croissant Trứng Muối", "Bánh sừng bò ngàn lớp nướng giòn nhân sốt trứng muối tan chảy.", 34000m, "/images/sarab/menu/2.jpg")
        };

        foreach (var rest in restaurants)
        {
            var existingItems = await db.MenuItems
                .Where(m => m.RestaurantId == rest.Id && !m.IsDeleted)
                .ToListAsync();

            var approvedAvailCount = existingItems.Count(m => m.ApprovalStatus == FoodApprovalStatus.Approved && m.IsAvailable);
            if (approvedAvailCount >= 7)
            {
                continue;
            }

            var existingCats = await db.Categories
                .Where(c => c.RestaurantId == rest.Id)
                .OrderBy(c => c.DisplayOrder)
                .ToListAsync();

            var catMain = existingCats.FirstOrDefault()
                          ?? new Category { RestaurantId = rest.Id, Name = "Món đặc trưng", DisplayOrder = 1 };
            if (catMain.Id == 0) db.Categories.Add(catMain);

            var catSide = existingCats.FirstOrDefault(c => c.Name.Contains("kèm") || c.Name.Contains("Ăn vặt") || c.DisplayOrder == 2)
                          ?? new Category { RestaurantId = rest.Id, Name = "Món ăn kèm & Ăn vặt", DisplayOrder = 2 };
            if (catSide.Id == 0) db.Categories.Add(catSide);

            var catDrink = existingCats.FirstOrDefault(c => c.Name.Contains("uống") || c.Name.Contains("Trà") || c.DisplayOrder == 3)
                           ?? new Category { RestaurantId = rest.Id, Name = "Đồ uống mát lạnh", DisplayOrder = 3 };
            if (catDrink.Id == 0) db.Categories.Add(catDrink);

            await db.SaveChangesAsync();

            var cuisineLower = (rest.CuisineType ?? string.Empty).ToLowerInvariant();
            var catalog = cuisineLower switch
            {
                var c when c.Contains("trà") || c.Contains("uống") || c.Contains("cà phê") => drinkMenu,
                var c when c.Contains("nhanh") || c.Contains("burger") || c.Contains("gà") => fastFoodMenu,
                var c when c.Contains("bún") || c.Contains("phở") => bunPhoMenu,
                _ => comMenu
            };

            var existingNames = existingItems.Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var priceOffset = ((rest.Id % 4) - 1) * 2000m; // Chênh lệch nhẹ giữa các quán để test lọc giá tự nhiên hơn

            foreach (var d in catalog)
            {
                if (existingNames.Contains(d.Name)) continue;

                var catId = d.Group switch
                {
                    "side" => catSide.Id,
                    "drink" => catDrink.Id,
                    _ => catMain.Id
                };

                var item = new MenuItem
                {
                    RestaurantId = rest.Id,
                    CategoryId = catId,
                    Name = d.Name,
                    Description = d.Desc,
                    Price = Math.Max(15000m, d.Price + priceOffset),
                    ImageUrl = d.Img,
                    IsAvailable = true,
                    ApprovalStatus = FoodApprovalStatus.Approved,
                    AverageRating = Math.Round(4.4 + ((rest.Id + d.Name.Length) % 6) * 0.1, 1),
                    CreatedAt = DateTime.UtcNow.AddDays(-14)
                };
                db.MenuItems.Add(item);
                existingNames.Add(d.Name);
            }

            await db.SaveChangesAsync();
        }

        // Bổ sung tùy chọn mẫu cho các món mới tạo nếu chưa có
        var newItemsWithoutOptions = await db.MenuItems
            .Where(m => !m.IsDeleted && m.ApprovalStatus == FoodApprovalStatus.Approved && !m.Options.Any())
            .Take(80)
            .ToListAsync();
        foreach (var m in newItemsWithoutOptions)
        {
            db.MenuOptions.AddRange(
                new MenuOption { MenuItemId = m.Id, Name = "Size Lớn (+30% phần ăn)", AdditionalPrice = 10000m, IsAvailable = true },
                new MenuOption { MenuItemId = m.Id, Name = "Thêm topping đặc biệt", AdditionalPrice = 8000m, IsAvailable = true },
                new MenuOption { MenuItemId = m.Id, Name = "Ít cay / Ít ngọt", AdditionalPrice = 0m, IsAvailable = true }
            );
        }

        // Bổ sung Voucher ưu đãi để các thẻ quán hiển thị deal giống GrabFood
        var now = DateTime.UtcNow;
        var hasActiveVouchers = await db.Vouchers.AnyAsync(v => v.IsActive && v.EndDate >= now);
        if (!hasActiveVouchers)
        {
            var approvedIds = restaurants.Where(r => r.Status == RestaurantStatus.Approved).Select(r => r.Id).ToList();
            db.Vouchers.Add(new Voucher
            {
                Code = "FOODORDER15",
                Description = "Giảm 15.000đ cho đơn từ 89.000đ",
                DiscountType = VoucherDiscountType.FixedAmount,
                DiscountValue = 15000m,
                MinOrderAmount = 89000m,
                StartDate = now.AddDays(-10),
                EndDate = now.AddMonths(3),
                UsageLimit = 500,
                IsActive = true,
                RestaurantId = null
            });

            for (int i = 0; i < Math.Min(approvedIds.Count, 6); i++)
            {
                var rid = approvedIds[i];
                var isPct = i % 2 == 1;
                db.Vouchers.Add(new Voucher
                {
                    Code = $"DEALQ{rid:D2}",
                    Description = isPct ? "Giảm 20% món ngon hôm nay" : $"Giảm {14000 + i * 3000:N0}đ cho đơn từ 99.000đ",
                    DiscountType = isPct ? VoucherDiscountType.Percentage : VoucherDiscountType.FixedAmount,
                    DiscountValue = isPct ? 20m : 14000m + i * 3000m,
                    MaxDiscountAmount = isPct ? 30000m : null,
                    MinOrderAmount = 89000m + (i % 3) * 10000m,
                    StartDate = now.AddDays(-5),
                    EndDate = now.AddMonths(2),
                    UsageLimit = 200,
                    IsActive = true,
                    RestaurantId = rid
                });
            }
        }

        await db.SaveChangesAsync();
    }

    private static async Task SeedOwnerDashboardDemoAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        var customerEmails = new[]
        {
            "customer@foodorder.local",
            "customer1@foodorder.local",
            "customer2@foodorder.local",
            "customer3@foodorder.local",
            "customer4@foodorder.local",
            "customer5@foodorder.local"
        };

        var customers = await db.Users.AsNoTracking()
            .Where(u => u.Email != null && customerEmails.Contains(u.Email))
            .OrderBy(u => u.Email)
            .ToListAsync();
        if (customers.Count == 0)
        {
            return;
        }

        var drivers = await db.DriverProfiles.AsNoTracking().OrderBy(d => d.Id).ToListAsync();
        var targetOwnerEmails = new[] { "owner@foodorder.local", "owner1@foodorder.local" };

        foreach (var ownerEmail in targetOwnerEmails)
        {
            var owner = await userManager.FindByEmailAsync(ownerEmail);
            if (owner == null)
            {
                continue;
            }

            var restaurant = await db.Restaurants
                .Where(r => r.OwnerId == owner.Id)
                .OrderBy(r => r.Id)
                .FirstOrDefaultAsync();
            if (restaurant == null)
            {
                continue;
            }

            // Đảm bảo quán có đủ thông tin hiển thị sinh động trên Dashboard
            if (restaurant.AverageRating <= 0)
            {
                restaurant.AverageRating = 4.8;
                restaurant.TotalReviews = 46;
            }

            // Bổ sung danh mục & thực đơn mẫu nếu quán có ít hơn 4 món
            var existingItems = await db.MenuItems
                .Where(m => m.RestaurantId == restaurant.Id && !m.IsDeleted)
                .OrderBy(m => m.Id)
                .ToListAsync();

            if (existingItems.Count < 4)
            {
                var catMain = await db.Categories.FirstOrDefaultAsync(c => c.RestaurantId == restaurant.Id && c.DisplayOrder == 1)
                              ?? new Category { RestaurantId = restaurant.Id, Name = "Cơm tấm đặc biệt", DisplayOrder = 1 };
                if (catMain.Id == 0) db.Categories.Add(catMain);

                var catSide = await db.Categories.FirstOrDefaultAsync(c => c.RestaurantId == restaurant.Id && c.Name == "Món ăn kèm")
                              ?? new Category { RestaurantId = restaurant.Id, Name = "Món ăn kèm", DisplayOrder = 2 };
                if (catSide.Id == 0) db.Categories.Add(catSide);

                var catDrink = await db.Categories.FirstOrDefaultAsync(c => c.RestaurantId == restaurant.Id && c.Name == "Đồ uống mát lạnh")
                               ?? new Category { RestaurantId = restaurant.Id, Name = "Đồ uống mát lạnh", DisplayOrder = 3 };
                if (catDrink.Id == 0) db.Categories.Add(catDrink);

                await db.SaveChangesAsync();

                var existingNames = existingItems.Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var starterDishes = new (Category Cat, string Name, string Desc, decimal Price, string Img, bool Avail, FoodApprovalStatus Status, string? RejectReason)[]
                {
                    (catMain, "Cơm Tấm Sườn Bì Chả Đặc Biệt", "Sườn cốt lết nướng mật ong than hoa, bì sợi giòn, chả trứng hấp thơm béo kèm đồ chua.", 58000m, "/images/menu/com-tam.jpg", true, FoodApprovalStatus.Approved, null),
                    (catMain, "Cơm Sườn Nướng Mật Ong Trứng Ốp La", "Sườn nướng đậm đà cùng trứng ốp la lòng đào béo ngậy và mỡ hành.", 52000m, "/images/menu/com-van-phong.jpg", true, FoodApprovalStatus.Approved, null),
                    (catMain, "Cơm Gà Xối Mỡ Da Giòn", "Đùi gà góc tư xối mỡ vàng rụm, cơm chiên đỏ tơi hạt kèm sốt mắm tỏi.", 55000m, "/images/sarab/menu/1.jpg", true, FoodApprovalStatus.Approved, null),
                    (catMain, "Cơm Ba Rọi Nướng Ngũ Vị", "Thịt ba rọi ướp ngũ vị nướng xém cạnh, ăn kèm dưa leo và canh rong biển.", 49000m, "/images/menu/bun-thit-nuong.jpg", true, FoodApprovalStatus.Approved, null),
                    (catSide, "Canh Khổ Qua Nhồi Thịt", "Khổ qua hầm mềm thanh mát, nhân thịt nạc băm nấm mèo đậm đà.", 22000m, "/images/menu/pho.jpg", true, FoodApprovalStatus.Approved, null),
                    (catDrink, "Trà Đào Cam Sả Mát Lạnh", "Trà ủ tươi hương sả thơm, đào miếng giòn ngọt giải nhiệt buổi trưa.", 28000m, "/images/menu/tra-sua.jpg", true, FoodApprovalStatus.Approved, null),
                    (catSide, "Chả Trứng Hấp Nóng (Phần Thêm)", "Chả trứng thịt bằm bún tàu nấm mèo hấp mềm béo.", 18000m, "/images/sarab/menu/2.jpg", false, FoodApprovalStatus.Approved, null),
                    (catDrink, "Cà Phê Sữa Đá Sài Gòn", "Cà phê phin đậm vị pha sữa đặc thơm béo — món mới chờ duyệt.", 25000m, "/images/menu/cafe.jpg", true, FoodApprovalStatus.Pending, null),
                    (catMain, "Combo Cơm Tấm Đôi Siêu Tiết Kiệm", "2 phần cơm sườn bì chả + 2 trà đào mát lạnh cho cặp đôi hoặc văn phòng.", 145000m, "/images/menu/com-tam.jpg", true, FoodApprovalStatus.Rejected, "Vui lòng cập nhật ảnh chụp thực tế rõ nét hơn cho phần combo.")
                };

                foreach (var d in starterDishes)
                {
                    if (!existingNames.Contains(d.Name))
                    {
                        db.MenuItems.Add(new MenuItem
                        {
                            RestaurantId = restaurant.Id,
                            CategoryId = d.Cat.Id,
                            Name = d.Name,
                            Description = d.Desc,
                            Price = d.Price,
                            ImageUrl = d.Img,
                            IsAvailable = d.Avail,
                            ApprovalStatus = d.Status,
                            RejectionReason = d.RejectReason,
                            SubmittedAt = DateTime.UtcNow.AddDays(-2),
                            AverageRating = 4.7,
                            CreatedAt = DateTime.UtcNow.AddDays(-30)
                        });
                    }
                }
                await db.SaveChangesAsync();

                existingItems = await db.MenuItems
                    .Where(m => m.RestaurantId == restaurant.Id && !m.IsDeleted)
                    .OrderBy(m => m.Id)
                    .ToListAsync();
            }

            // Bổ sung đơn hàng mẫu chỉ khi quán chưa có đơn nào
            if (await db.Orders.AnyAsync(o => o.RestaurantId == restaurant.Id))
            {
                continue;
            }

            var sellableItems = existingItems
                .Where(m => m.ApprovalStatus == FoodApprovalStatus.Approved)
                .ToList();
            if (sellableItems.Count == 0)
            {
                sellableItems = existingItems;
            }
            if (sellableItems.Count == 0)
            {
                continue;
            }

            var todayLocal = DateTime.Today;
            var nowLocal = DateTime.Now;
            var addresses = new[]
            {
                "45 Nguyễn Huệ, Phường Bến Nghé, Quận 1, TP.HCM",
                "128 Lê Lợi, Phường Bến Thành, Quận 1, TP.HCM",
                "86 Võ Văn Tần, Phường 6, Quận 3, TP.HCM",
                "210 Điện Biên Phủ, Phường 7, Quận 3, TP.HCM",
                "52 Nguyễn Thị Minh Khai, Quận 1, TP.HCM",
                "19 Tôn Đức Thắng, Quận 1, TP.HCM"
            };
            var notes = new string?[]
            {
                "Ít cơm, cho thêm nhiều mỡ hành giúp mình nhé",
                "Không hành lá, thêm ớt cắt riêng",
                "Giao ở sảnh lễ tân tòa nhà gọi mình xuống lấy",
                null,
                "Cho thêm 1 bịch nước mắm kẹo",
                null
            };

            // Danh sách lịch trình đơn mẫu (daysAgo, hour, minute, status, weightIndex)
            var orderPlan = new List<(DateTime LocalTime, OrderStatus Status, int SeedIdx)>();
            int seq = 1;

            // A. 10 tháng trước (-11..-1 tháng): tăng trưởng đều theo tháng
            for (int mOffset = 11; mOffset >= 1; mOffset--)
            {
                var monthStart = new DateTime(todayLocal.Year, todayLocal.Month, 1).AddMonths(-mOffset);
                var countInMonth = mOffset <= 3 ? 4 : (mOffset <= 6 ? 3 : 2);
                for (int k = 0; k < countInMonth; k++)
                {
                    var day = Math.Min(26, 4 + k * 6);
                    var hour = (k % 3) switch { 0 => 11 + (seq % 3), 1 => 18 + (seq % 2), _ => 12 };
                    var st = (mOffset % 4 == 0 && k == countInMonth - 1) ? OrderStatus.Cancelled : OrderStatus.Delivered;
                    orderPlan.Add((new DateTime(monthStart.Year, monthStart.Month, day, hour, (seq * 7) % 55, 0), st, seq++));
                }
            }

            // B. Trong 29 ngày qua (từ -26 ngày đến -2 ngày), phủ kín 30 ngày & 7 ngày
            var recentDays = new[] { 25, 22, 19, 17, 14, 12, 10, 8, 6, 5, 5, 4, 3, 3, 2, 2 };
            var recentHours = new[] { 11, 12, 18, 19, 12, 13, 18, 20, 11, 12, 18, 19, 11, 17, 12, 19 };
            for (int i = 0; i < recentDays.Length; i++)
            {
                var d = todayLocal.AddDays(-recentDays[i]);
                var st = (i == 4 || i == 11) ? OrderStatus.Cancelled : OrderStatus.Delivered;
                orderPlan.Add((new DateTime(d.Year, d.Month, d.Day, recentHours[i], (i * 11) % 55, 0), st, seq++));
            }

            // C. Hôm qua (2 đơn giao thành công -> tạo mốc so sánh doanh thu hôm nay vs hôm qua)
            var yest = todayLocal.AddDays(-1);
            orderPlan.Add((new DateTime(yest.Year, yest.Month, yest.Day, 11, 45, 0), OrderStatus.Delivered, seq++));
            orderPlan.Add((new DateTime(yest.Year, yest.Month, yest.Day, 18, 30, 0), OrderStatus.Delivered, seq++));

            // D. Hôm nay: 4 đơn đã giao + 1 đang giao + 1 đang chuẩn bị + 1 đã nhận + 2 đơn mới chờ nhận + 1 hủy
            var baseHour = Math.Max(8, nowLocal.Hour);
            orderPlan.Add((todayLocal.AddHours(Math.Min(8, baseHour)).AddMinutes(15), OrderStatus.Delivered, seq++));
            orderPlan.Add((todayLocal.AddHours(Math.Min(9, baseHour)).AddMinutes(30), OrderStatus.Delivered, seq++));
            orderPlan.Add((todayLocal.AddHours(Math.Min(10, baseHour)).AddMinutes(10), OrderStatus.Delivered, seq++));
            orderPlan.Add((nowLocal.AddMinutes(-55), OrderStatus.Delivered, seq++));
            orderPlan.Add((nowLocal.AddMinutes(-42), OrderStatus.Cancelled, seq++));
            orderPlan.Add((nowLocal.AddMinutes(-28), OrderStatus.Delivering, seq++));
            orderPlan.Add((nowLocal.AddMinutes(-20), OrderStatus.Preparing, seq++));
            orderPlan.Add((nowLocal.AddMinutes(-14), OrderStatus.Accepted, seq++));
            orderPlan.Add((nowLocal.AddMinutes(-9), OrderStatus.Placed, seq++));
            orderPlan.Add((nowLocal.AddMinutes(-3), OrderStatus.Placed, seq++));

            int orderNum = 1;
            foreach (var plan in orderPlan)
            {
                var createdLocal = plan.LocalTime > nowLocal ? nowLocal.AddMinutes(-2) : plan.LocalTime;
                var createdUtc = DateTime.SpecifyKind(createdLocal, DateTimeKind.Local).ToUniversalTime();
                var cust = customers[plan.SeedIdx % customers.Count];
                var driver = (plan.Status is OrderStatus.Delivering or OrderStatus.Delivered && drivers.Count > 0)
                    ? drivers[plan.SeedIdx % drivers.Count]
                    : null;

                // Chọn 1-3 món theo trọng số để biểu đồ Top món bán chạy phân tầng rõ rệt
                var primaryIdx = (plan.SeedIdx % 10) switch
                {
                    0 or 1 or 2 or 3 => 0,
                    4 or 5 => Math.Min(1, sellableItems.Count - 1),
                    6 or 7 => Math.Min(2, sellableItems.Count - 1),
                    8 => Math.Min(3, sellableItems.Count - 1),
                    _ => Math.Min(5, sellableItems.Count - 1)
                };

                var picked = new List<(MenuItem Item, int Qty)>
                {
                    (sellableItems[primaryIdx], (plan.SeedIdx % 3 == 0) ? 2 : 1)
                };

                if (sellableItems.Count > 2 && plan.SeedIdx % 2 == 0)
                {
                    var secondIdx = (primaryIdx + 1 + (plan.SeedIdx % 2)) % sellableItems.Count;
                    if (secondIdx != primaryIdx)
                    {
                        picked.Add((sellableItems[secondIdx], 1));
                    }
                }
                if (sellableItems.Count > 4 && plan.SeedIdx % 3 == 1)
                {
                    var drinkIdx = sellableItems.Count - 1;
                    if (picked.All(p => p.Item.Id != sellableItems[drinkIdx].Id))
                    {
                        picked.Add((sellableItems[drinkIdx], 2));
                    }
                }

                var subTotal = picked.Sum(p => p.Item.Price * p.Qty);
                var deliveryFee = 15000m;
                var discount = (subTotal >= 120000m) ? 10000m : 0m;
                var payMethod = plan.SeedIdx % 2 == 0 ? PaymentMethod.OnlineSandbox : PaymentMethod.CashOnDelivery;
                var payStatus = plan.Status switch
                {
                    OrderStatus.Delivered => PaymentStatus.Paid,
                    OrderStatus.Cancelled => payMethod == PaymentMethod.OnlineSandbox ? PaymentStatus.Refunded : PaymentStatus.Failed,
                    _ => payMethod == PaymentMethod.OnlineSandbox ? PaymentStatus.Paid : PaymentStatus.Pending
                };

                var order = new Order
                {
                    OrderCode = $"FO{restaurant.Id:D2}{createdLocal:yyMMdd}{orderNum:D3}",
                    CustomerId = cust.Id,
                    RestaurantId = restaurant.Id,
                    DriverId = driver?.Id,
                    DeliveryAddress = addresses[plan.SeedIdx % addresses.Length],
                    DeliveryLatitude = 10.7769 + (plan.SeedIdx % 5) * 0.002,
                    DeliveryLongitude = 106.7009 + (plan.SeedIdx % 5) * 0.002,
                    Note = notes[plan.SeedIdx % notes.Length],
                    SubTotal = subTotal,
                    DeliveryFee = deliveryFee,
                    DiscountAmount = discount,
                    TotalAmount = subTotal + deliveryFee - discount,
                    PaymentMethod = payMethod,
                    PaymentStatus = payStatus,
                    Status = plan.Status,
                    CreatedAt = createdUtc,
                    UpdatedAt = plan.Status == OrderStatus.Placed ? null : createdUtc.AddMinutes(8),
                    DriverAssignedAt = driver != null ? createdUtc.AddMinutes(10) : null,
                    DeliveredAt = plan.Status == OrderStatus.Delivered ? createdUtc.AddMinutes(28) : null
                };

                foreach (var p in picked)
                {
                    order.OrderItems.Add(new OrderItem
                    {
                        MenuItemId = p.Item.Id,
                        Quantity = p.Qty,
                        UnitPrice = p.Item.Price
                    });
                }

                db.Orders.Add(order);
                orderNum++;
            }

            await db.SaveChangesAsync();
        }
    }
}

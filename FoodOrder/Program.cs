using FoodOrder.Data;
using FoodOrder.Hubs;
using FoodOrder.Models.Entities;
using FoodOrder.Repositories;
using FoodOrder.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

// Add DbContext with SQL Server (Code First)
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Add ASP.NET Core Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 6;
    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.Zero;
});

// Add services to the container.
// Đường dẫn trang đăng nhập / từ chối truy cập (AccountController)
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

builder.Services.AddControllersWithViews();

// Session: lưu giỏ hàng của khách (bộ nhớ trong của server)
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.Name = ".FoodOrder.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICartService, SessionCartService>();
builder.Services.AddScoped<IMenuItemRepository, MenuItemRepository>();
builder.Services.AddScoped<IRestaurantCertificationRepository, RestaurantCertificationRepository>();
builder.Services.AddScoped<IMenuItemApprovalService, MenuItemApprovalService>();
builder.Services.AddScoped<IRestaurantCertificationService, RestaurantCertificationService>();
builder.Services.AddScoped<IEmailNotificationService, EmailNotificationService>();
builder.Services.AddScoped<IDriverDispatchService, DriverDispatchService>();
builder.Services.AddScoped<IReportExportService, ReportExportService>();
builder.Services.AddSignalR();

var app = builder.Build();

// Development: tự tạo / cập nhật database theo các migration khi chạy app,
// không cần chạy Update-Database thủ công.
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    // Chống lỗi 1801 (Database already exists) khi SQL Server vừa khởi động lại sau khi mở máy
    for (var attempt = 1; attempt <= 3; attempt++)
    {
        try
        {
            if (!db.Database.CanConnect() || db.Database.GetPendingMigrations().Any())
            {
                db.Database.Migrate();
            }
            break;
        }
        catch (SqlException ex) when (attempt < 3 && (ex.Number == 1801 || ex.Number == 4060 || ex.Number == -2))
        {
            SqlConnection.ClearAllPools();
            await Task.Delay(1500);
        }
    }

    // Tạo quyền + tài khoản + dữ liệu mẫu (xem Data/DevDataSeeder.cs)
    await DevDataSeeder.SeedAsync(scope.ServiceProvider);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

// MapStaticAssets chỉ phục vụ file có lúc build; ảnh người dùng tải lên lúc chạy
// (wwwroot/uploads) cần UseStaticFiles để truy cập được.
app.UseStaticFiles();

app.UseRouting();

app.UseSession();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Admin}/{action=Users}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.MapHub<OrderTrackingHub>("/hubs/tracking");

app.Run();

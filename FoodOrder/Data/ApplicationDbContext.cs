using FoodOrder.Models.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<DriverProfile> DriverProfiles => Set<DriverProfile>();
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<MenuOption> MenuOptions => Set<MenuOption>();
    public DbSet<Voucher> Vouchers => Set<Voucher>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<RestaurantCertification> RestaurantCertifications => Set<RestaurantCertification>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // ApplicationUser
        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.FullName).HasMaxLength(150).IsRequired();
            entity.Property(u => u.Address).HasMaxLength(300);
            entity.Property(u => u.AvatarUrl).HasMaxLength(500);
        });

        // DriverProfile (1-1 with ApplicationUser)
        builder.Entity<DriverProfile>(entity =>
        {
            entity.HasKey(d => d.Id);
            entity.Property(d => d.VehicleType).HasMaxLength(50).IsRequired();
            entity.Property(d => d.LicensePlate).HasMaxLength(30).IsRequired();
            entity.Property(d => d.WalletBalance).HasColumnType("decimal(18,2)");

            entity.HasIndex(d => d.UserId).IsUnique();
            entity.HasOne(d => d.User)
                .WithOne(u => u.DriverProfile)
                .HasForeignKey<DriverProfile>(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Restaurant (1-n with ApplicationUser Owner)
        builder.Entity<Restaurant>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Name).HasMaxLength(200).IsRequired();
            entity.Property(r => r.Description).HasMaxLength(1000);
            entity.Property(r => r.Address).HasMaxLength(300).IsRequired();
            entity.Property(r => r.Area).HasMaxLength(100).IsRequired();
            entity.Property(r => r.CuisineType).HasMaxLength(100).IsRequired();
            entity.Property(r => r.Phone).HasMaxLength(20).IsRequired();
            entity.Property(r => r.ImageUrl).HasMaxLength(500);
            entity.Property(r => r.OpeningHours).HasMaxLength(100);

            entity.HasOne(r => r.Owner)
                .WithMany(u => u.OwnedRestaurants)
                .HasForeignKey(r => r.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Category (1-n with Restaurant)
        builder.Entity<Category>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Name).HasMaxLength(100).IsRequired();

            entity.HasOne(c => c.Restaurant)
                .WithMany(r => r.Categories)
                .HasForeignKey(c => c.RestaurantId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // MenuItem (1-n with Restaurant & Category)
        builder.Entity<MenuItem>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Name).HasMaxLength(200).IsRequired();
            entity.Property(m => m.Description).HasMaxLength(1000);
            entity.Property(m => m.Price).HasPrecision(18, 2);
            entity.Property(m => m.ImageUrl).HasMaxLength(500);
            entity.Property(m => m.ApprovedBy).HasMaxLength(256);
            entity.Property(m => m.ReviewedByAdminId).HasMaxLength(450);
            entity.Property(m => m.RejectionReason).HasMaxLength(500);

            entity.HasOne(m => m.Restaurant)
                .WithMany(r => r.MenuItems)
                .HasForeignKey(m => m.RestaurantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(m => m.Category)
                .WithMany(c => c.MenuItems)
                .HasForeignKey(m => m.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MenuOption (1-n with MenuItem)
        builder.Entity<MenuOption>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.Name).HasMaxLength(150).IsRequired();
            entity.Property(o => o.AdditionalPrice).HasColumnType("decimal(18,2)");

            entity.HasOne(o => o.MenuItem)
                .WithMany(m => m.Options)
                .HasForeignKey(o => o.MenuItemId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Voucher
        builder.Entity<Voucher>(entity =>
        {
            entity.HasKey(v => v.Id);
            entity.Property(v => v.Code).HasMaxLength(50).IsRequired();
            entity.HasIndex(v => v.Code).IsUnique();
            entity.Property(v => v.Description).HasMaxLength(300);
            entity.Property(v => v.DiscountValue).HasColumnType("decimal(18,2)");
            entity.Property(v => v.MaxDiscountAmount).HasColumnType("decimal(18,2)");
            entity.Property(v => v.MinOrderAmount).HasColumnType("decimal(18,2)");

            entity.HasOne(v => v.Restaurant)
                .WithMany(r => r.Vouchers)
                .HasForeignKey(v => v.RestaurantId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Order
        builder.Entity<Order>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.OrderCode).HasMaxLength(50).IsRequired();
            entity.HasIndex(o => o.OrderCode).IsUnique();
            entity.Property(o => o.DeliveryAddress).HasMaxLength(300).IsRequired();
            entity.Property(o => o.Note).HasMaxLength(500);

            entity.Property(o => o.SubTotal).HasColumnType("decimal(18,2)");
            entity.Property(o => o.DeliveryFee).HasColumnType("decimal(18,2)");
            entity.Property(o => o.DiscountAmount).HasColumnType("decimal(18,2)");
            entity.Property(o => o.TotalAmount).HasColumnType("decimal(18,2)");

            entity.HasOne(o => o.Customer)
                .WithMany(u => u.Orders)
                .HasForeignKey(o => o.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o => o.Restaurant)
                .WithMany(r => r.Orders)
                .HasForeignKey(o => o.RestaurantId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o => o.Driver)
                .WithMany(d => d.AssignedOrders)
                .HasForeignKey(o => o.DriverId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(o => o.Voucher)
                .WithMany(v => v.Orders)
                .HasForeignKey(o => o.VoucherId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // OrderItem
        builder.Entity<OrderItem>(entity =>
        {
            entity.HasKey(oi => oi.Id);
            entity.Property(oi => oi.UnitPrice).HasColumnType("decimal(18,2)");
            entity.Property(oi => oi.Note).HasMaxLength(300);

            entity.HasOne(oi => oi.Order)
                .WithMany(o => o.OrderItems)
                .HasForeignKey(oi => oi.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(oi => oi.MenuItem)
                .WithMany(m => m.OrderItems)
                .HasForeignKey(oi => oi.MenuItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Review
        builder.Entity<Review>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Comment).HasMaxLength(1000);

            entity.HasOne(r => r.Order)
                .WithMany(o => o.Reviews)
                .HasForeignKey(r => r.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.Customer)
                .WithMany(u => u.Reviews)
                .HasForeignKey(r => r.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Restaurant)
                .WithMany(rest => rest.Reviews)
                .HasForeignKey(r => r.RestaurantId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(r => r.MenuItem)
                .WithMany(m => m.Reviews)
                .HasForeignKey(r => r.MenuItemId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(r => r.Driver)
                .WithMany(d => d.Reviews)
                .HasForeignKey(r => r.DriverId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        // Notification
        builder.Entity<Notification>(entity =>
        {
            entity.HasKey(n => n.Id);
            entity.Property(n => n.Title).HasMaxLength(200).IsRequired();
            entity.Property(n => n.Message).HasMaxLength(1000).IsRequired();

            entity.HasOne(n => n.User)
                .WithMany(u => u.Notifications)
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // RestaurantCertification
        builder.Entity<RestaurantCertification>(entity =>
        {
            entity.HasKey(rc => rc.Id);
            entity.Property(rc => rc.BusinessLicenseNumber).HasMaxLength(100).IsRequired();
            entity.Property(rc => rc.FoodSafetyCertNumber).HasMaxLength(100).IsRequired();
            entity.Property(rc => rc.DocumentUrl).HasMaxLength(500);
            entity.Property(rc => rc.ReviewedByAdminId).HasMaxLength(450);
            entity.Property(rc => rc.AdminNote).HasMaxLength(500);

            entity.HasOne(rc => rc.Restaurant)
                .WithMany(r => r.Certifications)
                .HasForeignKey(rc => rc.RestaurantId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(rc => rc.ReviewedByAdmin)
                .WithMany()
                .HasForeignKey(rc => rc.ReviewedByAdminId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using MotoShop.Models.Entities;
using MotoShop.Models.Enums;
using MotoShop.Models.ValueObjects;

namespace MotoShop.Data
{
    // Sample data kept in memory while the application runs
    public static class SeedData
    {
        public static List<Brand> Brands { get; } = new List<Brand>
        {
            // Collection initializer: each new Brand { ... } is added to the list
            new Brand { Id = 1, Code = "HONDA", Name = "Honda",
                        Country = "Japan", FoundedYear = 1948 },
            new Brand { Id = 2, Code = "YAMAHA", Name = "Yamaha",
                        Country = "Japan", FoundedYear = 1955 },
            new Brand { Id = 3, Code = "SUZUKI", Name = "Suzuki",
                        Country = "Japan", FoundedYear = 1909 },
            new Brand { Id = 4, Code = "PIAGGIO", Name = "Piaggio",
                        Country = "Italy", FoundedYear = 1884 },
            new Brand { Id = 5, Code = "SYM", Name = "SYM",
                        Country = "Taiwan", FoundedYear = 1954 },
        };

        public static List<Category> Categories { get; } = new List<Category>
        {
            // Enum values instead of text; category 3 has no description (null)
            new Category
            {
                Id = 1, Name = "Underbone",
                Transmission = TransmissionType.SemiAutomatic,
                Description = "Fuel-efficient bikes for daily commuting"
            },
            new Category
            {
                Id = 2, Name = "Scooter",
                Transmission = TransmissionType.Automatic,
                Description = "Easy-to-ride city scooters"
            },
            new Category
            {
                Id = 3, Name = "Premium Scooter",
                Transmission = TransmissionType.Automatic
            },
            new Category
            {
                Id = 4, Name = "Sport",
                Transmission = TransmissionType.Manual,
                Description = "Manual-clutch bikes with sporty performance"
            },
        };

        public static List<Motorbike> Motorbikes { get; } = new List<Motorbike>();

        public static List<Customer> Customers { get; } = new List<Customer>
        {
            // Created through the constructor, so the sample data is validated too
            new Customer("Nguyen Van An", "an.nguyen@gmail.com", "0901234567",
                new DateOnly(1998, 4, 12),
                new Address("12 Nguyen Hue", "Ben Nghe Ward", "Ho Chi Minh City"))
                { Id = 1 },
            new Customer("Tran Thi Bich", "bich.tran@yahoo.com", "0912345678",
                new DateOnly(2001, 10, 3),
                new Address("45 Le Loi", "Ben Thanh Ward", "Ho Chi Minh City"))
                { Id = 2 },
            new Customer("Le Minh Khoa", "khoa.le@outlook.com", "0987654321",
                new DateOnly(1990, 1, 25),
                new Address("8 Tran Phu", "Hai Chau Ward", "Da Nang"))
                { Id = 3 },
        };

        public static List<Order> Orders { get; } = new List<Order>();

        // Static constructor: runs once, after the property initializers above
        static SeedData()
        {
            // id, name, brand, category, cc, price, release date, stock, [discount]
            AddMotorbike(1, "Honda Wave Alpha 110", 1, 1, 109, 18500000m,
                         new DateOnly(2025, 3, 1), 12);
            AddMotorbike(2, "Honda Vision 110", 1, 2, 109, 31500000m,
                         new DateOnly(2025, 8, 15), 8, 5);
            AddMotorbike(3, "Honda SH 160i", 1, 3, 156, 102000000m,
                         new DateOnly(2026, 6, 1), 3);
            AddMotorbike(4, "Yamaha Exciter 155", 2, 4, 155, 48000000m,
                         new DateOnly(2025, 11, 10), 5, 10);
            AddMotorbike(5, "Yamaha Grande", 2, 2, 125, 46000000m,
                         new DateOnly(2026, 2, 20), 6);
            AddMotorbike(6, "Suzuki Raider R150", 3, 4, 147, 51000000m,
                         new DateOnly(2024, 9, 5), 0, 15);
            AddMotorbike(7, "Vespa Sprint 125", 4, 3, 125, 92000000m,
                         new DateOnly(2026, 9, 1), 2);
            AddMotorbike(8, "SYM Elegant 50", 5, 1, 50, 16000000m,
                         new DateOnly(2025, 5, 1), 10);

            // Orders (added in Exercise 5): built with the real methods,
            // so the sample data follows the same rules as real orders
            var order1 = new Order(1, Customers[0],
                                   new DateTime(2026, 11, 2, 9, 30, 0));
            order1.AddItem(Bike(2));
            order1.AddItem(Bike(1));
            order1.Confirm();
            order1.MarkDelivered();                    // order 1: Delivered

            var order2 = new Order(2, Customers[1],
                                   new DateTime(2026, 11, 8, 14, 15, 0));
            order2.AddItem(Bike(3));
            order2.Confirm();                          // order 2: Confirmed

            var order3 = new Order(3, Customers[2],
                                   new DateTime(2026, 11, 15, 10, 0, 0));
            order3.AddItem(Bike(4), 2);                // 2 units of the same motorbike
            order3.Confirm();                          // order 3: Confirmed

            var order4 = new Order(4, Customers[0],
                                   new DateTime(2026, 11, 18, 16, 45, 0));
            order4.AddItem(Bike(5));
            order4.Cancel();                           // order 4: Cancelled

            var order5 = new Order(5, Customers[1],
                                   new DateTime(2026, 11, 22, 11, 20, 0));
            order5.AddItem(Bike(1), 2);
            order5.AddItem(Bike(8));                   // order 5: still Pending

            Orders.AddRange(new[] { order1, order2, order3, order4, order5 });
        }

        // Single: returns the one matching motorbike (throws if there is none)
        private static Motorbike Bike(int id)
        {
            return Motorbikes.Single(m => m.Id == id);
        }

        private static void AddMotorbike(int id, string name,
            int brandId, int categoryId, int engineCapacity, decimal price,
            DateOnly releaseDate, int stock, int discount = 0)
        {
            Brand brand = Brands.Single(b => b.Id == brandId);
            Category category = Categories.Single(c => c.Id == categoryId);

            var bike = new Motorbike
            {
                Id = id,
                Name = name,
                BrandId = brandId,
                Brand = brand,
                CategoryId = categoryId,
                Category = category,
                EngineCapacity = engineCapacity,
                Price = price,
                ReleaseDate = releaseDate
            };

            // Stock and discount have private setters: use the business methods
            if (stock > 0) bike.Restock(stock);
            if (discount > 0) bike.ApplyDiscount(discount);

            // Keep both ends of the relationship in sync (bike.Brand, brand.Motorbikes)
            brand.Motorbikes.Add(bike);
            category.Motorbikes.Add(bike);
            Motorbikes.Add(bike);
        }
    }
}

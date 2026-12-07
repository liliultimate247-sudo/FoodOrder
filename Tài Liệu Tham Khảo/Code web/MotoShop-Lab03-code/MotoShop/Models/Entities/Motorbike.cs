using System;
using System.ComponentModel.DataAnnotations;

namespace MotoShop.Models.Entities
{
    public class Motorbike
    {
        // A named constant instead of a "magic number" inside the code
        public const int MaxDiscountPercent = 50;

        public int Id { get; set; }

        [Display(Name = "Model name")]
        public string Name { get; set; } = string.Empty;

        // Many-to-one: foreign key (stores the link) + navigation (follows the link)
        public int BrandId { get; set; }
        public Brand? Brand { get; set; }

        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        [Display(Name = "Engine (cc)")]
        public int EngineCapacity { get; set; }

        // decimal is exact for money; DataFormatString is applied by DisplayFor
        [Display(Name = "List price")]
        [DisplayFormat(DataFormatString = "{0:N0} VND")]
        public decimal Price { get; set; }

        // DateOnly: a release date has no time of day
        [Display(Name = "Release date")]
        [DisplayFormat(DataFormatString = "{0:dd/MM/yyyy}")]
        public DateOnly ReleaseDate { get; set; }

        // private set: readable everywhere, changed only by the methods of this class
        [Display(Name = "Discount (%)")]
        public int DiscountPercent { get; private set; }

        [Display(Name = "Stock")]
        public int StockQuantity { get; private set; }

        // Added in Lab 3 (Exercise 5): web path of the uploaded image, null if none
        public string? ImageUrl { get; private set; }

        // Computed properties
        // Sale price = list price minus the discount, rounded to whole dong
        [Display(Name = "Sale price")]
        [DisplayFormat(DataFormatString = "{0:N0} VND")]
        public decimal SalePrice
        {
            get { return Math.Round(Price * (100 - DiscountPercent) / 100m, 0); }
        }

        public bool InStock
        {
            get { return StockQuantity > 0; }
        }

        // "New" = released within the last six months
        public bool IsNew
        {
            get
            {
                DateOnly today = DateOnly.FromDateTime(DateTime.Today);
                return ReleaseDate >= today.AddMonths(-6);
            }
        }

        // Business methods: each one checks its input first (guard clause), then acts
        public void ApplyDiscount(int percent)
        {
            // Guard clause: reject invalid input before changing anything
            if (percent < 0 || percent > MaxDiscountPercent)
            {
                throw new ArgumentOutOfRangeException(nameof(percent), percent,
                    $"Discount must be between 0 and {MaxDiscountPercent}%.");
            }
            DiscountPercent = percent;
        }

        public void Restock(int quantity)
        {
            if (quantity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(quantity), quantity,
                    "Quantity must be positive.");
            }
            StockQuantity += quantity;
        }

        public void Sell(int quantity)
        {
            if (quantity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(quantity), quantity,
                    "Quantity must be positive.");
            }

            // Business rule: the stock can never become negative
            if (quantity > StockQuantity)
            {
                throw new InvalidOperationException(
                    $"Only {StockQuantity} unit(s) of {Name} left in stock.");
            }
            StockQuantity -= quantity;
        }

        // Added in Lab 3 (Exercise 5)
        public void ChangeImage(string imageUrl)
        {
            // Only images stored by the shop itself are accepted
            if (string.IsNullOrWhiteSpace(imageUrl)
                || !imageUrl.StartsWith("/images/", StringComparison.Ordinal))
            {
                throw new ArgumentException("The image must be stored under /images/.",
                    nameof(imageUrl));
            }
            ImageUrl = imageUrl;
        }
    }
}

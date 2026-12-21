using FoodOrder.Models.Entities;

namespace FoodOrder.Models.ViewModels;

public class FoodDetailViewModel
{
    public MenuItem MenuItem { get; set; } = null!;
    public Restaurant Restaurant { get; set; } = null!;
    public Category Category { get; set; } = null!;
    public List<MenuOption> AvailableOptions { get; set; } = new();
    public List<Review> Reviews { get; set; } = new();
    public double AverageRating { get; set; }
    public int TotalReviews { get; set; }
    public bool CanReview { get; set; }
    public bool HasReviewed { get; set; }
}

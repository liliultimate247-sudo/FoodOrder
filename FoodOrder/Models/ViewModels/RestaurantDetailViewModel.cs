using FoodOrder.Models.Entities;

namespace FoodOrder.Models.ViewModels;

public class RestaurantDetailViewModel
{
    public Restaurant Restaurant { get; set; } = null!;
    public List<Category> Categories { get; set; } = new();
    public List<MenuItem> MenuItems { get; set; } = new();
}

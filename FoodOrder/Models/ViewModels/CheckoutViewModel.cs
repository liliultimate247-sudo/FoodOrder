using FoodOrder.Models.Cart;
using FoodOrder.Models.Inputs;

namespace FoodOrder.Models.ViewModels;

public class CheckoutViewModel
{
    public CheckoutInput Input { get; set; } = new();
    public ShoppingCart Cart { get; set; } = new();
    public bool RestaurantIsOpen { get; set; } = true;
    public List<string> Warnings { get; set; } = new();
}

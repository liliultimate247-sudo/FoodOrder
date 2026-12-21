using FoodOrder.Models.Cart;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Inputs;

namespace FoodOrder.Models.ViewModels;

public class CheckoutViewModel
{
    public CheckoutInput Input { get; set; } = new();
    public ShoppingCart Cart { get; set; } = new();
    public bool RestaurantIsOpen { get; set; } = true;
    public double RestaurantLatitude { get; set; }
    public double RestaurantLongitude { get; set; }
    public double EstimatedDistanceKm { get; set; }
    public decimal EstimatedDeliveryFee { get; set; } = ShoppingCart.DeliveryFee;
    public decimal DiscountAmount { get; set; }
    public List<Voucher> AvailableVouchers { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

using FoodOrder.Models.Entities;

namespace FoodOrder.Models.ViewModels;

public class HomeSearchViewModel
{
    // Search & Filter inputs
    public string? SearchTerm { get; set; }
    public string? CuisineType { get; set; }
    public string? Area { get; set; }
    public bool? IsOpen { get; set; }

    // Results
    public List<Restaurant> Restaurants { get; set; } = new();
    public List<MenuItem> MenuItems { get; set; } = new();

    // Promotional Banners & Live Showcase Data
    public List<Voucher> ActiveVouchers { get; set; } = new();
    public List<MenuItem> NewDishes { get; set; } = new();
    public List<MenuItem> BudgetDeals { get; set; } = new();
    public int TotalApprovedRestaurants { get; set; }
    public int TotalApprovedDishes { get; set; }

    // Filter options
    public List<string> AvailableCuisines { get; set; } = new();
    public List<string> AvailableAreas { get; set; } = new();

    // Pagination
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 9;
    public int TotalPages { get; set; }
}

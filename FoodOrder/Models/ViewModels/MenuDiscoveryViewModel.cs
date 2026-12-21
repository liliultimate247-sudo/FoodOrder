using FoodOrder.Models.Entities;

namespace FoodOrder.Models.ViewModels;

public class MenuDiscoveryViewModel
{
    public string? Q { get; set; }
    public string? Cuisine { get; set; }
    public string? Area { get; set; }
    public decimal? MaxPrice { get; set; }
    public bool? IsOpen { get; set; }
    public bool? VerifiedOnly { get; set; }
    public string Sort { get; set; } = "relevant";

    public List<string> AvailableCuisines { get; set; } = new();
    public List<string> AvailableAreas { get; set; } = new();
    public List<MenuDiscoveryRestaurantCard> Restaurants { get; set; } = new();

    public int TotalRestaurants { get; set; }
    public int TotalMatchedDishes { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 12;
    public int TotalPages { get; set; }

    public bool HasActiveFilters =>
        !string.IsNullOrWhiteSpace(Q)
        || !string.IsNullOrWhiteSpace(Cuisine)
        || !string.IsNullOrWhiteSpace(Area)
        || MaxPrice.HasValue
        || IsOpen == true
        || VerifiedOnly == true;
}

public class MenuDiscoveryRestaurantCard
{
    public Restaurant Restaurant { get; set; } = null!;
    public bool IsVerified { get; set; }
    public string? VoucherTitle { get; set; }
    public string? VoucherSub { get; set; }
    public decimal MinPrice { get; set; }
    public int MatchedDishCount { get; set; }
    public List<MenuDiscoveryDishItem> Dishes { get; set; } = new();
}

public class MenuDiscoveryDishItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string? ImageUrl { get; set; }
    public string? Description { get; set; }
    public bool IsMatch { get; set; }
}

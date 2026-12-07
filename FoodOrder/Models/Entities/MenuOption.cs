namespace FoodOrder.Models.Entities;

public class MenuOption
{
    public int Id { get; set; }
    public int MenuItemId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal AdditionalPrice { get; set; } = 0m;
    public bool IsAvailable { get; set; } = true;

    // Navigation properties
    public MenuItem MenuItem { get; set; } = null!;
}

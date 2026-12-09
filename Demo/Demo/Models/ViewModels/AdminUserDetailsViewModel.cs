using Demo.Models.Entities;

namespace Demo.Models.ViewModels;

public class AdminUserDetailsViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Address { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Roles { get; set; } = string.Empty;
    public bool IsLockedOut { get; set; }
    public IReadOnlyList<Restaurant> Restaurants { get; set; } = Array.Empty<Restaurant>();
}

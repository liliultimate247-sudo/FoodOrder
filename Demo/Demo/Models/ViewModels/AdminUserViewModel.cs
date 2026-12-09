namespace Demo.Models.ViewModels;

public class AdminUserViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Roles { get; set; } = string.Empty;
    public bool IsLockedOut { get; set; }
    public bool IsCurrentUser { get; set; }
}

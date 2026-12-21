using FoodOrder.Data;
using FoodOrder.Models.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodOrder.ViewComponents;

public class PendingApprovalBadgeViewComponent : ViewComponent
{
    private readonly ApplicationDbContext _context;

    public PendingApprovalBadgeViewComponent(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IViewComponentResult> InvokeAsync(string type = "food")
    {
        var count = type switch
        {
            "cert" => await _context.RestaurantCertifications.CountAsync(c => c.Status == VerificationStatus.Pending),
            "driver" => await _context.DriverProfiles.CountAsync(d => !d.IsApproved && d.User.IsActive),
            "restaurant" => await _context.Restaurants.CountAsync(r => r.Status == RestaurantStatus.PendingApproval),
            _ => await _context.MenuItems.CountAsync(m => !m.IsDeleted && m.ApprovalStatus == FoodApprovalStatus.Pending)
        };

        ViewData["BadgeType"] = type;
        return View(count);
    }
}

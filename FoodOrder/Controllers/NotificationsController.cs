using FoodOrder.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FoodOrder.Models.Entities;

namespace FoodOrder.Controllers;

[Authorize]
public class NotificationsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public NotificationsController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // GET /Notifications?unreadOnly=true
    [HttpGet]
    public async Task<IActionResult> Index(bool unreadOnly = false)
    {
        var userId = _userManager.GetUserId(User);
        var query = _context.Notifications.AsNoTracking().Where(n => n.UserId == userId);

        ViewData["UnreadCount"] = await query.CountAsync(n => !n.IsRead);
        ViewData["UnreadOnly"] = unreadOnly;

        if (unreadOnly)
        {
            query = query.Where(n => !n.IsRead);
        }

        var items = await query
            .OrderByDescending(n => n.CreatedAt)
            .Take(60)
            .ToListAsync();

        return View(items);
    }

    // GET /Notifications/Recent -> JSON cho chuông thông báo trên Header / Topbar
    [HttpGet]
    public async Task<IActionResult> Recent()
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId))
        {
            return Json(new { unreadCount = 0, items = Array.Empty<object>() });
        }

        var unreadCount = await _context.Notifications.AsNoTracking()
            .CountAsync(n => n.UserId == userId && !n.IsRead);

        var items = await _context.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(10)
            .Select(n => new
            {
                id = n.Id,
                title = n.Title,
                message = n.Message,
                isRead = n.IsRead,
                createdAt = n.CreatedAt.ToLocalTime().ToString("HH:mm dd/MM")
            })
            .ToListAsync();

        return Json(new { unreadCount, items });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id, string? returnUrl)
    {
        var userId = _userManager.GetUserId(User);
        await _context.Notifications
            .Where(n => n.Id == id && n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));

        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            var unread = await _context.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead);
            return Json(new { success = true, unreadCount = unread });
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(string? returnUrl)
    {
        var userId = _userManager.GetUserId(User);
        await _context.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));

        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            return Json(new { success = true, unreadCount = 0 });
        }

        TempData["Message"] = "Đã đánh dấu tất cả thông báo là đã đọc.";
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }
}

using FoodOrder.Data;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Inputs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace FoodOrder.Controllers
{
    // TẠM THỜI: đăng nhập / đăng xuất cơ bản để thử các module theo quyền.
    // Nhánh làm chức năng tài khoản (Đăng ký, Hồ sơ, Quên mật khẩu...) sẽ thay thế controller này.
    public class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _env;

        public AccountController(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager, IWebHostEnvironment env)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _env = env;
        }

        // GET /Account/Login?returnUrl=/Owner
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToLocal(returnUrl);
            }
            ViewData["ShowDemo"] = _env.IsDevelopment();
            return View(new LoginInput { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginInput input)
        {
            ViewData["ShowDemo"] = _env.IsDevelopment();
            if (!ModelState.IsValid)
            {
                return View(input);
            }

            var user = await _userManager.FindByEmailAsync(input.Email.Trim());
            if (user == null || !user.IsActive)
            {
                ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không đúng.");
                return View(input);
            }

            var result = await _signInManager.PasswordSignInAsync(user, input.Password, input.RememberMe, lockoutOnFailure: true);
            if (result.IsLockedOut)
            {
                ModelState.AddModelError(string.Empty, "Tài khoản tạm bị khóa do nhập sai nhiều lần. Vui lòng thử lại sau.");
                return View(input);
            }
            if (!result.Succeeded)
            {
                ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không đúng.");
                return View(input);
            }

            return await RedirectAfterLoginAsync(user, input.ReturnUrl);
        }

        // POST /Account/QuickLogin -> chỉ ở Development: đăng nhập nhanh bằng tài khoản mẫu
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> QuickLogin(string email, string? returnUrl)
        {
            if (!_env.IsDevelopment() || !DevDataSeeder.DemoUsers.Any(u => u.Email == email))
            {
                return NotFound();
            }

            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                TempData["Error"] = "Chưa có tài khoản mẫu. Hãy chạy lại ứng dụng để tạo dữ liệu mẫu.";
                return RedirectToAction(nameof(Login), new { returnUrl });
            }

            await _signInManager.SignInAsync(user, isPersistent: false);
            return await RedirectAfterLoginAsync(user, returnUrl);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            TempData["Message"] = "Bạn đã đăng xuất.";
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied(string? returnUrl)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        private async Task<IActionResult> RedirectAfterLoginAsync(ApplicationUser user, string? returnUrl)
        {
            TempData["Message"] = $"Xin chào {user.FullName}!";
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            // Không có returnUrl: đưa về trang chính theo quyền
            if (await _userManager.IsInRoleAsync(user, "RestaurantOwner"))
            {
                return RedirectToAction("Index", "Owner");
            }
            if (await _userManager.IsInRoleAsync(user, "Customer"))
            {
                return RedirectToAction("Index", "CustomerOrder");
            }
            return RedirectToAction("Index", "Home");
        }

        private IActionResult RedirectToLocal(string? returnUrl) =>
            !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl)
                : RedirectToAction("Index", "Home");
    }
}

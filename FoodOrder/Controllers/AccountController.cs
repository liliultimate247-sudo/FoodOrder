using System.Text;
using FoodOrder.Data;
using FoodOrder.Infrastructure;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Inputs;
using FoodOrder.Models.ViewModels;
using FoodOrder.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace FoodOrder.Controllers
{
    // TẠM THỜI: đăng nhập / đăng xuất cơ bản để thử các module theo quyền.
    // Nhánh làm chức năng tài khoản (Đăng ký, Hồ sơ, Quên mật khẩu...) sẽ thay thế controller này.
    public class AccountController : Controller
    {
        private static readonly HashSet<string> AllowedPublicRoles = new(StringComparer.Ordinal)
        {
            "Customer",
            "RestaurantOwner",
            "Driver"
        };

        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly IEmailNotificationService _emailService;

        public AccountController(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext context,
            IWebHostEnvironment env,
            IEmailNotificationService emailService)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _context = context;
            _env = env;
            _emailService = emailService;
        }

        // GET /Account/Login?returnUrl=/Owner
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                if (User.IsInRole("Admin"))
                {
                    return RedirectToAction("Dashboard", "Admin", new { area = "Admin" });
                }
                if (User.IsInRole("RestaurantOwner"))
                {
                    return RedirectToAction("Index", "Owner");
                }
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
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                if (User.IsInRole("Admin"))
                {
                    return RedirectToAction("Dashboard", "Admin", new { area = "Admin" });
                }
                if (User.IsInRole("RestaurantOwner"))
                {
                    return RedirectToAction("Index", "Owner");
                }
                return RedirectToAction("Index", "Home");
            }
            return View(new RegisterViewModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!AllowedPublicRoles.Contains(model.Role))
            {
                ModelState.AddModelError(nameof(model.Role), "Vai trò được chọn không hợp lệ.");
            }

            if (model.Role == "Driver")
            {
                if (string.IsNullOrWhiteSpace(model.VehicleType))
                {
                    ModelState.AddModelError(nameof(model.VehicleType), "Vui lòng chọn loại phương tiện.");
                }
                if (string.IsNullOrWhiteSpace(model.LicensePlate))
                {
                    ModelState.AddModelError(nameof(model.LicensePlate), "Vui lòng nhập biển số xe.");
                }
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var email = model.Email.Trim();
            var existingUser = await _userManager.FindByEmailAsync(email);
            if (existingUser != null)
            {
                ModelState.AddModelError(nameof(model.Email), "Email này đã được sử dụng.");
                return View(model);
            }

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = model.FullName.Trim(),
                PhoneNumber = model.PhoneNumber?.Trim(),
                Address = model.Address?.Trim(),
                IsActive = true
            };

            var createResult = await _userManager.CreateAsync(user, model.Password);
            if (!createResult.Succeeded)
            {
                foreach (var error in createResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(model);
            }

            var roleResult = await _userManager.AddToRoleAsync(user, model.Role);
            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);
                ModelState.AddModelError(string.Empty, "Không thể gán vai trò cho tài khoản.");
                return View(model);
            }

            if (model.Role == "Driver")
            {
                _context.DriverProfiles.Add(new DriverProfile
                {
                    UserId = user.Id,
                    VehicleType = model.VehicleType!.Trim(),
                    LicensePlate = model.LicensePlate!.Trim().ToUpperInvariant(),
                    IsApproved = false,
                    IsAvailable = false,
                    WalletBalance = 0m
                });
                await _context.SaveChangesAsync();

                TempData["Message"] = "Đăng ký tài khoản tài xế thành công. Vui lòng đăng nhập và chờ quản trị viên phê duyệt hồ sơ.";
                return RedirectToAction(nameof(Login));
            }

            TempData["Message"] = "Đăng ký tài khoản thành công. Vui lòng đăng nhập.";
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Manage()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return Challenge();
            }

            var roles = await _userManager.GetRolesAsync(user);
            var model = new ManageAccountViewModel
            {
                CurrentAvatarUrl = user.AvatarUrl,
                Email = user.Email ?? string.Empty,
                FullName = user.FullName,
                PhoneNumber = user.PhoneNumber,
                Address = user.Address,
                Roles = string.Join(", ", roles)
            };

            return View(model);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Manage(ManageAccountViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return Challenge();
            }

            var roles = await _userManager.GetRolesAsync(user);
            model.CurrentAvatarUrl = user.AvatarUrl;
            model.Email = user.Email ?? string.Empty;
            model.Roles = string.Join(", ", roles);

            if (model.AvatarFile != null)
            {
                var imgError = ImageUploadHelper.Validate(model.AvatarFile);
                if (imgError != null)
                {
                    ModelState.AddModelError(nameof(model.AvatarFile), imgError);
                }
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (model.AvatarFile != null)
            {
                var newAvatarUrl = await ImageUploadHelper.SaveAsync(model.AvatarFile, _env, "avatars");
                ImageUploadHelper.DeleteIfLocal(user.AvatarUrl, _env);
                user.AvatarUrl = newAvatarUrl;
            }

            user.FullName = model.FullName.Trim();
            user.PhoneNumber = model.PhoneNumber?.Trim();
            user.Address = model.Address?.Trim();

            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                foreach (var error in updateResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(model);
            }

            if (!string.IsNullOrEmpty(model.NewPassword))
            {
                if (string.IsNullOrEmpty(model.CurrentPassword))
                {
                    ModelState.AddModelError(nameof(model.CurrentPassword), "Vui lòng nhập mật khẩu hiện tại để đổi mật khẩu.");
                    return View(model);
                }

                var passwordResult = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
                if (!passwordResult.Succeeded)
                {
                    foreach (var error in passwordResult.Errors)
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }
                    return View(model);
                }

                await _signInManager.RefreshSignInAsync(user);
            }

            TempData["Message"] = "Cập nhật thông tin tài khoản thành công.";
            return RedirectToAction(nameof(Manage));
        }

        // GET /Account/ForgotPassword
        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPassword()
        {
            return View(new ForgotPasswordInput());
        }

        // POST /Account/ForgotPassword
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordInput input)
        {
            if (!ModelState.IsValid)
            {
                return View(input);
            }

            var email = input.Email.Trim();
            var user = await _userManager.FindByEmailAsync(email);
            if (user != null && user.IsActive)
            {
                var rawToken = await _userManager.GeneratePasswordResetTokenAsync(user);
                var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(rawToken));
                var resetUrl = Url.Action(nameof(ResetPassword), "Account",
                    new { email = user.Email, token = encodedToken },
                    protocol: Request.Scheme) ?? string.Empty;

                await _emailService.SendPasswordResetEmailAsync(user.Email!, resetUrl);

                if (_env.IsDevelopment())
                {
                    ViewData["DevResetLink"] = resetUrl;
                }
            }

            ViewData["ResetEmailSent"] = true;
            return View(input);
        }

        // GET /Account/ResetPassword?email=...&token=...
        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetPassword(string? email, string? token)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
            {
                TempData["Error"] = "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.";
                return RedirectToAction(nameof(ForgotPassword));
            }

            return View(new ResetPasswordInput
            {
                Email = email.Trim(),
                Token = token.Trim()
            });
        }

        // POST /Account/ResetPassword
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordInput input)
        {
            if (!ModelState.IsValid)
            {
                return View(input);
            }

            var user = await _userManager.FindByEmailAsync(input.Email.Trim());
            if (user == null || !user.IsActive)
            {
                TempData["Message"] = "Nếu tài khoản tồn tại, mật khẩu đã được đặt lại. Bạn có thể đăng nhập ngay.";
                return RedirectToAction(nameof(Login));
            }

            string decodedToken;
            try
            {
                decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(input.Token));
            }
            catch
            {
                ModelState.AddModelError(string.Empty, "Mã đặt lại mật khẩu không hợp lệ hoặc đã bị hỏng.");
                return View(input);
            }

            var result = await _userManager.ResetPasswordAsync(user, decodedToken, input.NewPassword);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(input);
            }

            await _userManager.UpdateSecurityStampAsync(user);
            TempData["Message"] = "Đặt lại mật khẩu thành công! Vui lòng đăng nhập bằng mật khẩu mới.";
            return RedirectToAction(nameof(Login));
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

            var isAdmin = await _userManager.IsInRoleAsync(user, "Admin");
            var isOwner = await _userManager.IsInRoleAsync(user, "RestaurantOwner");
            var isRootReturnUrl = string.IsNullOrWhiteSpace(returnUrl)
                || returnUrl.Equals("/", StringComparison.OrdinalIgnoreCase)
                || returnUrl.Equals("/Home", StringComparison.OrdinalIgnoreCase)
                || returnUrl.Equals("/Home/Index", StringComparison.OrdinalIgnoreCase);

            if (isAdmin && isRootReturnUrl)
            {
                return RedirectToAction("Dashboard", "Admin", new { area = "Admin" });
            }
            if (isOwner && isRootReturnUrl)
            {
                return RedirectToAction("Index", "Owner");
            }

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            // Không có returnUrl: đưa về trang chính theo quyền
            if (await _userManager.IsInRoleAsync(user, "Admin"))
            {
                return RedirectToAction("Dashboard", "Admin", new { area = "Admin" });
            }
            if (isOwner)
            {
                return RedirectToAction("Index", "Owner");
            }
            if (await _userManager.IsInRoleAsync(user, "Driver"))
            {
                return RedirectToAction("Index", "Driver");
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

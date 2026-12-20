using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StayBnb.Data;
using StayBnb.Models;
using StayBnb.Services;
using StayBnb.ViewModels;

namespace StayBnb.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ActivityLogService _activityLog;
        private readonly NotificationService _notifications;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            ActivityLogService activityLog,
            NotificationService notifications)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _activityLog = activityLog;
            _notifications = notifications;
        }

        // Register

        [AllowAnonymous]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Properties");
            }

            return View(new RegisterViewModel());
        }

        [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = new ApplicationUser
            {
                UserName = model.Email.Trim(),
                Email = model.Email.Trim(),
                FirstName = model.FirstName.Trim(),
                LastName = model.LastName.Trim(),
                CreatedAt = DateTime.UtcNow
            };

            var result = await _userManager.CreateAsync(user, model.Password);

            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(model);
            }

            // Every new registrant starts as a Guest
            await _userManager.AddToRoleAsync(user, RoleSeeder.Guest);

            await _activityLog.LogAsync(user.Id, "UserRegistered", ActivityType.Registration, user.Email);
            await _notifications.CreateAsync(user.Id, "Welcome to Staybnb!",
                "Your account is ready. Start exploring places to stay, or become a host.",
                NotificationType.Success, "/Properties");

            await _signInManager.SignInAsync(user, isPersistent: false);
            await _activityLog.LogAsync(user.Id, "UserLoggedIn", ActivityType.Login);

            return RedirectToAction("Index", "Properties");
        }

        // Login

        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Properties");
            }

            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _userManager.FindByEmailAsync(model.Email.Trim());

            if (user == null)
            {
                await _activityLog.LogAsync(null, "FailedLogin", ActivityType.Security,
                    $"Unknown email: {model.Email}");
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                return View(model);
            }

            var result = await _signInManager.PasswordSignInAsync(
                user, model.Password, model.RememberMe, lockoutOnFailure: true);

            if (result.IsLockedOut)
            {
                await _activityLog.LogAsync(user.Id, "AccountLockedOut", ActivityType.Security);
                ModelState.AddModelError(string.Empty, "Too many failed attempts. Please try again in a few minutes.");
                return View(model);
            }

            if (!result.Succeeded)
            {
                await _activityLog.LogAsync(user.Id, "FailedLogin", ActivityType.Security, "Wrong password");
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                return View(model);
            }

            await _activityLog.LogAsync(user.Id, "UserLoggedIn", ActivityType.Login);

            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return Redirect(model.ReturnUrl);
            }

            return await RedirectToHomeForRoleAsync(user);
        }

        // Logout

        [HttpPost, Authorize, ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            var userId = _userManager.GetUserId(User);

            await _signInManager.SignOutAsync();
            await _activityLog.LogAsync(userId, "UserLoggedOut", ActivityType.Logout);

            return RedirectToAction("Index", "Properties");
        }

        // Access denied (e.g. a Host opening a Guest-only page)

        [AllowAnonymous]
        public async Task<IActionResult> AccessDenied(string? returnUrl = null)
        {
            var userId = _userManager.GetUserId(User);
            await _activityLog.LogAsync(userId, "AccessDenied", ActivityType.Security, returnUrl);

            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        // Sends each role to its own starting page
        private async Task<IActionResult> RedirectToHomeForRoleAsync(ApplicationUser user)
        {
            var roles = await _userManager.GetRolesAsync(user);

            if (roles.Contains(RoleSeeder.SuperAdmin) || roles.Contains(RoleSeeder.Admin))
            {
                return RedirectToAction("Dashboard", "Admin");
            }

            if (roles.Contains(RoleSeeder.Host))
            {
                return RedirectToAction("Dashboard", "Host");
            }

            return RedirectToAction("Index", "Properties");
        }
    }
}
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TestMVC.Interface;
using TestMVC.Models.ReqRes;

namespace TestMVC.Controllers
{
    [Authorize]
    public class SettingsController : Controller
    {
        private readonly IAuthService _authService;

        public SettingsController(IAuthService authService)
        {
            _authService = authService;
        }

        // GET: /Settings?tab=profile|security|theme|account|preferences|email
        [HttpGet]
        public async Task<IActionResult> Index(string? tab = "profile")
        {
            int? currentUserId = Utility.Helper.GetUserId(User);
            if (!currentUserId.HasValue)
            {
                return RedirectToAction("Login", "Account");
            }

            var (settings, _, _) = await _authService.GetUserSettingsAsync(currentUserId.Value);
            settings ??= new UserSettingsRes
            {
                UserId = currentUserId.Value,
                Username = User.Identity?.Name ?? "User",
                ThemeMode = Utility.Helper.GetThemeMode(User),
                ColorTheme = Utility.Helper.GetColorTheme(User),
                StoreName = Utility.Helper.GetStoreName(User),
                CompactMode = Utility.Helper.GetCompactMode(User),
                CreatedDate = DateTime.UtcNow
            };

            string normalizedTab = (tab ?? "profile").Trim().ToLowerInvariant();
            if (normalizedTab is not ("profile" or "security" or "theme" or "account" or "preferences" or "email"))
            {
                normalizedTab = "profile";
            }

            ViewBag.ActiveTab = normalizedTab;
            return View(settings);
        }
    }
}

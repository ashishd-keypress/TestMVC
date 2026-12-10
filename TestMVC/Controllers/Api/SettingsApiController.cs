using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using TestMVC.Interface;
using TestMVC.Models.ReqRes;
using Utility;

namespace TestMVC.Controllers.Api
{
    [ApiController]
    [Authorize]
    [Route("api/Settings")]
    public class SettingsApiController : ControllerBase
    {
        private readonly IAuthService _authService;

        public SettingsApiController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpGet]
        [Route("settings_get")]
        public async Task<IActionResult> GetSettings()
        {
            int? currentUserId = Helper.GetUserId(User);
            if (!currentUserId.HasValue)
            {
                return Unauthorized(new { success = false, message = "Unauthorized." });
            }

            var (settings, _, dbErr) = await _authService.GetUserSettingsAsync(currentUserId.Value);
            if (!string.IsNullOrEmpty(dbErr) || settings == null)
            {
                return NotFound(new { success = false, message = "Unable to load user settings." });
            }

            return Ok(new { Status = new TranStatus { Code = 0, ReturnMessage = "Success." }, Data = settings, success = true });
        }

        [HttpPost]
        [Route("settings_profile_update")]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileReq? model)
        {
            DateTime requestDate = DateTime.UtcNow;
            int? currentUserId = Helper.GetUserId(User);
            if (!currentUserId.HasValue)
            {
                return Unauthorized(new { success = false, message = "Session expired. Please sign in again." });
            }

            model ??= new UpdateProfileReq();
            if (!ModelState.IsValid)
            {
                string firstErr = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                    ?? "Please enter valid profile details.";
                return BadRequest(new { success = false, message = firstErr });
            }

            var (res, _, dbErr) = await _authService.UpdateUserProfileAsync(currentUserId.Value, model);
            if (!string.IsNullOrEmpty(dbErr) || !res.Success)
            {
                Helper.EnqueueApiAuditLog("Settings\\UpdateProfile", requestDate, "api/Settings/settings_profile_update", currentUserId, 400, false, res.Message, dbErr);
                return BadRequest(new { success = false, message = res.Message });
            }

            await RefreshClaimsAsync(claims =>
            {
                claims.RemoveAll(c => c.Type == ClaimTypes.Name || c.Type == ClaimTypes.MobilePhone);
                claims.Add(new Claim(ClaimTypes.Name, res.Username));
                claims.Add(new Claim(ClaimTypes.MobilePhone, res.MobileNumber));
            });

            Helper.EnqueueApiAuditLog("Settings\\UpdateProfile", requestDate, "api/Settings/settings_profile_update", currentUserId, 200, true, res.Username);
            return Ok(new
            {
                Status = new TranStatus { Code = 0, ReturnMessage = res.Message },
                success = true,
                message = res.Message,
                username = res.Username,
                email = res.Email,
                mobileNumber = res.MobileNumber
            });
        }

        [HttpPost]
        [Route("settings_preferences_update")]
        public async Task<IActionResult> UpdatePreferences([FromBody] UpdateStorePreferencesReq? model)
        {
            DateTime requestDate = DateTime.UtcNow;
            int? currentUserId = Helper.GetUserId(User);
            if (!currentUserId.HasValue)
            {
                return Unauthorized(new { success = false, message = "Session expired. Please sign in again." });
            }

            model ??= new UpdateStorePreferencesReq();
            if (!ModelState.IsValid)
            {
                string firstErr = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                    ?? "Please enter valid preference details.";
                return BadRequest(new { success = false, message = firstErr });
            }

            var (res, _, dbErr) = await _authService.UpdateStorePreferencesAsync(currentUserId.Value, model);
            if (!string.IsNullOrEmpty(dbErr) || !res.Success)
            {
                Helper.EnqueueApiAuditLog("Settings\\UpdatePrefs", requestDate, "api/Settings/settings_preferences_update", currentUserId, 400, false, res.Message, dbErr);
                return BadRequest(new { success = false, message = res.Message });
            }

            await RefreshClaimsAsync(claims =>
            {
                claims.RemoveAll(c => c.Type == "StoreName" || c.Type == "CompactMode");
                claims.Add(new Claim("StoreName", res.StoreName));
                claims.Add(new Claim("CompactMode", res.CompactMode ? "true" : "false"));
            });

            Helper.EnqueueApiAuditLog("Settings\\UpdatePrefs", requestDate, "api/Settings/settings_preferences_update", currentUserId, 200, true, res.StoreName);
            return Ok(new
            {
                Status = new TranStatus { Code = 0, ReturnMessage = res.Message },
                success = true,
                message = res.Message,
                storeName = res.StoreName,
                compactMode = res.CompactMode
            });
        }

        private async Task RefreshClaimsAsync(Action<List<Claim>> mutate)
        {
            try
            {
                if (User.Identity is not ClaimsIdentity identity) return;
                var updated = identity.Claims.ToList();
                mutate(updated);

                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(new ClaimsIdentity(updated, CookieAuthenticationDefaults.AuthenticationScheme)),
                    new AuthenticationProperties { IsPersistent = false, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(12) });
            }
            catch
            {
                // Ignore if cookie sign-in is unavailable in test harness
            }
        }
    }
}

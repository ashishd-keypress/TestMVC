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
        private readonly IEmailSender _emailSender;

        public SettingsApiController(IAuthService authService, IEmailSender emailSender)
        {
            _authService = authService;
            _emailSender = emailSender;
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
                mobileNumber = res.MobileNumber,
                isEmailVerified = res.IsEmailVerified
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

        [HttpPost]
        [Route("settings_email_send_otp")]
        public async Task<IActionResult> SendEmailOtp([FromBody] SendEmailOtpReq? model)
        {
            DateTime requestDate = DateTime.UtcNow;
            int? currentUserId = Helper.GetUserId(User);
            if (!currentUserId.HasValue)
            {
                return Unauthorized(new { success = false, message = "Session expired. Please sign in again." });
            }

            string targetEmail = (model?.Email ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(targetEmail))
            {
                return BadRequest(new { success = false, message = "Please enter a valid email address." });
            }

            var (res, _, dbErr) = await _authService.GenerateEmailVerificationOtpAsync(
                currentUserId.Value,
                targetEmail,
                _emailSender);

            if (!string.IsNullOrEmpty(dbErr) || !res.Success)
            {
                Helper.EnqueueApiAuditLog("Settings\\SendEmailOtp", requestDate, targetEmail, currentUserId, 400, false, res.Message, dbErr);
                return BadRequest(new
                {
                    success = false,
                    message = res.Message,
                    isEmailVerified = res.IsEmailVerified,
                    smtpNotConfigured = res.SmtpNotConfigured
                });
            }

            Helper.EnqueueApiAuditLog("Settings\\SendEmailOtp", requestDate, targetEmail, currentUserId, 200, true, res.DeliveryMode);
            return Ok(new
            {
                Status = new TranStatus { Code = 0, ReturnMessage = res.Message },
                success = true,
                message = res.Message,
                email = res.Email,
                isEmailVerified = res.IsEmailVerified,
                expiresInSeconds = res.ExpiresInSeconds,
                deliveryMode = res.DeliveryMode
            });
        }

        [HttpPost]
        [Route("settings_smtp_update")]
        public async Task<IActionResult> UpdateSmtpSettings([FromBody] UpdateSmtpSettingsReq? model)
        {
            DateTime requestDate = DateTime.UtcNow;
            int? currentUserId = Helper.GetUserId(User);
            if (!currentUserId.HasValue)
            {
                return Unauthorized(new { success = false, message = "Session expired. Please sign in again." });
            }

            model ??= new UpdateSmtpSettingsReq();
            if (!ModelState.IsValid)
            {
                string firstErr = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                    ?? "Please enter valid SMTP settings.";
                return BadRequest(new { success = false, message = firstErr });
            }

            var (res, _, dbErr) = await _authService.UpdateUserSmtpSettingsAsync(currentUserId.Value, model);
            if (!string.IsNullOrEmpty(dbErr) || !res.Success)
            {
                Helper.EnqueueApiAuditLog("Settings\\UpdateSmtp", requestDate, model.SmtpHost, currentUserId, 400, false, res.Message, dbErr);
                return BadRequest(new { success = false, message = res.Message });
            }

            Helper.EnqueueApiAuditLog("Settings\\UpdateSmtp", requestDate, model.SmtpHost, currentUserId, 200, true, "Saved");
            return Ok(new
            {
                Status = new TranStatus { Code = 0, ReturnMessage = res.Message },
                success = true,
                message = res.Message,
                hasSmtpPassword = res.HasSmtpPassword
            });
        }

        [HttpPost]
        [Route("settings_email_test")]
        public async Task<IActionResult> SendTestEmail([FromBody] SendTestEmailReq? model)
        {
            DateTime requestDate = DateTime.UtcNow;
            int? currentUserId = Helper.GetUserId(User);
            if (!currentUserId.HasValue)
            {
                return Unauthorized(new { success = false, message = "Session expired. Please sign in again." });
            }

            model ??= new SendTestEmailReq();
            if (!ModelState.IsValid)
            {
                string firstErr = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                    ?? "Please enter a valid recipient email address.";
                return BadRequest(new { success = false, message = firstErr });
            }

            string cleanTo = model.ToEmail.Trim().ToLowerInvariant();
            string htmlBody = $@"
                <div style=""font-family: 'Segoe UI', Arial, sans-serif; max-width: 520px; margin: 0 auto; padding: 24px; border: 1px solid #e2e8f0; border-radius: 12px;"">
                    <h2 style=""color: #059669; margin-top: 0;"">SMTP Email Delivery Confirmed</h2>
                    <p style=""color: #334155;"">This test message confirms your SMTP configuration is working properly for OTP verification and invoice emails.</p>
                    <p style=""color: #64748b; font-size: 13px;"">Sent at: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC</p>
                </div>";

            var result = await _emailSender.SendEmailAsync(
                currentUserId.Value,
                cleanTo,
                "TestMVC - SMTP Email Test Successful",
                htmlBody);

            if (!result.Sent)
            {
                Helper.EnqueueApiAuditLog("Settings\\TestEmail", requestDate, cleanTo, currentUserId, 400, false, result.ErrorMessage ?? "Failed");
                return BadRequest(new
                {
                    success = false,
                    message = result.ErrorMessage ?? "Test email failed.",
                    smtpNotConfigured = result.IsConfigurationMissing
                });
            }

            Helper.EnqueueApiAuditLog("Settings\\TestEmail", requestDate, cleanTo, currentUserId, 200, true, "Sent");
            return Ok(new
            {
                Status = new TranStatus { Code = 0, ReturnMessage = "Test email delivered successfully." },
                success = true,
                message = $"Test email delivered successfully to {cleanTo}."
            });
        }

        [HttpPost]
        [Route("settings_email_verify_otp")]
        public async Task<IActionResult> VerifyEmailOtp([FromBody] VerifyEmailOtpReq? model)
        {
            DateTime requestDate = DateTime.UtcNow;
            int? currentUserId = Helper.GetUserId(User);
            if (!currentUserId.HasValue)
            {
                return Unauthorized(new { success = false, message = "Session expired. Please sign in again." });
            }

            model ??= new VerifyEmailOtpReq();
            if (!ModelState.IsValid)
            {
                string firstErr = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                    ?? "Please enter a valid 6-digit OTP code.";
                return BadRequest(new { success = false, message = firstErr, isEmailVerified = false });
            }

            var (res, _, dbErr) = await _authService.VerifyEmailOtpAsync(currentUserId.Value, model);
            if (!string.IsNullOrEmpty(dbErr) || !res.Success)
            {
                Helper.EnqueueApiAuditLog("Settings\\VerifyEmailOtp", requestDate, model.Email, currentUserId, 400, false, res.Message, dbErr);
                return BadRequest(new { success = false, message = res.Message, isEmailVerified = false });
            }

            Helper.EnqueueApiAuditLog("Settings\\VerifyEmailOtp", requestDate, res.Email, currentUserId, 200, true, "Verified");
            return Ok(new
            {
                Status = new TranStatus { Code = 0, ReturnMessage = res.Message },
                success = true,
                message = res.Message,
                email = res.Email,
                isEmailVerified = true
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

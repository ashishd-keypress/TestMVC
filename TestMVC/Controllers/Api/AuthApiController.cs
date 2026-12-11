using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Claims;
using System.Threading.Tasks;
using TestMVC.Interface;
using TestMVC.Models.ReqRes;
using Utility;

namespace TestMVC.Controllers.Api
{
    [ApiController]
    [Route("api/Auth")]
    public class AuthApiController : ControllerBase
    {
        private readonly IAuthService _authService;
        private readonly IEmailSender _emailSender;

        public AuthApiController(IAuthService authService, IEmailSender emailSender)
        {
            _authService = authService;
            _emailSender = emailSender;
        }

        #region GenerateCaptcha
        [HttpGet]
        [Route("auth_captcha_generate")]
        public IActionResult GenerateCaptcha()
        {
            DateTime requestDate = DateTime.UtcNow;
            string code = Random.Shared.Next(1000, 9999).ToString();
            var dctData = new Dictionary<string, object?>
            {
                { "Status", new TranStatus { Code = 0, ReturnMessage = "Success." } },
                { "Data", new { code } },
                { "success", true },
                { "code", code }
            };

            string path = string.Format("\\Auth\\GenerateCaptcha\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
            Helper.WriteToFile("Generated captcha at " + requestDate.ToString("o"), path, DateTime.UtcNow.ToString("hh_00 tt"), false);

            return Ok(dctData);
        }
        #endregion

        #region Login
        [HttpPost]
        [Route("auth_login")]
        public async Task<IActionResult> Login([FromBody] LoginReq model)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { ReturnMessage = "Success.", Code = 0 };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            LoginRes response = new LoginRes();
            int TotalRecords = 0;

            string logIp = "";
            if (Request.Headers.ContainsKey("X-Forwarded-For"))
                logIp = Request.Headers["X-Forwarded-For"].ToString();
            else if (Request.Headers.ContainsKey("CF-CONNECTING-IP"))
                logIp = Request.Headers["CF-CONNECTING-IP"].ToString();
            string logUserId = HttpContext.GetIdentityUserId();
            List<IpInfo> logIpInfo = new List<IpInfo>();
            string logIpError = "NO IP ERROR";

            try
            {
                if (!string.IsNullOrWhiteSpace(logIp))
                {
                    foreach (var item in logIp.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()))
                    {
                        if (!string.IsNullOrWhiteSpace(item))
                            logIpInfo.Add(await Helper.GetIPDetailsByIp(item));
                    }
                }
            }
            catch (Exception logIpEx)
            {
                logIpError = JsonConvert.SerializeObject(logIpEx);
            }

            try
            {
                model ??= new LoginReq();

                if (!ModelState.IsValid)
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Username and password are required.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    (response, TotalRecords, StrDbError) = await _authService.LoginAsync(model);

                    if (!string.IsNullOrEmpty(StrDbError))
                    {
                        tranStatus.ReturnMessage = "Something went wrong(DB).";
                        tranStatus.Code = 2;
                        statusCode = HttpStatusCode.InternalServerError;
                    }
                    else if (!response.Success)
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = response.Message;
                        statusCode = HttpStatusCode.Unauthorized;
                    }
                    else
                    {
                        tranStatus.ReturnMessage = response.Message;

                        try
                        {
                            var claims = new List<Claim>
                            {
                                new Claim(ClaimTypes.NameIdentifier, response.UserId.ToString()),
                                new Claim(ClaimTypes.Name, response.Username ?? string.Empty),
                                new Claim(ClaimTypes.MobilePhone, response.MobileNumber ?? string.Empty),
                                new Claim("ThemeMode", response.ThemeMode ?? "dark"),
                                new Claim("ColorTheme", response.ColorTheme ?? "indigo"),
                                new Claim("BootId", Helper.ServerBootId)
                            };

                            var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                            var authProperties = new AuthenticationProperties
                            {
                                IsPersistent = false,
                                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(12)
                            };

                            await HttpContext.SignInAsync(
                                CookieAuthenticationDefaults.AuthenticationScheme,
                                new ClaimsPrincipal(claimsIdentity),
                                authProperties);
                        }
                        catch
                        {
                            // In headless/test scenarios where HttpContext response is non-cookie
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                tranStatus.Code = 2;
                tranStatus.ReturnMessage = "Something went wrong.";
                statusCode = HttpStatusCode.BadRequest;
                StrSystemError = JsonConvert.SerializeObject(ex);
            }
            finally
            {
                dctData.Add("Status", tranStatus);
                dctData.Add("Data", response);
                dctData.Add("TotalRecords", TotalRecords);
                dctData.Add("success", response.Success);
                dctData.Add("message", response.Message);
                dctData.Add("token", response.Token);

                // Sanitize password before logging for security
                var logModel = new { Username = model?.Username, Password = "***" };

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(logModel) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Auth\\Login\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }
            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region Register
        [HttpPost]
        [Route("auth_register")]
        public async Task<IActionResult> Register([FromBody] RegisterReq model)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.Created;
            TranStatus tranStatus = new TranStatus() { ReturnMessage = "Registration successful.", Code = 0 };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            RegisterRes response = new RegisterRes();
            int TotalRecords = 0;

            string logIp = "";
            if (Request.Headers.ContainsKey("X-Forwarded-For"))
                logIp = Request.Headers["X-Forwarded-For"].ToString();
            else if (Request.Headers.ContainsKey("CF-CONNECTING-IP"))
                logIp = Request.Headers["CF-CONNECTING-IP"].ToString();
            List<IpInfo> logIpInfo = new List<IpInfo>();
            string logIpError = "NO IP ERROR";

            try
            {
                if (!string.IsNullOrWhiteSpace(logIp))
                {
                    foreach (var item in logIp.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()))
                    {
                        if (!string.IsNullOrWhiteSpace(item))
                            logIpInfo.Add(await Helper.GetIPDetailsByIp(item));
                    }
                }
            }
            catch (Exception logIpEx)
            {
                logIpError = JsonConvert.SerializeObject(logIpEx);
            }

            try
            {
                if (model == null)
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Registration details are required.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else if (!ModelState.IsValid)
                {
                    var errors = ModelState.ToDictionary(
                        k => k.Key,
                        v => v.Value?.Errors.Select(e => e.ErrorMessage).ToArray() ?? Array.Empty<string>()
                    );
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = errors.Values.SelectMany(v => v).FirstOrDefault() ?? "Validation failed.";
                    statusCode = HttpStatusCode.BadRequest;
                    dctData.Add("errors", errors);
                }
                else
                {
                    (response, TotalRecords, StrDbError) = await _authService.RegisterAsync(model);

                    if (!string.IsNullOrEmpty(StrDbError))
                    {
                        tranStatus.ReturnMessage = "Something went wrong(DB).";
                        tranStatus.Code = 2;
                        statusCode = HttpStatusCode.InternalServerError;
                    }
                    else if (!response.Success)
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = response.Message;
                        statusCode = response.Message.Contains("already", StringComparison.OrdinalIgnoreCase)
                            ? HttpStatusCode.Conflict
                            : HttpStatusCode.BadRequest;
                    }
                    else
                    {
                        tranStatus.ReturnMessage = response.Message;
                        statusCode = HttpStatusCode.Created;
                    }
                }
            }
            catch (Exception ex)
            {
                tranStatus.Code = 2;
                tranStatus.ReturnMessage = "Something went wrong.";
                statusCode = HttpStatusCode.BadRequest;
                StrSystemError = JsonConvert.SerializeObject(ex);
            }
            finally
            {
                dctData.Add("Status", tranStatus);
                dctData.Add("Data", response);
                dctData.Add("TotalRecords", TotalRecords);
                dctData.Add("success", response.Success);
                dctData.Add("message", tranStatus.ReturnMessage);

                // Sanitize sensitive password fields before logging
                var logModel = new
                {
                    Username = model?.Username,
                    Email = model?.Email,
                    MobileNumber = model?.MobileNumber,
                    Password = "***",
                    ConfirmPassword = "***"
                };

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(logModel) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Auth\\Register\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }
            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region VerifyOldPassword
        [HttpPost]
        [Authorize]
        [Route("auth_verify_old_password")]
        public async Task<IActionResult> VerifyOldPassword([FromBody] VerifyOldPasswordReq? model)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Success." };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            ChangePasswordRes response = new ChangePasswordRes();

            try
            {
                int? currentUserId = Helper.GetUserId(User);
                if (!currentUserId.HasValue)
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Session expired. Please sign in again.";
                    statusCode = HttpStatusCode.Unauthorized;
                }
                else
                {
                    (response, _, StrDbError) = await _authService.VerifyOldPasswordAsync(currentUserId.Value, model?.OldPassword ?? string.Empty);

                    if (!string.IsNullOrEmpty(StrDbError))
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = response.Message;
                        statusCode = HttpStatusCode.InternalServerError;
                    }
                    else if (!response.Success)
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = response.Message;
                        statusCode = HttpStatusCode.BadRequest;
                    }
                    else
                    {
                        tranStatus.ReturnMessage = response.Message;
                    }
                }
            }
            catch (Exception ex)
            {
                tranStatus.Code = 2;
                tranStatus.ReturnMessage = "Something went wrong.";
                statusCode = HttpStatusCode.BadRequest;
                StrSystemError = JsonConvert.SerializeObject(ex);
            }
            finally
            {
                dctData.Add("Status", tranStatus);
                dctData.Add("Data", response);
                dctData.Add("success", response.Success);
                dctData.Add("message", tranStatus.ReturnMessage);

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: {\"OldPassword\":\"***\"}" + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Auth\\VerifyOldPassword\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region ChangePassword
        [HttpPost]
        [Authorize]
        [Route("auth_change_password")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordReq? model)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Success." };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            ChangePasswordRes response = new ChangePasswordRes();

            try
            {
                int? currentUserId = Helper.GetUserId(User);
                model ??= new ChangePasswordReq();

                if (!currentUserId.HasValue)
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Session expired. Please sign in again.";
                    statusCode = HttpStatusCode.Unauthorized;
                }
                else if (!ModelState.IsValid)
                {
                    string firstError = ModelState.Values
                        .SelectMany(v => v.Errors)
                        .Select(e => e.ErrorMessage)
                        .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                        ?? "Please enter valid password details.";
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = firstError;
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    (response, _, StrDbError) = await _authService.ChangePasswordAsync(currentUserId.Value, model);

                    if (!string.IsNullOrEmpty(StrDbError))
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = response.Message;
                        statusCode = HttpStatusCode.InternalServerError;
                    }
                    else if (!response.Success)
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = response.Message;
                        statusCode = HttpStatusCode.BadRequest;
                    }
                    else
                    {
                        tranStatus.ReturnMessage = response.Message;
                    }
                }
            }
            catch (Exception ex)
            {
                tranStatus.Code = 2;
                tranStatus.ReturnMessage = "Something went wrong.";
                statusCode = HttpStatusCode.BadRequest;
                StrSystemError = JsonConvert.SerializeObject(ex);
            }
            finally
            {
                dctData.Add("Status", tranStatus);
                dctData.Add("Data", response);
                dctData.Add("success", response.Success);
                dctData.Add("message", tranStatus.ReturnMessage);

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: {\"OldPassword\":\"***\",\"NewPassword\":\"***\",\"ConfirmNewPassword\":\"***\"}" + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Auth\\ChangePassword\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region UpdateTheme
        [HttpPost]
        [Authorize]
        [Route("auth_theme_update")]
        public async Task<IActionResult> UpdateTheme([FromBody] UpdateThemeReq? model)
        {
            DateTime requestDate = DateTime.UtcNow;
            int? currentUserId = Helper.GetUserId(User);
            if (!currentUserId.HasValue)
            {
                return Unauthorized(new { success = false, message = "Unauthorized." });
            }

            var (res, _, dbErr) = await _authService.UpdateThemeAsync(currentUserId.Value, model ?? new UpdateThemeReq());
            if (!string.IsNullOrEmpty(dbErr) || !res.Success)
            {
                Helper.EnqueueApiAuditLog("Auth\\UpdateTheme", requestDate, "api/Auth/auth_theme_update", currentUserId, 400, false, "Failed", dbErr);
                return BadRequest(new { success = false, message = "Unable to save theme preference." });
            }

            try
            {
                if (User.Identity is ClaimsIdentity identity)
                {
                    var newClaims = identity.Claims
                        .Where(c => c.Type != "ThemeMode" && c.Type != "ColorTheme")
                        .ToList();
                    newClaims.Add(new Claim("ThemeMode", res.ThemeMode));
                    newClaims.Add(new Claim("ColorTheme", res.ColorTheme));

                    await HttpContext.SignInAsync(
                        CookieAuthenticationDefaults.AuthenticationScheme,
                        new ClaimsPrincipal(new ClaimsIdentity(newClaims, CookieAuthenticationDefaults.AuthenticationScheme)),
                        new AuthenticationProperties { IsPersistent = false, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(12) });
                }
            }
            catch
            {
                // Non-cookie clients simply receive JSON confirmation
            }

            Helper.EnqueueApiAuditLog("Auth\\UpdateTheme", requestDate, "api/Auth/auth_theme_update", currentUserId, 200, true, $"{res.ThemeMode}/{res.ColorTheme}");
            return Ok(new { success = true, themeMode = res.ThemeMode, colorTheme = res.ColorTheme });
        }
        #endregion

        #region SendResetPasswordOtp
        [HttpPost]
        [AllowAnonymous]
        [Route("auth_send_reset_otp")]
        public async Task<IActionResult> SendResetPasswordOtp([FromBody] SendResetPasswordOtpReq? model)
        {
            DateTime requestDate = DateTime.UtcNow;
            var (res, _, dbErr) = await _authService.GeneratePasswordResetOtpAsync(model?.Email ?? string.Empty, _emailSender);
            if (!string.IsNullOrEmpty(dbErr))
            {
                Helper.EnqueueApiAuditLog("Auth\\ResetPasswordOtp", requestDate, "api/Auth/auth_send_reset_otp", null, 500, false, res.Message, dbErr);
                return StatusCode(500, new { success = false, message = res.Message });
            }

            if (!res.Success)
            {
                Helper.EnqueueApiAuditLog("Auth\\ResetPasswordOtp", requestDate, "api/Auth/auth_send_reset_otp", null, 400, false, res.Message);
                return BadRequest(new { success = false, message = res.Message, smtpNotConfigured = res.SmtpNotConfigured });
            }

            Helper.EnqueueApiAuditLog("Auth\\ResetPasswordOtp", requestDate, "api/Auth/auth_send_reset_otp", null, 200, true, "Reset OTP sent");
            return Ok(new { success = true, message = res.Message, email = res.Email, expiresInSeconds = res.ExpiresInSeconds });
        }
        #endregion

        #region ResetPassword
        [HttpPost]
        [AllowAnonymous]
        [Route("auth_reset_password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordReq? model)
        {
            DateTime requestDate = DateTime.UtcNow;
            model ??= new ResetPasswordReq();
            if (!ModelState.IsValid)
            {
                string firstError = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                    ?? "Please provide valid password reset details.";
                return BadRequest(new { success = false, message = firstError });
            }

            var (res, _, dbErr) = await _authService.ResetPasswordAsync(model);
            if (!string.IsNullOrEmpty(dbErr))
            {
                Helper.EnqueueApiAuditLog("Auth\\ResetPassword", requestDate, "api/Auth/auth_reset_password", null, 500, false, res.Message, dbErr);
                return StatusCode(500, new { success = false, message = res.Message });
            }

            if (!res.Success)
            {
                Helper.EnqueueApiAuditLog("Auth\\ResetPassword", requestDate, "api/Auth/auth_reset_password", null, 400, false, res.Message);
                return BadRequest(new { success = false, message = res.Message });
            }

            Helper.EnqueueApiAuditLog("Auth\\ResetPassword", requestDate, "api/Auth/auth_reset_password", null, 200, true, "Password reset completed");
            return Ok(new { success = true, message = res.Message });
        }
        #endregion
    }
}

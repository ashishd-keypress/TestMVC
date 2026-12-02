using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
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

        public AuthApiController(IAuthService authService)
        {
            _authService = authService;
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
                                 + "Response Data: " + JsonConvert.SerializeObject(dctData) + Environment.NewLine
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
                                 + "Response Data: " + JsonConvert.SerializeObject(dctData) + Environment.NewLine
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
    }
}

using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Net;
using System.Text.RegularExpressions;
using TestMVC.Interface;
using TestMVC.Models;
using TestMVC.Models.ReqRes;
using Utility;

namespace TestMVC.Controllers.Api
{
    [ApiController]
    [Route("api/Customer")]
    public class CustomerApiController : ControllerBase
    {
        private readonly ICustomerService _customerService;

        public CustomerApiController(ICustomerService customerService)
        {
            _customerService = customerService;
        }

        #region SearchCustomers
        [HttpGet]
        [Route("customer_list_get")]
        public async Task<IActionResult> Search([FromQuery] string? search)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Success." };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            object? detail = null;
            int totalRecords = 0;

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
                int? currentUserId = Utility.Helper.GetUserId(User);
                var customers = await _customerService.GetCustomers(search, currentUserId);
                totalRecords = customers.Count;
                detail = customers.Select(c => new
                {
                    customerId = c.CustomerId,
                    customerName = c.CustomerName,
                    phone = c.Phone,
                    email = c.Email,
                    gstNumber = c.GSTNumber,
                    address = c.Address,
                    openingBalance = c.OpeningBalance,
                    currentBalance = c.CurrentBalance,
                    currentBalanceFormatted = c.CurrentBalance.ToString("N2"),
                    isActive = c.IsActive,
                    userId = c.UserId
                }).ToList();
            }
            catch (Exception ex)
            {
                tranStatus.Code = 2;
                tranStatus.ReturnMessage = "Something Went Wrong.";
                statusCode = HttpStatusCode.BadRequest;
                StrSystemError = JsonConvert.SerializeObject(ex);
            }
            finally
            {
                dctData.Add("Status", tranStatus);
                dctData.Add("Data", detail);
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("message", tranStatus.ReturnMessage);
                dctData.Add("totalRecords", totalRecords);

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { search }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Customer\\Search\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region GetCustomerById
        [HttpGet]
        [Route("customer_detail_get")]
        public async Task<IActionResult> GetById([FromQuery(Name = "id")] long? queryId = null, long? id = null)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Success." };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            Customer? detail = null;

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

            long targetId = (queryId ?? 0) > 0 ? queryId!.Value : (id ?? 0);
            try
            {
                if (targetId <= 0)
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Invalid customer identifier.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    int? currentUserId = Utility.Helper.GetUserId(User);
                    detail = await _customerService.GetCustomerById(targetId, currentUserId);
                    if (detail == null)
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = "Customer not found.";
                        statusCode = HttpStatusCode.NotFound;
                    }
                }
            }
            catch (Exception ex)
            {
                tranStatus.Code = 2;
                tranStatus.ReturnMessage = "Something Went Wrong.";
                statusCode = HttpStatusCode.BadRequest;
                StrSystemError = JsonConvert.SerializeObject(ex);
            }
            finally
            {
                dctData.Add("Status", tranStatus);
                dctData.Add("Data", detail);
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("message", tranStatus.ReturnMessage);

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { targetId }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Customer\\GetById\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region CreateCustomer
        [HttpPost]
        [Route("customer_detail_create")]
        public async Task<IActionResult> Create([FromBody] Customer customer)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Customer added successfully." };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            object? detail = null;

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
                if (customer == null)
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Request body is required.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(customer.Phone))
                    {
                        customer.Phone = Regex.Replace(customer.Phone, @"[^0-9]", "");
                    }

                    if (string.IsNullOrWhiteSpace(customer.Phone) || !Regex.IsMatch(customer.Phone, @"^[0-9]{10,15}$"))
                    {
                        ModelState.AddModelError(nameof(customer.Phone), "Phone number must contain only digits (10 to 15 digits).");
                    }

                    if (!ModelState.IsValid)
                    {
                        var errors = ModelState.ToDictionary(
                            k => k.Key,
                            v => v.Value?.Errors.Select(e => e.ErrorMessage).ToArray() ?? Array.Empty<string>()
                        );
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = "Validation failed.";
                        statusCode = HttpStatusCode.BadRequest;
                        dctData.Add("errors", errors);
                    }
                    else
                    {
                        int? currentUserId = Utility.Helper.GetUserId(User);
                        customer.CustomerId = 0;
                        customer.UserId = currentUserId;

                        var id = await _customerService.SaveCustomer(customer);
                        if (id <= 0)
                        {
                            tranStatus.Code = 2;
                            tranStatus.ReturnMessage = "Unable to save customer.";
                            statusCode = HttpStatusCode.BadRequest;
                        }
                        else
                        {
                            customer.CustomerId = id;
                            detail = customer;
                            statusCode = HttpStatusCode.Created;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                tranStatus.Code = 2;
                tranStatus.ReturnMessage = "Something Went Wrong.";
                statusCode = HttpStatusCode.BadRequest;
                StrSystemError = JsonConvert.SerializeObject(ex);
            }
            finally
            {
                dctData.Add("Status", tranStatus);
                dctData.Add("Data", detail);
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("message", tranStatus.ReturnMessage);
                dctData.Add("redirectUrl", "/Customer");

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(customer) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Customer\\Create\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region UpdateCustomer
        [HttpPut]
        [Route("customer_detail_update")]
        public async Task<IActionResult> Update([FromBody] Customer customer, [FromQuery(Name = "id")] long? queryId = null, long? id = null)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Customer updated successfully." };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            object? detail = null;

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
                if (customer == null)
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Request body is required.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    if ((queryId ?? 0) > 0)
                    {
                        customer.CustomerId = queryId!.Value;
                    }
                    else if (id.HasValue && id.Value > 0)
                    {
                        customer.CustomerId = id.Value;
                    }

                    if (customer.CustomerId <= 0)
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = "Valid CustomerId is required.";
                        statusCode = HttpStatusCode.BadRequest;
                    }
                    else
                    {
                        if (!string.IsNullOrWhiteSpace(customer.Phone))
                        {
                            customer.Phone = Regex.Replace(customer.Phone, @"[^0-9]", "");
                        }

                        if (string.IsNullOrWhiteSpace(customer.Phone) || !Regex.IsMatch(customer.Phone, @"^[0-9]{10,15}$"))
                        {
                            ModelState.AddModelError(nameof(customer.Phone), "Phone number must contain only digits (10 to 15 digits).");
                        }

                        if (!ModelState.IsValid)
                        {
                            var errors = ModelState.ToDictionary(
                                k => k.Key,
                                v => v.Value?.Errors.Select(e => e.ErrorMessage).ToArray() ?? Array.Empty<string>()
                            );
                            tranStatus.Code = 2;
                            tranStatus.ReturnMessage = "Validation failed.";
                            statusCode = HttpStatusCode.BadRequest;
                            dctData.Add("errors", errors);
                        }
                        else
                        {
                            int? currentUserId = Utility.Helper.GetUserId(User);
                            var existing = await _customerService.GetCustomerById(customer.CustomerId, currentUserId);
                            if (existing == null)
                            {
                                tranStatus.Code = 2;
                                tranStatus.ReturnMessage = "Customer not found.";
                                statusCode = HttpStatusCode.NotFound;
                            }
                            else
                            {
                                customer.UserId = currentUserId;
                                var resId = await _customerService.SaveCustomer(customer);
                                if (resId <= 0)
                                {
                                    tranStatus.Code = 2;
                                    tranStatus.ReturnMessage = "Unable to update customer.";
                                    statusCode = HttpStatusCode.BadRequest;
                                }
                                else
                                {
                                    detail = customer;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                tranStatus.Code = 2;
                tranStatus.ReturnMessage = "Something Went Wrong.";
                statusCode = HttpStatusCode.BadRequest;
                StrSystemError = JsonConvert.SerializeObject(ex);
            }
            finally
            {
                dctData.Add("Status", tranStatus);
                dctData.Add("Data", detail);
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("message", tranStatus.ReturnMessage);
                dctData.Add("redirectUrl", "/Customer");

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(customer) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Customer\\Update\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region ToggleStatus
        [HttpPost]
        [Route("customer_status_update")]
        public async Task<IActionResult> ToggleStatus([FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ToggleStatusReq? model, [FromQuery(Name = "id")] int? queryId = null, int? id = null)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Success." };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            bool newStatus = false;
            long targetId = (queryId ?? 0) > 0 ? queryId!.Value : ((id ?? 0) > 0 ? id!.Value : (model != null && model.Id > 0 ? model.Id : 0));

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
                if (targetId <= 0)
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Invalid customer identifier.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    int? currentUserId = Utility.Helper.GetUserId(User);
                    newStatus = await _customerService.ToggleStatus(targetId, currentUserId);
                    tranStatus.ReturnMessage = $"Customer status updated to {(newStatus ? "Active" : "Inactive")}.";
                }
            }
            catch (Exception ex)
            {
                tranStatus.Code = 2;
                tranStatus.ReturnMessage = "Something Went Wrong.";
                statusCode = HttpStatusCode.BadRequest;
                StrSystemError = JsonConvert.SerializeObject(ex);
            }
            finally
            {
                dctData.Add("Status", tranStatus);
                dctData.Add("Data", new { IsActive = newStatus, CustomerId = targetId });
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("isActive", newStatus);
                dctData.Add("message", tranStatus.ReturnMessage);

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { targetId, model }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Customer\\ToggleStatus\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region DeleteCustomer
        [HttpDelete]
        [Route("customer_delete")]
        public async Task<IActionResult> Delete([FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] DeleteReq? model = null, [FromQuery(Name = "id")] long? queryId = null, long id = 0)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Customer deleted successfully." };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            long targetId = (queryId ?? 0) > 0 ? queryId!.Value : (id > 0 ? id : (model != null && model.Id > 0 ? model.Id : 0));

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
                if (targetId <= 0)
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Invalid customer identifier.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    int? currentUserId = Utility.Helper.GetUserId(User);
                    bool success = await _customerService.DeleteCustomer(targetId, currentUserId);
                    if (!success)
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = "Failed to delete customer.";
                        statusCode = HttpStatusCode.BadRequest;
                    }
                }
            }
            catch (Exception ex)
            {
                tranStatus.Code = 2;
                tranStatus.ReturnMessage = "Something Went Wrong.";
                statusCode = HttpStatusCode.BadRequest;
                StrSystemError = JsonConvert.SerializeObject(ex);
            }
            finally
            {
                dctData.Add("Status", tranStatus);
                dctData.Add("Data", null);
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("message", tranStatus.ReturnMessage);

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { targetId }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Customer\\Delete\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion
    }
}

using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Net;
using TestMVC.Interface;
using TestMVC.Models.ReqRes;
using Utility;

namespace TestMVC.Controllers.Api
{
    public class UpdateDeviceStatusRequest
    {
        public long Id { get; set; }
        public byte Status { get; set; }
        public string? Notes { get; set; }
    }

    [ApiController]
    [Route("api/Inventory")]
    public class InventoryApiController : ControllerBase
    {
        private readonly IDeviceUnitService _deviceUnitService;

        public InventoryApiController(IDeviceUnitService deviceUnitService)
        {
            _deviceUnitService = deviceUnitService;
        }

        #region SearchInventory
        [HttpGet]
        [Route("inventory_list_get")]
        public async Task<IActionResult> Search([FromQuery] string? search, [FromQuery] byte? status, [FromQuery] int? productId)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Success." };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            object? detail = null;
            int totalRecords = 0;
            int inStockCount = 0;
            decimal totalStockValue = 0;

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
                var devices = await _deviceUnitService.GetDeviceUnits(search, status, productId, currentUserId);
                inStockCount = await _deviceUnitService.GetInStockDeviceCount(currentUserId);
                totalStockValue = await _deviceUnitService.GetTotalStockValue(currentUserId);
                totalRecords = devices.Count;

                detail = devices.Select(d => new
                {
                    deviceUnitId = d.DeviceUnitId,
                    productId = d.ProductId,
                    productName = d.ProductName,
                    brand = d.Brand,
                    category = d.Category,
                    ram = d.RAM,
                    storage = d.Storage,
                    color = d.Color,
                    imei1 = d.IMEI1,
                    imei2 = d.IMEI2,
                    serialNumber = d.SerialNumber,
                    costPrice = d.CostPrice ?? 0,
                    costPriceFormatted = (d.CostPrice ?? 0).ToString("N2"),
                    sellingPrice = d.SellingPrice ?? 0,
                    sellingPriceFormatted = (d.SellingPrice ?? 0).ToString("N2"),
                    currentStatus = d.CurrentStatus,
                    statusName = d.StatusName,
                    createdDate = d.CreatedDate.ToString("yyyy-MM-dd hh:mm tt")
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
                dctData.Add("inStockCount", inStockCount);
                dctData.Add("totalStockValue", totalStockValue);
                dctData.Add("totalStockValueFormatted", totalStockValue.ToString("N2"));
                dctData.Add("totalRecords", totalRecords);
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("message", tranStatus.ReturnMessage);

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { search, status, productId }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Inventory\\Search\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region GetDeviceUnitById
        [HttpGet]
        [Route("inventory_detail_get")]
        public async Task<IActionResult> GetById([FromQuery(Name = "id")] long? queryId = null, long? id = null)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Success." };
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

            long targetId = (queryId ?? 0) > 0 ? queryId!.Value : (id ?? 0);
            try
            {
                if (targetId <= 0)
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Invalid device unit ID.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    int? currentUserId = Utility.Helper.GetUserId(User);
                    detail = await _deviceUnitService.GetDeviceUnitById(targetId, currentUserId);
                    if (detail == null)
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = "Device record not found.";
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

                string path = string.Format("\\Inventory\\GetById\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region SearchImei
        [HttpGet]
        [Route("inventory_imei_search")]
        public async Task<IActionResult> SearchImei([FromQuery] string imei)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Success." };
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
                if (string.IsNullOrWhiteSpace(imei))
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Please enter an IMEI number.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    int? currentUserId = Utility.Helper.GetUserId(User);
                    var device = await _deviceUnitService.GetDeviceByIMEI(imei, currentUserId);
                    if (device == null)
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = $"IMEI '{imei}' not found in database.";
                        statusCode = HttpStatusCode.NotFound;
                    }
                    else
                    {
                        detail = new
                        {
                            deviceUnitId = device.DeviceUnitId,
                            productId = device.ProductId,
                            productName = device.ProductName,
                            brand = device.Brand,
                            category = device.Category,
                            ram = device.RAM,
                            storage = device.Storage,
                            color = device.Color,
                            imei1 = device.IMEI1,
                            imei2 = device.IMEI2,
                            currentStatus = device.CurrentStatus,
                            statusName = device.StatusName,
                            sellingPrice = device.SellingPrice ?? 0
                        };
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
                dctData.Add("device", detail);
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("message", tranStatus.ReturnMessage);

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { imei }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Inventory\\SearchImei\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region AvailableByProduct
        [HttpGet]
        [Route("inventory_available_devices_get")]
        public async Task<IActionResult> AvailableByProduct([FromQuery] int productId)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Success." };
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
                int? currentUserId = Utility.Helper.GetUserId(User);
                var devices = await _deviceUnitService.GetAvailableDevicesForProduct(productId, currentUserId);
                detail = devices.Select(d => new
                {
                    deviceUnitId = d.DeviceUnitId,
                    imei1 = d.IMEI1,
                    imei2 = d.IMEI2,
                    serialNumber = d.SerialNumber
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
                dctData.Add("devices", detail);
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("message", tranStatus.ReturnMessage);

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { productId }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Inventory\\AvailableByProduct\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region UpdateStatus
        [HttpPut]
        [Route("inventory_status_update")]
        public async Task<IActionResult> UpdateStatus([FromBody] UpdateDeviceStatusRequest request, [FromQuery(Name = "id")] long? queryId = null, long? id = null)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Device status updated successfully." };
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

            long targetId = (queryId ?? 0) > 0 ? queryId!.Value : ((id ?? 0) > 0 ? id!.Value : (request?.Id ?? 0));
            try
            {
                if (targetId <= 0 || request == null || request.Status < 1 || request.Status > 6)
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Invalid device unit ID or status.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    int? currentUserId = Utility.Helper.GetUserId(User);
                    var existing = await _deviceUnitService.GetDeviceUnitById(targetId, currentUserId);
                    if (existing == null)
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = "Device record not found.";
                        statusCode = HttpStatusCode.NotFound;
                    }
                    else
                    {
                        var success = await _deviceUnitService.UpdateDeviceStatus(targetId, request.Status, request.Notes);
                        if (!success)
                        {
                            tranStatus.Code = 2;
                            tranStatus.ReturnMessage = "Failed to update device status.";
                            statusCode = HttpStatusCode.BadRequest;
                        }
                        else
                        {
                            var updated = await _deviceUnitService.GetDeviceUnitById(targetId, currentUserId);
                            detail = new
                            {
                                deviceUnitId = targetId,
                                currentStatus = updated?.CurrentStatus ?? request.Status,
                                statusName = updated?.StatusName ?? "",
                                notes = updated?.Notes ?? request.Notes
                            };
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

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { targetId, request }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Inventory\\UpdateStatus\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region GetIMEILifecycle
        [HttpGet]
        [Route("inventory_imei_history")]
        public async Task<IActionResult> GetIMEILifecycle([FromQuery] string? imei)
        {
            DateTime requestDate = DateTime.UtcNow;
            int? currentUserId = Helper.GetUserId(User);

            if (string.IsNullOrWhiteSpace(imei))
            {
                return BadRequest(new
                {
                    Status = new TranStatus { Code = 2, ReturnMessage = "Please enter an IMEI or serial number." },
                    success = false,
                    message = "Please enter an IMEI or serial number."
                });
            }

            var lifecycle = await _deviceUnitService.GetIMEILifecycle(imei.Trim(), currentUserId);
            if (lifecycle == null || lifecycle.Device == null)
            {
                Helper.EnqueueApiAuditLog("Inventory\\ImeiHistory", requestDate, imei, currentUserId, 404, false, "Not found");
                return NotFound(new
                {
                    Status = new TranStatus { Code = 2, ReturnMessage = $"No device history found for IMEI '{imei.Trim()}'." },
                    success = false,
                    message = $"No device history found for IMEI '{imei.Trim()}'."
                });
            }

            Helper.EnqueueApiAuditLog("Inventory\\ImeiHistory", requestDate, imei, currentUserId, 200, true, "Success");
            return Ok(new
            {
                Status = new TranStatus { Code = 0, ReturnMessage = "Success." },
                Data = lifecycle,
                success = true,
                message = "Success."
            });
        }
        #endregion
    }
}

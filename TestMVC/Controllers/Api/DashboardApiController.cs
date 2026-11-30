using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using TestMVC.Interface;
using TestMVC.Models.ReqRes;
using Utility;

namespace TestMVC.Controllers.Api
{
    [ApiController]
    [Route("api/Dashboard")]
    public class DashboardApiController : ControllerBase
    {
        private readonly IDashboardService _dashboardService;
        private readonly IDeviceUnitService _deviceUnitService;
        private readonly ISalesService _salesService;
        private readonly ICustomerService _customerService;
        private readonly ISupplierService _supplierService;

        public DashboardApiController(
            IDashboardService dashboardService,
            IDeviceUnitService deviceUnitService,
            ISalesService salesService,
            ICustomerService customerService,
            ISupplierService supplierService)
        {
            _dashboardService = dashboardService;
            _deviceUnitService = deviceUnitService;
            _salesService = salesService;
            _customerService = customerService;
            _supplierService = supplierService;
        }

        #region GetDashboardSummary
        [HttpGet]
        [Route("dashboard_summary_get")]
        public async Task<IActionResult> GetSummary()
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
                int? currentUserId = Helper.GetUserId(User);
                var (stats, _, dbError) = await _dashboardService.GetDashboardStats(currentUserId);
                StrDbError = dbError ?? string.Empty;
                if (!string.IsNullOrEmpty(dbError))
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Something went wrong(DB).";
                }

                var inStockDevices = await _deviceUnitService.GetInStockDeviceCount(currentUserId);
                var totalStockVal = await _deviceUnitService.GetTotalStockValue(currentUserId);
                var todaySales = await _salesService.GetTodaySalesAmount(currentUserId);
                var custCount = await _customerService.GetCustomerCount(currentUserId);
                var suppCount = await _supplierService.GetSupplierCount(currentUserId);

                detail = new
                {
                    totalProducts = stats?.TotalProducts ?? 0,
                    totalCategories = stats?.TotalCategories ?? 0,
                    totalBrands = stats?.TotalBrands ?? 0,
                    totalInStockDevices = inStockDevices,
                    totalStockValue = totalStockVal,
                    todaySalesAmount = todaySales,
                    totalCustomers = custCount,
                    totalSuppliers = suppCount
                };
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
                dctData.Add("data", detail);
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("message", tranStatus.ReturnMessage);

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(dctData) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Dashboard\\GetSummary\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion
    }
}

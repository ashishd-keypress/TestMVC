using Microsoft.AspNetCore.Mvc;
using System.Net;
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

        public DashboardApiController(IDashboardService dashboardService)
        {
            _dashboardService = dashboardService;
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
            object? detail = null;
            int? currentUserId = Helper.GetUserId(User);

            try
            {
                var (vm, dbError) = await _dashboardService.GetDashboardOverviewAsync(currentUserId);
                StrDbError = dbError ?? string.Empty;
                if (!string.IsNullOrEmpty(StrDbError))
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Something went wrong(DB).";
                }

                detail = new
                {
                    totalProducts = vm.TotalProducts,
                    totalCategories = vm.TotalCategories,
                    totalBrands = vm.TotalBrands,
                    totalInStockDevices = vm.TotalInStockDevices,
                    totalStockValue = vm.TotalStockValue,
                    todaySalesAmount = vm.TodaySalesAmount,
                    monthlySalesAmount = vm.MonthlySalesAmount,
                    monthlyExpenseAmount = vm.MonthlyExpenseAmount,
                    totalReceivableDue = vm.TotalReceivableDue,
                    openRepairJobs = vm.OpenRepairJobs,
                    lowStockCount = vm.LowStockCount,
                    totalCustomers = vm.TotalCustomers,
                    totalSuppliers = vm.TotalSuppliers
                };
            }
            catch (Exception ex)
            {
                tranStatus.Code = 2;
                tranStatus.ReturnMessage = "Something Went Wrong.";
                statusCode = HttpStatusCode.BadRequest;
                StrSystemError = ex.Message;
            }

            Helper.EnqueueApiAuditLog(
                "Dashboard\\GetSummary",
                requestDate,
                "api/Dashboard/dashboard_summary_get",
                currentUserId,
                Convert.ToInt32(statusCode),
                tranStatus.Code == 0,
                tranStatus.ReturnMessage,
                StrDbError,
                StrSystemError);

            return StatusCode(Convert.ToInt32(statusCode), new Dictionary<string, object?>
            {
                { "Status", tranStatus },
                { "Data", detail },
                { "success", tranStatus.Code == 0 },
                { "message", tranStatus.ReturnMessage }
            });
        }
        #endregion
    }
}

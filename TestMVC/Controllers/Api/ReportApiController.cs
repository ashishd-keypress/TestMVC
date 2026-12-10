using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TestMVC.Interface;
using TestMVC.Models.ReqRes;
using Utility;

namespace TestMVC.Controllers.Api
{
    [ApiController]
    [Authorize]
    [Route("api/Report")]
    public class ReportApiController : ControllerBase
    {
        private readonly IReportService _reportService;

        public ReportApiController(IReportService reportService)
        {
            _reportService = reportService;
        }

        [HttpGet]
        [Route("report_business_get")]
        public async Task<IActionResult> GetBusinessReport([FromQuery] DateTime? startDate = null, [FromQuery] DateTime? endDate = null)
        {
            DateTime requestDate = DateTime.UtcNow;
            var start = startDate ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            var end = endDate ?? DateTime.Today;
            if (end < start) end = start;

            int? currentUserId = Helper.GetUserId(User);
            var vm = await _reportService.GetBusinessReport(start, end, currentUserId);

            Helper.EnqueueApiAuditLog("Report\\Business", requestDate, "api/Report/report_business_get", currentUserId, 200, true, $"{start:yyyy-MM-dd}..{end:yyyy-MM-dd}");
            return Ok(new { Status = new TranStatus { Code = 0, ReturnMessage = "Success." }, Data = vm, success = true });
        }
    }
}

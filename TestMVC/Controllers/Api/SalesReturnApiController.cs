using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using TestMVC.Interface;
using TestMVC.Models;
using TestMVC.Models.ReqRes;
using Utility;

namespace TestMVC.Controllers.Api
{
    [ApiController]
    [Authorize]
    [Route("api/SalesReturn")]
    public class SalesReturnApiController : ControllerBase
    {
        private readonly ISalesReturnService _salesReturnService;

        public SalesReturnApiController(ISalesReturnService salesReturnService)
        {
            _salesReturnService = salesReturnService;
        }

        [HttpGet]
        [Route("return_list_get")]
        public async Task<IActionResult> GetList([FromQuery] string? search = null)
        {
            int? currentUserId = Helper.GetUserId(User);
            var items = await _salesReturnService.GetSalesReturns(search, currentUserId);

            var data = items.Select(r => new
            {
                salesReturnId = r.SalesReturnId,
                returnNumber = r.ReturnNumber,
                salesInvoiceId = r.SalesInvoiceId,
                invoiceNumber = r.InvoiceNumber,
                customerName = r.CustomerName,
                customerPhone = r.CustomerPhone,
                refundAmount = r.RefundAmount,
                refundAmountFormatted = r.RefundAmount.ToString("N2"),
                refundMethodName = r.RefundMethodName,
                reason = r.Reason,
                status = r.Status,
                totalReturnedQty = r.TotalReturnedQty,
                returnDateFormatted = r.ReturnDate.ToString("yyyy-MM-dd hh:mm tt")
            }).ToList();

            return Ok(new { Status = new TranStatus { Code = 0, ReturnMessage = "Success." }, Data = data, success = true, totalRecords = data.Count });
        }

        [HttpGet]
        [Route("return_invoice_lookup")]
        public async Task<IActionResult> GetInvoiceForReturn([FromQuery] long invoiceId)
        {
            int? currentUserId = Helper.GetUserId(User);
            var inv = await _salesReturnService.GetInvoiceForReturn(invoiceId, currentUserId);
            if (inv == null)
            {
                return NotFound(new { success = false, message = "Sales invoice not found." });
            }

            return Ok(new { success = true, data = inv });
        }

        [HttpPost]
        [Route("return_create")]
        public async Task<IActionResult> Create([FromBody] CreateSalesReturnReq? req)
        {
            DateTime requestDate = DateTime.UtcNow;
            int? currentUserId = Helper.GetUserId(User);
            if (!currentUserId.HasValue)
            {
                return Unauthorized(new { success = false, message = "Unauthorized." });
            }

            if (req == null || !ModelState.IsValid)
            {
                string err = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Invalid return details.";
                return BadRequest(new { success = false, message = err });
            }

            var (success, message, returnId) = await _salesReturnService.CreateSalesReturn(req, currentUserId.Value);
            Helper.EnqueueApiAuditLog("SalesReturn\\Create", requestDate, "api/SalesReturn/return_create", currentUserId, success ? 201 : 400, success, message);

            if (!success) return BadRequest(new { success = false, message });

            return StatusCode((int)HttpStatusCode.Created, new
            {
                Status = new TranStatus { Code = 0, ReturnMessage = message },
                id = returnId,
                success = true,
                message,
                redirectUrl = "/SalesReturn"
            });
        }
    }
}

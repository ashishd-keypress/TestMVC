using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Net;
using TestMVC.Interface;
using TestMVC.Models;
using TestMVC.Models.ReqRes;
using Utility;

namespace TestMVC.Controllers.Api
{
    [ApiController]
    [Route("api/Sales")]
    public class SalesApiController : ControllerBase
    {
        private readonly ISalesService _salesService;

        public SalesApiController(ISalesService salesService)
        {
            _salesService = salesService;
        }

        #region SearchSalesInvoices
        [HttpGet]
        [Route("sales_invoice_list_get")]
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
            decimal todaySales = 0;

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
                var invoices = await _salesService.GetInvoices(search, currentUserId);
                todaySales = await _salesService.GetTodaySalesAmount(currentUserId);
                totalRecords = invoices.Count;

                detail = invoices.Select(inv => new
                {
                    salesInvoiceId = inv.SalesInvoiceId,
                    invoiceNumber = inv.InvoiceNumber,
                    customerId = inv.CustomerId,
                    customerName = inv.CustomerName,
                    customerPhone = inv.CustomerPhone,
                    invoiceDate = inv.InvoiceDate.ToString("yyyy-MM-dd hh:mm tt"),
                    grandTotal = inv.GrandTotal,
                    grandTotalFormatted = inv.GrandTotal.ToString("N2"),
                    paidAmount = inv.PaidAmount,
                    paidAmountFormatted = inv.PaidAmount.ToString("N2"),
                    dueAmount = inv.DueAmount,
                    dueAmountFormatted = inv.DueAmount.ToString("N2"),
                    status = inv.Status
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
                dctData.Add("todaySales", todaySales);
                dctData.Add("todaySalesFormatted", todaySales.ToString("N2"));
                dctData.Add("totalInvoices", totalRecords);
                dctData.Add("totalRecords", totalRecords);
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("message", tranStatus.ReturnMessage);

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { search }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Sales\\Search\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region GetSalesInvoiceById
        [HttpGet]
        [Route("sales_invoice_detail_get")]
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
                    tranStatus.ReturnMessage = "Invalid invoice ID.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    int? currentUserId = Utility.Helper.GetUserId(User);
                    detail = await _salesService.GetInvoiceById(targetId, currentUserId);
                    if (detail == null)
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = "Invoice not found.";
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

                string path = string.Format("\\Sales\\GetById\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region CreateSalesInvoice
        [HttpPost]
        [Route("sales_invoice_create")]
        public async Task<IActionResult> Create([FromBody] SalesInvoice invoice)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Invoice generated successfully." };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            long createdId = 0;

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
                if (invoice == null)
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Request body is required.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    if (invoice.Items == null || invoice.Items.Count == 0)
                    {
                        ModelState.AddModelError("Items", "Please add at least one product to the invoice bill.");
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
                        invoice.UserId = currentUserId;
                        invoice.CreatedBy = currentUserId;

                        long id = await _salesService.CreateSalesInvoice(invoice);
                        if (id > 0)
                        {
                            createdId = id;
                            statusCode = HttpStatusCode.Created;
                            tranStatus.ReturnMessage = $"Invoice #{invoice.InvoiceNumber} generated successfully!";
                        }
                        else
                        {
                            tranStatus.Code = 2;
                            tranStatus.ReturnMessage = "Unable to create sales invoice.";
                            statusCode = HttpStatusCode.BadRequest;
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
                dctData.Add("Data", invoice);
                dctData.Add("id", createdId);
                dctData.Add("invoiceNumber", invoice?.InvoiceNumber);
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("message", tranStatus.ReturnMessage);
                dctData.Add("redirectUrl", $"/Sales/Invoice/{createdId}");

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(invoice) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Sales\\Create\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region CollectCustomerPayment
        [HttpPost]
        [Route("sales_collect_payment")]
        public async Task<IActionResult> CollectPayment([FromBody] CollectPaymentReq? req)
        {
            DateTime requestDate = DateTime.UtcNow;
            int? currentUserId = Helper.GetUserId(User);

            if (req == null || req.SalesInvoiceId <= 0 || req.PaymentMethodId <= 0 || req.Amount <= 0)
            {
                return BadRequest(new
                {
                    Status = new TranStatus { Code = 2, ReturnMessage = "Valid invoice, payment method, and positive amount are required." },
                    success = false,
                    message = "Valid invoice, payment method, and positive amount are required."
                });
            }

            var result = await _salesService.CollectCustomerPayment(
                req.SalesInvoiceId,
                req.PaymentMethodId,
                req.Amount,
                req.TransactionReference,
                currentUserId);

            int statusCode = result.Success ? 200 : 400;
            Helper.EnqueueApiAuditLog("Sales\\CollectPayment", requestDate, $"Inv:{req.SalesInvoiceId}", currentUserId, statusCode, result.Success, result.Message);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    Status = new TranStatus { Code = 2, ReturnMessage = result.Message },
                    success = false,
                    message = result.Message
                });
            }

            return Ok(new
            {
                Status = new TranStatus { Code = 0, ReturnMessage = result.Message },
                Data = new { remainingDue = result.RemainingDue },
                remainingDue = result.RemainingDue,
                success = true,
                message = result.Message
            });
        }
        #endregion
    }
}

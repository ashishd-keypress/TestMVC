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
    [Route("api/Purchase")]
    public class PurchaseApiController : ControllerBase
    {
        private readonly IPurchaseService _purchaseService;

        public PurchaseApiController(IPurchaseService purchaseService)
        {
            _purchaseService = purchaseService;
        }

        #region SearchPurchases
        [HttpGet]
        [Route("purchase_list_get")]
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
                var purchases = await _purchaseService.GetPurchases(search, currentUserId);
                totalRecords = purchases.Count;

                detail = purchases.Select(p => new
                {
                    purchaseId = p.PurchaseId,
                    supplierId = p.SupplierId,
                    supplierName = p.SupplierName,
                    supplierPhone = p.SupplierPhone,
                    invoiceNumber = p.InvoiceNumber,
                    purchaseDate = p.PurchaseDate.ToString("yyyy-MM-dd"),
                    subTotal = p.SubTotal,
                    discount = p.Discount,
                    taxAmount = p.TaxAmount,
                    grandTotal = p.GrandTotal,
                    grandTotalFormatted = p.GrandTotal.ToString("N2"),
                    paidAmount = p.PaidAmount,
                    paidAmountFormatted = p.PaidAmount.ToString("N2"),
                    dueAmount = p.DueAmount,
                    dueAmountFormatted = p.DueAmount.ToString("N2"),
                    status = p.Status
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

                string path = string.Format("\\Purchase\\Search\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region GetPurchaseById
        [HttpGet]
        [Route("purchase_detail_get")]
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
                    tranStatus.ReturnMessage = "Invalid purchase ID.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    int? currentUserId = Utility.Helper.GetUserId(User);
                    detail = await _purchaseService.GetPurchaseById(targetId, currentUserId);
                    if (detail == null)
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = "Purchase record not found.";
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

                string path = string.Format("\\Purchase\\GetById\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region CreatePurchase
        [HttpPost]
        [Route("purchase_detail_create")]
        public async Task<IActionResult> Create([FromBody] Purchase purchase)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Purchase saved successfully." };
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
                if (purchase == null)
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Request body is required.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    if (purchase.Items == null || purchase.Items.Count == 0)
                    {
                        ModelState.AddModelError("Items", "Please add at least one product item to the purchase.");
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
                        purchase.UserId = currentUserId;
                        purchase.CreatedBy = currentUserId;

                        long id = await _purchaseService.SavePurchase(purchase);
                        if (id > 0)
                        {
                            createdId = id;
                            statusCode = HttpStatusCode.Created;
                            tranStatus.ReturnMessage = $"Purchase invoice #{purchase.InvoiceNumber} saved and inventory updated successfully!";
                        }
                        else
                        {
                            tranStatus.Code = 2;
                            tranStatus.ReturnMessage = "Unable to save purchase.";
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
                dctData.Add("Data", purchase);
                dctData.Add("id", createdId);
                dctData.Add("invoiceNumber", purchase?.InvoiceNumber);
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("message", tranStatus.ReturnMessage);
                dctData.Add("redirectUrl", $"/Purchase/Details/{createdId}");

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(purchase) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Purchase\\Create\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion
    }
}

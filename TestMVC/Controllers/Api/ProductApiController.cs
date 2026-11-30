using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using TestMVC.Interface;
using TestMVC.Models;
using TestMVC.Models.ReqRes;
using Utility;

namespace TestMVC.Controllers.Api
{
    [ApiController]
    [Route("api/Product")]
    public class ProductApiController : ControllerBase
    {
        private readonly IProductService _productService;
        private readonly IWebHostEnvironment _env;

        public ProductApiController(IProductService productService, IWebHostEnvironment env)
        {
            _productService = productService;
            _env = env;
        }

        #region SearchProducts
        [HttpGet]
        [Route("product_list_get")]
        public async Task<IActionResult> Search([FromQuery] string? search, [FromQuery] int pageNo = 1, [FromQuery] int pageSize = 10)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Success." };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            object? detail = null;
            int totalRecords = 0;
            bool hasNext = false;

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
                if (pageNo < 1) pageNo = 1;
                int? currentUserId = Utility.Helper.GetUserId(User);
                var req = new GetProductReq { SearchText = search, PageNo = pageNo, PageSize = pageSize, UserId = currentUserId };
                var (productsRes, total, err) = await _productService.GetProduct(req);
                totalRecords = total;
                hasNext = (pageNo * pageSize) < total;
                StrDbError = err ?? string.Empty;

                if (!string.IsNullOrEmpty(err))
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Something went wrong(DB).";
                }

                detail = productsRes.Select(p => new
                {
                    productId = p.ProductId,
                    name = p.Name,
                    image = p.Image ?? p.ImageUrl,
                    imageUrl = p.Image ?? p.ImageUrl,
                    brandId = p.BrandId,
                    brand = p.Brand,
                    categoryId = p.CategoryId,
                    category = p.Category,
                    price = p.Price,
                    mrp = p.MRP,
                    sellingPrice = p.SellingPrice,
                    size = p.Size,
                    ram = p.RAM,
                    storage = p.Storage,
                    color = p.Color,
                    sku = p.SKU,
                    barcode = p.Barcode,
                    warrantyMonths = p.WarrantyMonths,
                    trackImei = p.TrackIMEI,
                    stockQuantity = p.StockQuantity,
                    isActive = p.IsActive,
                    userId = p.UserId,
                    createdDate = p.CreatedDate.HasValue ? p.CreatedDate.Value.ToString("yyyy-MM-dd hh:mm tt") : "-"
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
                dctData.Add("data", detail);
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("message", tranStatus.ReturnMessage);
                dctData.Add("totalRecords", totalRecords);
                dctData.Add("pageNo", pageNo);
                dctData.Add("hasNext", hasNext);

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { search, pageNo, pageSize }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(dctData) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Product\\Search\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region ToggleStatus
        [HttpPost]
        [Route("product_status_update")]
        public async Task<IActionResult> ToggleStatus([FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ToggleStatusReq? model, [FromQuery(Name = "id")] int? queryId = null, int? id = null)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { ReturnMessage = "Success.", Code = 0 };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            ToggleStatusRes response = new ToggleStatusRes();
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

            model ??= new ToggleStatusReq();
            if ((queryId ?? 0) > 0)
            {
                model.Id = queryId!.Value;
            }
            else if (id.HasValue && id.Value > 0)
            {
                model.Id = id.Value;
            }
            model.UserId ??= Utility.Helper.GetUserId(User);

            try
            {
                (response, TotalRecords, StrDbError) = await _productService.ToggleStatus(model);

                if (!string.IsNullOrEmpty(StrDbError))
                {
                    tranStatus.ReturnMessage = "Something went wrong(DB).";
                    tranStatus.Code = 2;
                }
                else
                {
                    tranStatus.ReturnMessage = response.Message;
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
                dctData.Add("isActive", response.IsActive);
                dctData.Add("message", response.Message);

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(model) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(dctData) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Product\\ToggleStatus\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }
            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region CreateProduct
        [HttpPost]
        [Route("product_detail_create")]
        public async Task<IActionResult> SaveForm([FromForm] Product product)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Product added successfully." };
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
                var (imgValid, imgErr) = FileHelper.ValidateImage(product.ImageFile, isRequired: true);
                if (!imgValid)
                {
                    ModelState.AddModelError("ImageFile", imgErr!);
                }

                if (!ModelState.IsValid)
                {
                    var errors = ModelState.ToDictionary(
                        k => k.Key,
                        v => v.Value?.Errors.Select(e => e.ErrorMessage).ToArray() ?? Array.Empty<string>()
                    );
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = imgErr ?? "Validation failed.";
                    statusCode = HttpStatusCode.BadRequest;
                    dctData.Add("errors", errors);
                }
                else
                {
                    string? savedImageUrl = null;
                    if (product.ImageFile != null && product.ImageFile.Length > 0)
                    {
                        savedImageUrl = await FileHelper.SaveImageAsync(product.ImageFile, _env, "products");
                    }

                    int? currentUserId = Utility.Helper.GetUserId(User);
                    var saveReq = new SaveProductReq
                    {
                        ProductId = 0,
                        Name = product.Name,
                        Image = savedImageUrl,
                        ImageUrl = savedImageUrl,
                        BrandId = product.BrandId,
                        CategoryId = product.CategoryId,
                        Price = product.Price,
                        MRP = product.MRP,
                        SellingPrice = product.SellingPrice ?? product.Price,
                        Size = product.Size,
                        RAM = product.RAM,
                        Storage = product.Storage,
                        Color = product.Color,
                        SKU = product.SKU,
                        Barcode = product.Barcode,
                        WarrantyMonths = product.WarrantyMonths > 0 ? product.WarrantyMonths : 12,
                        TrackIMEI = product.TrackIMEI,
                        IsActive = product.IsActive,
                        UserId = currentUserId
                    };

                    var (success, _, err) = await _productService.SaveProduct(saveReq);
                    StrDbError = err ?? string.Empty;
                    if (success)
                    {
                        statusCode = HttpStatusCode.Created;
                        detail = product;
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(savedImageUrl))
                        {
                            FileHelper.DeleteImage(savedImageUrl, _env);
                        }
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = "Unable to save product. Please check the entered details and try again.";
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
                dctData.Add("Data", detail);
                dctData.Add("success", tranStatus.Code == 0);
                dctData.Add("message", tranStatus.ReturnMessage);
                dctData.Add("redirectUrl", "/Product");

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { product.Name, product.BrandId, product.CategoryId }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(dctData) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Product\\SaveForm\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region UpdateProduct
        [HttpPut]
        [Route("product_detail_update")]
        public async Task<IActionResult> UpdateForm([FromForm] Product product, [FromQuery(Name = "id")] int? queryId = null, int id = 0)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Product updated successfully." };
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
                int explicitId = (queryId ?? 0) > 0 ? queryId!.Value : id;
                int targetId = explicitId > 0 ? explicitId : product.ProductId;
                if (targetId <= 0 || (explicitId > 0 && product.ProductId > 0 && explicitId != product.ProductId))
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Invalid product ID.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    product.ProductId = targetId;
                    int? currentUserId = Utility.Helper.GetUserId(User);
                    var (existing, _, _) = await _productService.GetProductById(new GetProductByIdReq { ProductId = targetId, UserId = currentUserId });
                    if (existing == null)
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = "Product not found.";
                        statusCode = HttpStatusCode.NotFound;
                    }
                    else
                    {
                        string? existingImg = existing.Image ?? existing.ImageUrl;
                        bool hasExisting = !string.IsNullOrEmpty(existingImg);
                        var (imgValid, imgErr) = FileHelper.ValidateImage(product.ImageFile, isRequired: !hasExisting);
                        if (!imgValid)
                        {
                            ModelState.AddModelError("ImageFile", imgErr!);
                        }

                        if (!ModelState.IsValid)
                        {
                            var errors = ModelState.ToDictionary(
                                k => k.Key,
                                v => v.Value?.Errors.Select(e => e.ErrorMessage).ToArray() ?? Array.Empty<string>()
                            );
                            tranStatus.Code = 2;
                            tranStatus.ReturnMessage = imgErr ?? "Validation failed.";
                            statusCode = HttpStatusCode.BadRequest;
                            dctData.Add("errors", errors);
                        }
                        else
                        {
                            string finalImageUrl = existingImg ?? string.Empty;
                            if (product.ImageFile != null && product.ImageFile.Length > 0)
                            {
                                finalImageUrl = await FileHelper.SaveImageAsync(product.ImageFile, _env, "products");
                                FileHelper.DeleteImage(existingImg, _env);
                            }

                            var updateReq = new SaveProductReq
                            {
                                ProductId = product.ProductId,
                                Name = product.Name,
                                Image = finalImageUrl,
                                ImageUrl = finalImageUrl,
                                BrandId = product.BrandId > 0 ? product.BrandId : existing.BrandId,
                                CategoryId = product.CategoryId > 0 ? product.CategoryId : existing.CategoryId,
                                Price = product.Price,
                                MRP = product.MRP,
                                SellingPrice = product.SellingPrice ?? product.Price,
                                Size = product.Size,
                                RAM = product.RAM,
                                Storage = product.Storage,
                                Color = product.Color,
                                SKU = product.SKU,
                                Barcode = product.Barcode,
                                WarrantyMonths = product.WarrantyMonths > 0 ? product.WarrantyMonths : 12,
                                TrackIMEI = product.TrackIMEI,
                                IsActive = product.IsActive,
                                UserId = currentUserId
                            };

                            var (success, _, err) = await _productService.SaveProduct(updateReq);
                            StrDbError = err ?? string.Empty;
                            if (success)
                            {
                                detail = product;
                            }
                            else
                            {
                                tranStatus.Code = 2;
                                tranStatus.ReturnMessage = "Unable to update product. Please check the entered details and try again.";
                                statusCode = HttpStatusCode.BadRequest;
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
                dctData.Add("redirectUrl", "/Product");

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { product.ProductId, product.Name, product.BrandId }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(dctData) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Product\\UpdateForm\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region DeleteProduct
        [HttpDelete]
        [Route("product_delete")]
        public async Task<IActionResult> DeleteProduct([FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] DeleteReq? model, [FromQuery(Name = "id")] int? queryId = null, int? id = null)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { ReturnMessage = "Success.", Code = 0 };
            Dictionary<string, object?> dctData = new Dictionary<string, object?>();
            DeleteRes response = new DeleteRes();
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

            model ??= new DeleteReq();
            if ((queryId ?? 0) > 0)
            {
                model.Id = queryId!.Value;
            }
            else if ((id ?? 0) > 0)
            {
                model.Id = id!.Value;
            }
            model.UserId ??= Utility.Helper.GetUserId(User);

            try
            {
                (response, TotalRecords, StrDbError) = await _productService.DeleteProduct(model);

                if (!string.IsNullOrEmpty(StrDbError))
                {
                    tranStatus.ReturnMessage = "Something went wrong(DB).";
                    tranStatus.Code = 2;
                }
                else
                {
                    tranStatus.ReturnMessage = response.Message;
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

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(model) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(dctData) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Product\\DeleteProduct\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }
            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion
    }
}

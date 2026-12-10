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
    [Route("api/Category")]
    public class CategoryApiController : ControllerBase
    {
        private readonly ICategoryService _categoryService;
        private readonly IWebHostEnvironment _env;

        public CategoryApiController(ICategoryService categoryService, IWebHostEnvironment env)
        {
            _categoryService = categoryService;
            _env = env;
        }

        #region SearchCategories
        [HttpGet]
        [Route("category_list_get")]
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
                var (catsRes, total, err) = await _categoryService.GetCategory(new GetCategoryReq { SearchText = search, PageSize = 100, UserId = currentUserId });
                totalRecords = total;
                StrDbError = err ?? string.Empty;
                if (!string.IsNullOrEmpty(err))
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Something went wrong(DB).";
                }
                detail = catsRes.Select(c => new
                {
                    categoryId = c.CategoryId,
                    categoryName = c.CategoryName,
                    imageUrl = c.ImageUrl,
                    isActive = c.IsActive,
                    userId = c.UserId,
                    createdDate = c.CreatedDate.HasValue ? c.CreatedDate.Value.ToString("yyyy-MM-dd hh:mm tt") : "-"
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

                string path = string.Format("\\Category\\Search\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region ToggleStatus
        [HttpPost]
        [Route("category_status_update")]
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
                (response, TotalRecords, StrDbError) = await _categoryService.ToggleStatus(model);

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
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Category\\ToggleStatus\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }
            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region CreateCategory
        [HttpPost]
        [Route("category_detail_create")]
        public async Task<IActionResult> SaveForm([FromForm] Category category)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Category added successfully." };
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
                var (imgValid, imgErr) = FileHelper.ValidateImage(category.ImageFile, isRequired: true);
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
                    if (category.ImageFile != null && category.ImageFile.Length > 0)
                    {
                        savedImageUrl = await FileHelper.SaveImageAsync(category.ImageFile, _env, "categories");
                    }

                    int? currentUserId = Utility.Helper.GetUserId(User);
                    var (success, _, err) = await _categoryService.SaveCategory(new SaveCategoryReq
                    {
                        CategoryId = 0,
                        CategoryName = category.CategoryName,
                        ImageUrl = savedImageUrl,
                        IsActive = category.IsActive,
                        UserId = currentUserId
                    });

                    StrDbError = err ?? string.Empty;
                    if (success)
                    {
                        statusCode = HttpStatusCode.Created;
                        detail = category;
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(savedImageUrl))
                        {
                            FileHelper.DeleteImage(savedImageUrl, _env);
                        }
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = !string.IsNullOrEmpty(err) && !err.StartsWith("{")
                            ? err
                            : "Unable to add category. Please check the entered details and try again.";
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
                dctData.Add("redirectUrl", "/Category");

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { category.CategoryName, category.IsActive }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Category\\SaveForm\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region UpdateCategory
        [HttpPut]
        [Route("category_detail_update")]
        public async Task<IActionResult> UpdateForm([FromForm] Category category, [FromQuery(Name = "id")] int? queryId = null, int id = 0)
        {
            DateTime requestDate = DateTime.UtcNow;
            string StrSystemError = "NO SYSTEM ERROR.";
            string StrDbError = string.Empty;
            HttpStatusCode statusCode = HttpStatusCode.OK;
            TranStatus tranStatus = new TranStatus() { Code = 0, ReturnMessage = "Category updated successfully." };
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
                int targetId = explicitId > 0 ? explicitId : category.CategoryId;
                if (targetId <= 0 || (explicitId > 0 && category.CategoryId > 0 && explicitId != category.CategoryId))
                {
                    tranStatus.Code = 2;
                    tranStatus.ReturnMessage = "Invalid category ID.";
                    statusCode = HttpStatusCode.BadRequest;
                }
                else
                {
                    category.CategoryId = targetId;
                    int? currentUserId = Utility.Helper.GetUserId(User);
                    var (existing, _, _) = await _categoryService.GetCategoryById(new GetCategoryByIdReq { CategoryId = targetId, UserId = currentUserId });
                    if (existing == null)
                    {
                        tranStatus.Code = 2;
                        tranStatus.ReturnMessage = "Category not found.";
                        statusCode = HttpStatusCode.NotFound;
                    }
                    else
                    {
                        bool hasExisting = !string.IsNullOrEmpty(existing.ImageUrl);
                        var (imgValid, imgErr) = FileHelper.ValidateImage(category.ImageFile, isRequired: !hasExisting);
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
                            string finalImageUrl = existing.ImageUrl ?? string.Empty;
                            if (category.ImageFile != null && category.ImageFile.Length > 0)
                            {
                                finalImageUrl = await FileHelper.SaveImageAsync(category.ImageFile, _env, "categories");
                                FileHelper.DeleteImage(existing.ImageUrl, _env);
                            }

                            var (success, _, err) = await _categoryService.SaveCategory(new SaveCategoryReq
                            {
                                CategoryId = category.CategoryId,
                                CategoryName = category.CategoryName,
                                ImageUrl = finalImageUrl,
                                IsActive = category.IsActive,
                                UserId = currentUserId
                            });

                            StrDbError = err ?? string.Empty;
                            if (success)
                            {
                                detail = category;
                            }
                            else
                            {
                                tranStatus.Code = 2;
                                tranStatus.ReturnMessage = !string.IsNullOrEmpty(err) && !err.StartsWith("{")
                                    ? err
                                    : "Unable to update category. Please check the entered details and try again.";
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
                dctData.Add("redirectUrl", "/Category");

                string message = "*******************************************************************" + Environment.NewLine
                                 + "Request UTC: " + requestDate.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Request Model: " + JsonConvert.SerializeObject(new { category.CategoryId, category.CategoryName, category.IsActive }) + Environment.NewLine
                                 + "Response UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Category\\UpdateForm\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }

            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion

        #region DeleteCategory
        [HttpDelete]
        [Route("category_delete")]
        public async Task<IActionResult> DeleteCategory([FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] DeleteReq? model, [FromQuery(Name = "id")] int? queryId = null, int? id = null)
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
                (response, TotalRecords, StrDbError) = await _categoryService.DeleteCategory(model);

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
                                 + "Response Data: " + JsonConvert.SerializeObject(new { status = Convert.ToInt32(statusCode), code = tranStatus.Code, message = tranStatus.ReturnMessage }) + Environment.NewLine
                                 + "Log IP Error: " + logIpError + Environment.NewLine
                                 + "Log IP Info: " + JsonConvert.SerializeObject(logIpInfo) + Environment.NewLine
                                 + "System Error: " + StrSystemError + Environment.NewLine
                                 + "DataBase Error: " + StrDbError + Environment.NewLine;

                string path = string.Format("\\Category\\DeleteCategory\\{0}", DateTime.UtcNow.ToString("yyyyMMdd"));
                Helper.WriteToFile(message, path, DateTime.UtcNow.ToString("hh_00 tt"), false);
            }
            return this.StatusCode(Convert.ToInt32(statusCode), dctData);
        }
        #endregion
    }
}

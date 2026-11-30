using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using TestMVC.Interface;
using TestMVC.Models.ReqRes;
using Utility;

namespace TestMVC.Repository
{
    public class CategoryRepository : ICategoryRepository
    {
        private readonly string _connectionString;

        public CategoryRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection is missing in appsettings.json");

            DbInitializer.EnsureDatabaseSetup(_connectionString);
        }

        public async Task<Tuple<List<GetCategoryRes>, int, string>> GetCategory(GetCategoryReq model)
        {
            string strDBError = string.Empty;
            List<GetCategoryRes> response = new List<GetCategoryRes>();
            int TotalRecords = 0;

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();

                    using var cmd = new SqlCommand("dbo.sp_GetCategories", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@SearchText", (object?)model.SearchText ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@IsActive", (object?)model.IsActive ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@UserId", (object?)model.UserId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@PageNo", model.PageNo > 0 ? model.PageNo : 1);
                    cmd.Parameters.AddWithValue("@PageSize", model.PageSize > 0 ? model.PageSize : 50);

                    using var reader = await cmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        TotalRecords = reader.GetInt32(0);
                    }

                    if (await reader.NextResultAsync())
                    {
                        response = reader.DataReaderMapToList<GetCategoryRes>();
                    }
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                }
                finally
                {
                    if (connection.State == ConnectionState.Open) await connection.CloseAsync();
                }
            }

            return new Tuple<List<GetCategoryRes>, int, string>(response, TotalRecords, strDBError);
        }

        public async Task<Tuple<GetCategoryRes?, int, string>> GetCategoryById(GetCategoryByIdReq model)
        {
            string strDBError = string.Empty;
            GetCategoryRes? response = null;
            int totalRecords = 0;

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();

                    using var cmd = new SqlCommand("dbo.sp_GetCategoryById", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@CategoryId", model.CategoryId);
                    cmd.Parameters.AddWithValue("@UserId", (object?)model.UserId ?? DBNull.Value);

                    using var reader = await cmd.ExecuteReaderAsync();
                    response = reader.DataReaderMapToSingle<GetCategoryRes>();
                    totalRecords = response != null ? 1 : 0;
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                }
                finally
                {
                    if (connection.State == ConnectionState.Open) await connection.CloseAsync();
                }
            }

            return new Tuple<GetCategoryRes?, int, string>(response, totalRecords, strDBError);
        }

        public async Task<Tuple<bool, int, string>> SaveCategory(SaveCategoryReq model)
        {
            string strDBError = string.Empty;
            bool success = false;
            string? imageValue = model.Image ?? model.ImageUrl;

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();

                    using var cmd = new SqlCommand("dbo.sp_SaveCategory", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@CategoryId", model.CategoryId);
                    cmd.Parameters.AddWithValue("@CategoryName", (model.CategoryName ?? string.Empty).Trim());
                    cmd.Parameters.AddWithValue("@Image", (object?)imageValue ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@IsActive", model.IsActive ? 1 : 0);
                    cmd.Parameters.AddWithValue("@UserId", (object?)model.UserId ?? 1);

                    var successParam = new SqlParameter("@Success", SqlDbType.Bit) { Direction = ParameterDirection.Output };
                    var errorParam = new SqlParameter("@ErrorMessage", SqlDbType.NVarChar, 250) { Direction = ParameterDirection.Output };
                    cmd.Parameters.Add(successParam);
                    cmd.Parameters.Add(errorParam);

                    await cmd.ExecuteNonQueryAsync();

                    success = successParam.Value != null && successParam.Value != DBNull.Value && Convert.ToBoolean(successParam.Value);
                    string errMsg = errorParam.Value?.ToString() ?? string.Empty;
                    if (!string.IsNullOrEmpty(errMsg))
                    {
                        strDBError = errMsg;
                    }
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                }
                finally
                {
                    if (connection.State == ConnectionState.Open) await connection.CloseAsync();
                }
            }

            return new Tuple<bool, int, string>(success, success ? 1 : 0, strDBError);
        }

        public async Task<Tuple<ToggleStatusRes, int, string>> ToggleStatus(ToggleStatusReq model)
        {
            string strDBError = string.Empty;
            var res = new ToggleStatusRes { Id = model.Id };

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();

                    using var cmd = new SqlCommand("dbo.sp_ToggleCategoryStatus", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@Id", model.Id);
                    cmd.Parameters.AddWithValue("@IsActive", (object?)model.IsActive ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@UserId", (object?)model.UserId ?? DBNull.Value);

                    var newStatusParam = new SqlParameter("@NewStatus", SqlDbType.Bit) { Direction = ParameterDirection.Output };
                    var successParam = new SqlParameter("@Success", SqlDbType.Bit) { Direction = ParameterDirection.Output };
                    cmd.Parameters.Add(newStatusParam);
                    cmd.Parameters.Add(successParam);

                    await cmd.ExecuteNonQueryAsync();

                    res.Success = successParam.Value != null && successParam.Value != DBNull.Value && Convert.ToBoolean(successParam.Value);
                    res.IsActive = newStatusParam.Value != null && newStatusParam.Value != DBNull.Value && Convert.ToBoolean(newStatusParam.Value);

                    if (res.Success)
                    {
                        res.Message = $"Category status changed to {(res.IsActive ? "ON (Active)" : "OFF (Inactive)")}.";
                    }
                    else
                    {
                        res.Message = "Category record not found or access denied.";
                    }
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                    res.Success = false;
                    res.Message = "Database error while updating category status.";
                }
                finally
                {
                    if (connection.State == ConnectionState.Open) await connection.CloseAsync();
                }
            }

            return new Tuple<ToggleStatusRes, int, string>(res, res.Success ? 1 : 0, strDBError);
        }

        public async Task<Tuple<DeleteRes, int, string>> DeleteCategory(DeleteReq model)
        {
            string strDBError = string.Empty;
            var res = new DeleteRes { Id = model.Id };

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();

                    using var cmd = new SqlCommand("dbo.sp_DeleteCategory", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@Id", model.Id);
                    cmd.Parameters.AddWithValue("@UserId", (object?)model.UserId ?? DBNull.Value);

                    var successParam = new SqlParameter("@Success", SqlDbType.Bit) { Direction = ParameterDirection.Output };
                    cmd.Parameters.Add(successParam);

                    await cmd.ExecuteNonQueryAsync();

                    res.Success = successParam.Value != null && successParam.Value != DBNull.Value && Convert.ToBoolean(successParam.Value);
                    res.Message = res.Success ? "Category deleted successfully." : "Category not found or access denied.";
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                    res.Success = false;
                    res.Message = "Database error while deleting category.";
                }
                finally
                {
                    if (connection.State == ConnectionState.Open) await connection.CloseAsync();
                }
            }

            return new Tuple<DeleteRes, int, string>(res, res.Success ? 1 : 0, strDBError);
        }

        public async Task<Tuple<int, int, string>> GetActiveCategoryCount(int? userId = null)
        {
            string strDBError = string.Empty;
            int count = 0;

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();

                    using var cmd = new SqlCommand("dbo.sp_GetActiveCategoryCount", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

                    count = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                }
                finally
                {
                    if (connection.State == ConnectionState.Open) await connection.CloseAsync();
                }
            }

            return new Tuple<int, int, string>(count, count, strDBError);
        }
    }
}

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
    public class ProductRepository : IProductRepository
    {
        private readonly string _connectionString;

        public ProductRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection is missing in appsettings.json");

            DbInitializer.EnsureDatabaseSetup(_connectionString);
        }

        public async Task<Tuple<List<GetProductRes>, int, string>> GetProduct(GetProductReq model)
        {
            string strDBError = string.Empty;
            List<GetProductRes> response = new List<GetProductRes>();
            int TotalRecords = 0;

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();

                    using var cmd = new SqlCommand("dbo.sp_GetProducts", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@SearchText", (object?)model.SearchText ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@BrandId", (object?)model.BrandId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@CategoryId", (object?)model.CategoryId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@IsActive", (object?)model.IsActive ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@UserId", (object?)model.UserId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@PageNo", model.PageNo > 0 ? model.PageNo : 1);
                    cmd.Parameters.AddWithValue("@PageSize", model.PageSize > 0 ? model.PageSize : 10);

                    using var reader = await cmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        TotalRecords = reader.GetInt32(0);
                    }

                    if (await reader.NextResultAsync())
                    {
                        response = reader.DataReaderMapToList<GetProductRes>();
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

            return new Tuple<List<GetProductRes>, int, string>(response, TotalRecords, strDBError);
        }

        public async Task<Tuple<GetProductRes?, int, string>> GetProductById(GetProductByIdReq model)
        {
            string strDBError = string.Empty;
            GetProductRes? response = null;
            int totalRecords = 0;

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();

                    using var cmd = new SqlCommand("dbo.sp_GetProductById", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@ProductId", model.ProductId);
                    cmd.Parameters.AddWithValue("@UserId", (object?)model.UserId ?? DBNull.Value);

                    using var reader = await cmd.ExecuteReaderAsync();
                    response = reader.DataReaderMapToSingle<GetProductRes>();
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

            return new Tuple<GetProductRes?, int, string>(response, totalRecords, strDBError);
        }

        public async Task<Tuple<bool, int, string>> SaveProduct(SaveProductReq model)
        {
            string strDBError = string.Empty;
            bool success = false;

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();

                    var imgVal = model.Image ?? model.ImageUrl ?? model.ImagePath;

                    using var cmd = new SqlCommand("dbo.sp_SaveProduct", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@ProductId", model.ProductId);
                    cmd.Parameters.AddWithValue("@Name", model.Name ?? string.Empty);
                    cmd.Parameters.AddWithValue("@Image", (object?)imgVal ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@BrandId", (object?)model.BrandId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@CategoryId", (object?)model.CategoryId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@Price", model.Price);
                    cmd.Parameters.AddWithValue("@MRP", (object?)model.MRP ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@SellingPrice", (object?)model.SellingPrice ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@Size", (object?)model.Size ?? string.Empty);
                    cmd.Parameters.AddWithValue("@RAM", (object?)model.RAM ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@Storage", (object?)model.Storage ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@Color", (object?)model.Color ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@SKU", (object?)model.SKU ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@Barcode", (object?)model.Barcode ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@WarrantyMonths", model.WarrantyMonths > 0 ? model.WarrantyMonths : 12);
                    cmd.Parameters.AddWithValue("@TrackIMEI", model.TrackIMEI ? 1 : 0);
                    cmd.Parameters.AddWithValue("@ProductModelId", (object?)model.ProductModelId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@IsActive", model.IsActive ? 1 : 0);
                    cmd.Parameters.AddWithValue("@UserId", (object?)model.UserId ?? 1);

                    var successParam = new SqlParameter("@Success", SqlDbType.Bit) { Direction = ParameterDirection.Output };
                    cmd.Parameters.Add(successParam);

                    await cmd.ExecuteNonQueryAsync();
                    success = successParam.Value != null && successParam.Value != DBNull.Value && Convert.ToBoolean(successParam.Value);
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

                    using var cmd = new SqlCommand("dbo.sp_ToggleProductStatus", connection);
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
                        res.Message = $"Product status changed to {(res.IsActive ? "ON (Active)" : "OFF (Inactive)")}.";
                    }
                    else
                    {
                        res.Message = "Product record not found or access denied.";
                    }
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                    res.Success = false;
                    res.Message = "Database error while updating product status.";
                }
                finally
                {
                    if (connection.State == ConnectionState.Open) await connection.CloseAsync();
                }
            }

            return new Tuple<ToggleStatusRes, int, string>(res, res.Success ? 1 : 0, strDBError);
        }

        public async Task<Tuple<DeleteRes, int, string>> DeleteProduct(DeleteReq model)
        {
            string strDBError = string.Empty;
            var res = new DeleteRes { Id = model.Id };

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();

                    using var cmd = new SqlCommand("dbo.sp_DeleteProduct", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@Id", model.Id);
                    cmd.Parameters.AddWithValue("@UserId", (object?)model.UserId ?? DBNull.Value);

                    var successParam = new SqlParameter("@Success", SqlDbType.Bit) { Direction = ParameterDirection.Output };
                    cmd.Parameters.Add(successParam);

                    await cmd.ExecuteNonQueryAsync();

                    res.Success = successParam.Value != null && successParam.Value != DBNull.Value && Convert.ToBoolean(successParam.Value);
                    res.Message = res.Success ? "Product deleted successfully." : "Product not found or access denied.";
                }
                catch (Exception ex)
                {
                    strDBError = JsonConvert.SerializeObject(ex);
                    res.Success = false;
                    res.Message = "Database error while deleting product.";
                }
                finally
                {
                    if (connection.State == ConnectionState.Open) await connection.CloseAsync();
                }
            }

            return new Tuple<DeleteRes, int, string>(res, res.Success ? 1 : 0, strDBError);
        }

        public async Task<Tuple<int, int, string>> GetActiveProductCount(int? userId = null)
        {
            string strDBError = string.Empty;
            int count = 0;

            using (var connection = new SqlConnection(_connectionString))
            {
                try
                {
                    await connection.OpenAsync();

                    using var cmd = new SqlCommand("dbo.sp_GetActiveProductCount", connection);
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

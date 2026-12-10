using Microsoft.Data.SqlClient;
using System.Data;
using TestMVC.Interface;
using TestMVC.Models;
using Utility;

namespace TestMVC.Repository
{
    public class SalesReturnRepository : ISalesReturnRepository
    {
        private readonly string _connectionString;

        public SalesReturnRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection missing");
        }

        public async Task<List<SalesReturn>> GetSalesReturns(string? search = null, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetSalesReturns", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Search", (object?)search ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToList<SalesReturn>();
        }

        public async Task<InvoiceForReturnRes?> GetInvoiceForReturn(long salesInvoiceId, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetInvoiceForReturn", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@SalesInvoiceId", salesInvoiceId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            var inv = reader.DataReaderMapToSingle<InvoiceForReturnRes>();
            if (inv == null) return null;

            if (await reader.NextResultAsync())
            {
                inv.Items = reader.DataReaderMapToList<InvoiceReturnLineItem>();
            }

            return inv;
        }

        public async Task<(bool Success, string Message, long SalesReturnId)> CreateSalesReturn(CreateSalesReturnReq req, int userId)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_CreateSalesReturn", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@SalesInvoiceId", req.SalesInvoiceId);
            cmd.Parameters.AddWithValue("@SalesInvoiceItemId", req.SalesInvoiceItemId);
            cmd.Parameters.AddWithValue("@ProductId", req.ProductId);
            cmd.Parameters.AddWithValue("@DeviceUnitId", (object?)req.DeviceUnitId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Quantity", req.Quantity > 0 ? req.Quantity : 1);
            cmd.Parameters.AddWithValue("@ReturnCondition", string.IsNullOrWhiteSpace(req.ReturnCondition) ? "Good" : req.ReturnCondition);
            cmd.Parameters.AddWithValue("@RefundAmount", req.RefundAmount);
            cmd.Parameters.AddWithValue("@RefundMethodId", (object?)req.RefundMethodId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Reason", (object?)req.Reason ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UserId", userId);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                bool success = !reader.IsDBNull(0) && Convert.ToBoolean(reader.GetValue(0));
                string message = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                long returnId = reader.FieldCount > 2 && !reader.IsDBNull(2) ? Convert.ToInt64(reader.GetValue(2)) : 0L;
                return (success, message, returnId);
            }

            return (false, "Unable to process return.", 0L);
        }
    }
}

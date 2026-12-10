using Microsoft.Data.SqlClient;
using System.Data;
using TestMVC.Interface;
using TestMVC.Models;
using Utility;

namespace TestMVC.Repository
{
    public class DeviceUnitRepository : IDeviceUnitRepository
    {
        private readonly string _connectionString;

        public DeviceUnitRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection missing");
        }

        public async Task<List<DeviceUnit>> GetDeviceUnits(string? search = null, byte? status = null, int? productId = null, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetDeviceUnits", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Status", (object?)status ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@ProductId", (object?)productId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Search", (object?)search ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToList<DeviceUnit>();
        }

        public async Task<DeviceUnit?> GetDeviceUnitById(long deviceUnitId, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetDeviceUnitById", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@DeviceUnitId", deviceUnitId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToSingle<DeviceUnit>();
        }

        public async Task<DeviceUnit?> GetDeviceByIMEI(string imei, int? userId = null)
        {
            if (string.IsNullOrWhiteSpace(imei)) return null;

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetDeviceByIMEI", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@IMEI", imei.Trim());
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToSingle<DeviceUnit>();
        }

        public async Task<List<DeviceUnit>> GetAvailableDevicesForProduct(int productId, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetAvailableDevicesForProduct", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@ProductId", productId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToList<DeviceUnit>();
        }

        public async Task<bool> UpdateDeviceStatus(long deviceUnitId, byte status, string? notes = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_UpdateDeviceStatus", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Id", deviceUnitId);
            cmd.Parameters.AddWithValue("@Status", status);
            cmd.Parameters.AddWithValue("@Notes", (object?)notes ?? DBNull.Value);

            var res = await cmd.ExecuteScalarAsync();
            return res != null && Convert.ToInt32(res) > 0;
        }

        public async Task<int> GetInStockDeviceCount(int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetInStockDeviceCount", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            var res = await cmd.ExecuteScalarAsync();
            return res != null ? Convert.ToInt32(res) : 0;
        }

        public async Task<decimal> GetTotalStockValue(int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetTotalStockValue", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            var res = await cmd.ExecuteScalarAsync();
            return res != null && res != DBNull.Value ? Convert.ToDecimal(res) : 0;
        }

        public async Task<IMEILifecycleRes?> GetIMEILifecycle(string imei, int? userId = null)
        {
            if (string.IsNullOrWhiteSpace(imei)) return null;

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetIMEILifecycle", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@IMEI", imei.Trim());
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            var device = reader.DataReaderMapToSingle<IMEILifecycleHeader>();
            if (device == null) return null;

            var result = new IMEILifecycleRes { Device = device };

            if (await reader.NextResultAsync())
            {
                result.Sale = reader.DataReaderMapToSingle<IMEISaleHistory>();
            }

            if (await reader.NextResultAsync())
            {
                result.Repairs = reader.DataReaderMapToList<RepairJob>();
            }

            return result;
        }
    }
}

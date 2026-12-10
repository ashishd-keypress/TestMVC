using Microsoft.Data.SqlClient;
using System.Data;
using TestMVC.Interface;
using TestMVC.Models;
using Utility;

namespace TestMVC.Repository
{
    public class RepairRepository : IRepairRepository
    {
        private readonly string _connectionString;

        public RepairRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection missing");
        }

        public async Task<List<RepairJob>> GetRepairJobs(string? search = null, string? status = null, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetRepairJobs", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Search", (object?)search ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Status", (object?)status ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToList<RepairJob>();
        }

        public async Task<RepairJob?> GetRepairJobById(long repairJobId, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetRepairJobById", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@RepairJobId", repairJobId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            var job = reader.DataReaderMapToSingle<RepairJob>();
            if (job == null) return null;

            if (await reader.NextResultAsync())
            {
                job.Parts = reader.DataReaderMapToList<RepairJobPart>();
            }

            if (await reader.NextResultAsync())
            {
                job.History = reader.DataReaderMapToList<RepairStatusHistory>();
            }

            return job;
        }

        public async Task<long> SaveRepairJob(RepairJob job)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_SaveRepairJob", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@RepairJobId", job.RepairJobId);
            cmd.Parameters.AddWithValue("@CustomerId", (object?)job.CustomerId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@CustomerName", (object?)job.CustomerName ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@CustomerPhone", (object?)job.CustomerPhone ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@DeviceUnitId", (object?)job.DeviceUnitId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@DeviceModelName", job.DeviceModelName);
            cmd.Parameters.AddWithValue("@IMEIOrSerial", (object?)job.IMEIOrSerial ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@ProblemDescription", job.ProblemDescription);
            cmd.Parameters.AddWithValue("@EstimatedCost", job.EstimatedCost);
            cmd.Parameters.AddWithValue("@RepairCost", job.RepairCost);
            cmd.Parameters.AddWithValue("@AdvancePaid", job.AdvancePaid);
            cmd.Parameters.AddWithValue("@Priority", job.Priority ?? "Normal");
            cmd.Parameters.AddWithValue("@TechnicianName", (object?)job.TechnicianName ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@PasscodeOrPattern", (object?)job.PasscodeOrPattern ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@AccessoriesReceived", (object?)job.AccessoriesReceived ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@EstimatedDeliveryDate", (object?)job.EstimatedDeliveryDate ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@WarrantyDays", job.WarrantyDays > 0 ? job.WarrantyDays : 30);
            cmd.Parameters.AddWithValue("@TechnicianNotes", (object?)job.TechnicianNotes ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UserId", (object?)job.UserId ?? 1);

            var res = await cmd.ExecuteScalarAsync();
            return res != null && res != DBNull.Value ? Convert.ToInt64(res) : 0L;
        }

        public async Task<(bool Success, string Message)> UpdateRepairStatus(long repairJobId, string newStatus, decimal? finalCost, string? remarks, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_UpdateRepairStatus", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@RepairJobId", repairJobId);
            cmd.Parameters.AddWithValue("@NewStatus", newStatus);
            cmd.Parameters.AddWithValue("@FinalRepairCost", (object?)finalCost ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Remarks", (object?)remarks ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                bool success = !reader.IsDBNull(0) && Convert.ToBoolean(reader.GetValue(0));
                string message = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                return (success, message);
            }

            return (false, "Unable to update repair status.");
        }

        public async Task<(bool Success, string Message)> AddRepairPart(AddRepairPartReq req, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_AddRepairPart", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@RepairJobId", req.RepairJobId);
            cmd.Parameters.AddWithValue("@ProductId", req.ProductId);
            cmd.Parameters.AddWithValue("@Quantity", req.Quantity > 0 ? req.Quantity : 1);
            cmd.Parameters.AddWithValue("@UnitCost", (object?)req.UnitCost ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                bool success = !reader.IsDBNull(0) && Convert.ToBoolean(reader.GetValue(0));
                string message = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                return (success, message);
            }

            return (false, "Unable to add spare part.");
        }

        public async Task<bool> DeleteRepairJob(long repairJobId, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_DeleteRepairJob", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@RepairJobId", repairJobId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            var res = await cmd.ExecuteScalarAsync();
            return res != null && Convert.ToInt32(res) > 0;
        }
    }
}

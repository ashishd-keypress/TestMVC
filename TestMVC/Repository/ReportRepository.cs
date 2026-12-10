using Microsoft.Data.SqlClient;
using System.Data;
using TestMVC.Interface;
using TestMVC.Models;
using Utility;

namespace TestMVC.Repository
{
    public class ReportRepository : IReportRepository
    {
        private readonly string _connectionString;

        public ReportRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection missing");
        }

        public async Task<BusinessReportViewModel> GetBusinessReport(DateTime startDate, DateTime endDate, int? userId = null)
        {
            var vm = new BusinessReportViewModel
            {
                StartDate = startDate.Date,
                EndDate = endDate.Date
            };

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetBusinessReport", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@StartDate", startDate.Date);
            cmd.Parameters.AddWithValue("@EndDate", endDate.Date);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            vm.Summary = reader.DataReaderMapToSingle<BusinessReportSummary>() ?? new BusinessReportSummary();

            if (await reader.NextResultAsync())
                vm.LowStockItems = reader.DataReaderMapToList<LowStockAlertItem>();

            if (await reader.NextResultAsync())
                vm.TopProducts = reader.DataReaderMapToList<TopSellingProductItem>();

            if (await reader.NextResultAsync())
                vm.CustomerDues = reader.DataReaderMapToList<CustomerDueItem>();

            return vm;
        }
    }
}

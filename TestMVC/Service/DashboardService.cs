using Microsoft.Data.SqlClient;
using System.Data;
using TestMVC.Interface;
using TestMVC.Models;
using TestMVC.Models.ReqRes;
using Utility;

namespace TestMVC.Service
{
    public class DashboardService : IDashboardService
    {
        private readonly string _connectionString;
        private readonly IProductRepository _productRepository;
        private readonly IBrandRepository _brandRepository;
        private readonly ICategoryRepository _categoryRepository;

        public DashboardService(
            IConfiguration configuration,
            IProductRepository productRepository,
            IBrandRepository brandRepository,
            ICategoryRepository categoryRepository)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection is missing in appsettings.json");
            _productRepository = productRepository;
            _brandRepository = brandRepository;
            _categoryRepository = categoryRepository;
        }

        public async Task<Tuple<GetDashboardStatsRes, int, string>> GetDashboardStats(int? userId = null)
        {
            string dbError = string.Empty;
            var stats = new GetDashboardStatsRes();

            try
            {
                var prodTask = _productRepository.GetActiveProductCount(userId);
                var brandTask = _brandRepository.GetActiveBrandCount(userId);
                var catTask = _categoryRepository.GetActiveCategoryCount(userId);
                await Task.WhenAll(prodTask, brandTask, catTask);

                stats.TotalProducts = prodTask.Result.Item1;
                stats.TotalBrands = brandTask.Result.Item1;
                stats.TotalCategories = catTask.Result.Item1;

                if (!string.IsNullOrEmpty(prodTask.Result.Item3)) dbError += prodTask.Result.Item3 + "; ";
                if (!string.IsNullOrEmpty(brandTask.Result.Item3)) dbError += brandTask.Result.Item3 + "; ";
                if (!string.IsNullOrEmpty(catTask.Result.Item3)) dbError += catTask.Result.Item3 + "; ";
            }
            catch (Exception ex)
            {
                dbError = ex.Message;
            }

            return new Tuple<GetDashboardStatsRes, int, string>(stats, 1, dbError);
        }

        public async Task<Tuple<DashboardViewModel, string>> GetDashboardOverviewAsync(int? userId = null)
        {
            var vm = new DashboardViewModel();
            string dbError = string.Empty;

            using var connection = new SqlConnection(_connectionString);
            try
            {
                await connection.OpenAsync();
                using var cmd = new SqlCommand("dbo.sp_GetDashboardOverview", connection);
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    vm.TotalProducts = reader.IsDBNull(0) ? 0 : Convert.ToInt32(reader.GetValue(0));
                    vm.TotalBrands = reader.IsDBNull(1) ? 0 : Convert.ToInt32(reader.GetValue(1));
                    vm.TotalCategories = reader.IsDBNull(2) ? 0 : Convert.ToInt32(reader.GetValue(2));
                    vm.TotalCustomers = reader.IsDBNull(3) ? 0 : Convert.ToInt32(reader.GetValue(3));
                    vm.TotalSuppliers = reader.IsDBNull(4) ? 0 : Convert.ToInt32(reader.GetValue(4));
                    vm.TotalInStockDevices = reader.IsDBNull(5) ? 0 : Convert.ToInt32(reader.GetValue(5));
                    vm.TotalStockValue = reader.IsDBNull(6) ? 0m : Convert.ToDecimal(reader.GetValue(6));
                    vm.TodaySalesAmount = reader.IsDBNull(7) ? 0m : Convert.ToDecimal(reader.GetValue(7));
                    vm.MonthlySalesAmount = reader.IsDBNull(8) ? 0m : Convert.ToDecimal(reader.GetValue(8));
                    vm.MonthlyExpenseAmount = reader.IsDBNull(9) ? 0m : Convert.ToDecimal(reader.GetValue(9));
                    vm.TotalReceivableDue = reader.IsDBNull(10) ? 0m : Convert.ToDecimal(reader.GetValue(10));
                    vm.OpenRepairJobs = reader.IsDBNull(11) ? 0 : Convert.ToInt32(reader.GetValue(11));
                    vm.LowStockCount = reader.IsDBNull(12) ? 0 : Convert.ToInt32(reader.GetValue(12));
                }

                if (await reader.NextResultAsync())
                {
                    vm.RecentInvoices = reader.DataReaderMapToList<SalesInvoice>();
                }

                if (await reader.NextResultAsync())
                {
                    vm.RecentDevices = reader.DataReaderMapToList<DeviceUnit>();
                }
            }
            catch (Exception ex)
            {
                dbError = ex.Message;
            }

            return new Tuple<DashboardViewModel, string>(vm, dbError);
        }
    }
}

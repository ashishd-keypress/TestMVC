using TestMVC.Models;
using TestMVC.Models.ReqRes;

namespace TestMVC.Interface
{
    public interface IDashboardService
    {
        Task<Tuple<GetDashboardStatsRes, int, string>> GetDashboardStats(int? userId = null);
        Task<Tuple<DashboardViewModel, string>> GetDashboardOverviewAsync(int? userId = null);
    }
}

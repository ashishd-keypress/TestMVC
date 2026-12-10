using TestMVC.Models;

namespace TestMVC.Interface
{
    public interface IReportRepository
    {
        Task<BusinessReportViewModel> GetBusinessReport(DateTime startDate, DateTime endDate, int? userId = null);
    }

    public interface IReportService
    {
        Task<BusinessReportViewModel> GetBusinessReport(DateTime startDate, DateTime endDate, int? userId = null);
    }
}

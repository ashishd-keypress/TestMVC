using TestMVC.Interface;
using TestMVC.Models;

namespace TestMVC.Service
{
    public class ReportService : IReportService
    {
        private readonly IReportRepository _reportRepository;

        public ReportService(IReportRepository reportRepository)
        {
            _reportRepository = reportRepository;
        }

        public Task<BusinessReportViewModel> GetBusinessReport(DateTime startDate, DateTime endDate, int? userId = null)
            => _reportRepository.GetBusinessReport(startDate, endDate, userId);
    }
}

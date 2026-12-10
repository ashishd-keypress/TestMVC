using TestMVC.Interface;
using TestMVC.Models;

namespace TestMVC.Service
{
    public class SalesReturnService : ISalesReturnService
    {
        private readonly ISalesReturnRepository _salesReturnRepository;

        public SalesReturnService(ISalesReturnRepository salesReturnRepository)
        {
            _salesReturnRepository = salesReturnRepository;
        }

        public Task<List<SalesReturn>> GetSalesReturns(string? search = null, int? userId = null)
            => _salesReturnRepository.GetSalesReturns(search, userId);

        public Task<InvoiceForReturnRes?> GetInvoiceForReturn(long salesInvoiceId, int? userId = null)
            => _salesReturnRepository.GetInvoiceForReturn(salesInvoiceId, userId);

        public Task<(bool Success, string Message, long SalesReturnId)> CreateSalesReturn(CreateSalesReturnReq req, int userId)
            => _salesReturnRepository.CreateSalesReturn(req, userId);
    }
}

using TestMVC.Models;

namespace TestMVC.Interface
{
    public interface ISalesReturnRepository
    {
        Task<List<SalesReturn>> GetSalesReturns(string? search = null, int? userId = null);
        Task<InvoiceForReturnRes?> GetInvoiceForReturn(long salesInvoiceId, int? userId = null);
        Task<(bool Success, string Message, long SalesReturnId)> CreateSalesReturn(CreateSalesReturnReq req, int userId);
    }

    public interface ISalesReturnService
    {
        Task<List<SalesReturn>> GetSalesReturns(string? search = null, int? userId = null);
        Task<InvoiceForReturnRes?> GetInvoiceForReturn(long salesInvoiceId, int? userId = null);
        Task<(bool Success, string Message, long SalesReturnId)> CreateSalesReturn(CreateSalesReturnReq req, int userId);
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TestMVC.Interface;

namespace TestMVC.Controllers
{
    [Authorize]
    public class SalesReturnController : Controller
    {
        private readonly ISalesReturnService _salesReturnService;
        private readonly ISalesService _salesService;

        public SalesReturnController(ISalesReturnService salesReturnService, ISalesService salesService)
        {
            _salesReturnService = salesReturnService;
            _salesService = salesService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search)
        {
            int? currentUserId = Utility.Helper.GetUserId(User);
            var returns = await _salesReturnService.GetSalesReturns(search, currentUserId);
            ViewBag.Search = search;
            return View(returns);
        }

        [HttpGet]
        public async Task<IActionResult> Create(long? invoiceId = null)
        {
            int? currentUserId = Utility.Helper.GetUserId(User);
            var invoices = await _salesService.GetInvoices(userId: currentUserId);
            var paymentMethods = await _salesService.GetPaymentMethods(currentUserId, includeInactive: false);

            ViewBag.Invoices = invoices;
            ViewBag.PaymentMethods = paymentMethods;
            ViewBag.SelectedInvoiceId = invoiceId;
            return View();
        }
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using TestMVC.Interface;
using TestMVC.Models;

namespace TestMVC.Controllers
{
    [Authorize]
    public class RepairController : Controller
    {
        private readonly IRepairService _repairService;
        private readonly ICustomerService _customerService;
        private readonly IProductService _productService;

        public RepairController(
            IRepairService repairService,
            ICustomerService customerService,
            IProductService productService)
        {
            _repairService = repairService;
            _customerService = customerService;
            _productService = productService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search, string? status)
        {
            int? currentUserId = Utility.Helper.GetUserId(User);
            var jobs = await _repairService.GetRepairJobs(search, status, currentUserId);
            ViewBag.Search = search;
            ViewBag.SelectedStatus = status;
            return View(jobs);
        }

        [HttpGet]
        public async Task<IActionResult> Create(string? imei = null, string? model = null)
        {
            int? currentUserId = Utility.Helper.GetUserId(User);
            var customers = await _customerService.GetCustomers(userId: currentUserId);
            ViewBag.Customers = customers.Where(c => c.IsActive)
                .Select(c => new SelectListItem($"{c.CustomerName} ({c.Phone})", c.CustomerId.ToString()))
                .ToList();

            return View(new RepairJob
            {
                IMEIOrSerial = imei,
                DeviceModelName = model ?? string.Empty,
                EstimatedDeliveryDate = DateTime.Today.AddDays(1),
                WarrantyDays = 30
            });
        }

        [HttpGet]
        public async Task<IActionResult> Details(long id)
        {
            int? currentUserId = Utility.Helper.GetUserId(User);
            var job = await _repairService.GetRepairJobById(id, currentUserId);
            if (job == null)
            {
                TempData["Error"] = "Repair job sheet not found.";
                return RedirectToAction(nameof(Index));
            }

            var (products, _, _) = await _productService.GetProduct(new Models.ReqRes.GetProductReq
            {
                PageSize = 500,
                IsActive = true,
                UserId = currentUserId
            });
            ViewBag.SpareParts = products;
            return View(job);
        }

        [HttpGet]
        public async Task<IActionResult> JobSheet(long id)
        {
            int? currentUserId = Utility.Helper.GetUserId(User);
            var job = await _repairService.GetRepairJobById(id, currentUserId);
            if (job == null)
            {
                TempData["Error"] = "Repair job sheet not found.";
                return RedirectToAction(nameof(Index));
            }

            return View(job);
        }
    }
}

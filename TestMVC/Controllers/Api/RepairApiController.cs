using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using TestMVC.Interface;
using TestMVC.Models;
using TestMVC.Models.ReqRes;
using Utility;

namespace TestMVC.Controllers.Api
{
    [ApiController]
    [Authorize]
    [Route("api/Repair")]
    public class RepairApiController : ControllerBase
    {
        private readonly IRepairService _repairService;

        public RepairApiController(IRepairService repairService)
        {
            _repairService = repairService;
        }

        [HttpGet]
        [Route("repair_list_get")]
        public async Task<IActionResult> GetList([FromQuery] string? search = null, [FromQuery] string? status = null)
        {
            DateTime requestDate = DateTime.UtcNow;
            int? currentUserId = Helper.GetUserId(User);
            var jobs = await _repairService.GetRepairJobs(search, status, currentUserId);

            var data = jobs.Select(j => new
            {
                repairJobId = j.RepairJobId,
                jobNumber = j.JobNumber,
                customerId = j.CustomerId,
                customerName = j.CustomerName,
                customerPhone = j.CustomerPhone,
                deviceModelName = j.DeviceModelName,
                imeiOrSerial = j.IMEIOrSerial,
                problemDescription = j.ProblemDescription,
                estimatedCost = j.EstimatedCost,
                repairCost = j.RepairCost,
                advancePaid = j.AdvancePaid,
                status = j.Status,
                priority = j.Priority,
                technicianName = j.TechnicianName,
                receivedDateFormatted = j.ReceivedDate.ToString("yyyy-MM-dd hh:mm tt")
            }).ToList();

            Helper.EnqueueApiAuditLog("Repair\\List", requestDate, "api/Repair/repair_list_get", currentUserId, 200, true, $"Count={data.Count}");
            return Ok(new { Status = new TranStatus { Code = 0, ReturnMessage = "Success." }, Data = data, success = true, totalRecords = data.Count });
        }

        [HttpGet]
        [Route("repair_detail_get")]
        public async Task<IActionResult> GetById([FromQuery] long id)
        {
            int? currentUserId = Helper.GetUserId(User);
            var job = await _repairService.GetRepairJobById(id, currentUserId);
            if (job == null)
            {
                return NotFound(new { success = false, message = "Repair job not found." });
            }

            return Ok(new { Status = new TranStatus { Code = 0, ReturnMessage = "Success." }, Data = job, success = true });
        }

        [HttpPost]
        [Route("repair_detail_create")]
        public async Task<IActionResult> Create([FromBody] RepairJob? job)
        {
            DateTime requestDate = DateTime.UtcNow;
            int? currentUserId = Helper.GetUserId(User);

            if (job == null || !ModelState.IsValid)
            {
                string err = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Invalid repair job details.";
                return BadRequest(new { success = false, message = err });
            }

            job.RepairJobId = 0;
            job.UserId = currentUserId;
            long id = await _repairService.SaveRepairJob(job);
            if (id <= 0)
            {
                return BadRequest(new { success = false, message = "Unable to create repair job card." });
            }

            Helper.EnqueueApiAuditLog("Repair\\Create", requestDate, "api/Repair/repair_detail_create", currentUserId, 201, true, $"Id={id}");
            return StatusCode((int)HttpStatusCode.Created, new
            {
                Status = new TranStatus { Code = 0, ReturnMessage = "Repair job ticket created successfully." },
                id,
                success = true,
                message = "Repair job ticket created successfully.",
                redirectUrl = $"/Repair/Details/{id}"
            });
        }

        [HttpPut]
        [Route("repair_status_update")]
        public async Task<IActionResult> UpdateStatus([FromBody] UpdateRepairStatusReq? req)
        {
            DateTime requestDate = DateTime.UtcNow;
            int? currentUserId = Helper.GetUserId(User);
            if (req == null || req.Id <= 0 || string.IsNullOrWhiteSpace(req.NewStatus))
            {
                return BadRequest(new { success = false, message = "Invalid repair job or status." });
            }

            var (success, message) = await _repairService.UpdateRepairStatus(req.Id, req.NewStatus, req.FinalRepairCost, req.Remarks, currentUserId);
            Helper.EnqueueApiAuditLog("Repair\\Status", requestDate, "api/Repair/repair_status_update", currentUserId, success ? 200 : 400, success, message);

            if (!success) return BadRequest(new { success = false, message });

            var updated = await _repairService.GetRepairJobById(req.Id, currentUserId);
            return Ok(new { success = true, message, data = updated });
        }

        [HttpPost]
        [Route("repair_part_add")]
        public async Task<IActionResult> AddPart([FromBody] AddRepairPartReq? req)
        {
            DateTime requestDate = DateTime.UtcNow;
            int? currentUserId = Helper.GetUserId(User);
            if (req == null || req.RepairJobId <= 0 || req.ProductId <= 0)
            {
                return BadRequest(new { success = false, message = "Please select a valid spare part." });
            }

            var (success, message) = await _repairService.AddRepairPart(req, currentUserId);
            Helper.EnqueueApiAuditLog("Repair\\AddPart", requestDate, "api/Repair/repair_part_add", currentUserId, success ? 200 : 400, success, message);

            if (!success) return BadRequest(new { success = false, message });

            var updated = await _repairService.GetRepairJobById(req.RepairJobId, currentUserId);
            return Ok(new { success = true, message, data = updated });
        }

        [HttpDelete]
        [Route("repair_delete")]
        public async Task<IActionResult> Delete([FromQuery] long id)
        {
            int? currentUserId = Helper.GetUserId(User);
            bool deleted = await _repairService.DeleteRepairJob(id, currentUserId);
            if (!deleted) return NotFound(new { success = false, message = "Repair job not found." });
            return Ok(new { success = true, message = "Repair ticket deleted." });
        }
    }
}

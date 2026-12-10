using TestMVC.Interface;
using TestMVC.Models;

namespace TestMVC.Service
{
    public class RepairService : IRepairService
    {
        private readonly IRepairRepository _repairRepository;

        public RepairService(IRepairRepository repairRepository)
        {
            _repairRepository = repairRepository;
        }

        public Task<List<RepairJob>> GetRepairJobs(string? search = null, string? status = null, int? userId = null)
            => _repairRepository.GetRepairJobs(search, status, userId);

        public Task<RepairJob?> GetRepairJobById(long repairJobId, int? userId = null)
            => _repairRepository.GetRepairJobById(repairJobId, userId);

        public Task<long> SaveRepairJob(RepairJob job)
            => _repairRepository.SaveRepairJob(job);

        public Task<(bool Success, string Message)> UpdateRepairStatus(long repairJobId, string newStatus, decimal? finalCost, string? remarks, int? userId = null)
            => _repairRepository.UpdateRepairStatus(repairJobId, newStatus, finalCost, remarks, userId);

        public Task<(bool Success, string Message)> AddRepairPart(AddRepairPartReq req, int? userId = null)
            => _repairRepository.AddRepairPart(req, userId);

        public Task<bool> DeleteRepairJob(long repairJobId, int? userId = null)
            => _repairRepository.DeleteRepairJob(repairJobId, userId);
    }
}

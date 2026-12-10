using TestMVC.Models;

namespace TestMVC.Interface
{
    public interface IRepairRepository
    {
        Task<List<RepairJob>> GetRepairJobs(string? search = null, string? status = null, int? userId = null);
        Task<RepairJob?> GetRepairJobById(long repairJobId, int? userId = null);
        Task<long> SaveRepairJob(RepairJob job);
        Task<(bool Success, string Message)> UpdateRepairStatus(long repairJobId, string newStatus, decimal? finalCost, string? remarks, int? userId = null);
        Task<(bool Success, string Message)> AddRepairPart(AddRepairPartReq req, int? userId = null);
        Task<bool> DeleteRepairJob(long repairJobId, int? userId = null);
    }

    public interface IRepairService
    {
        Task<List<RepairJob>> GetRepairJobs(string? search = null, string? status = null, int? userId = null);
        Task<RepairJob?> GetRepairJobById(long repairJobId, int? userId = null);
        Task<long> SaveRepairJob(RepairJob job);
        Task<(bool Success, string Message)> UpdateRepairStatus(long repairJobId, string newStatus, decimal? finalCost, string? remarks, int? userId = null);
        Task<(bool Success, string Message)> AddRepairPart(AddRepairPartReq req, int? userId = null);
        Task<bool> DeleteRepairJob(long repairJobId, int? userId = null);
    }
}

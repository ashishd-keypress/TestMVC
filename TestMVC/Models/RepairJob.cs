using System.ComponentModel.DataAnnotations;

namespace TestMVC.Models
{
    public class RepairJob
    {
        public long RepairJobId { get; set; }
        public string? JobNumber { get; set; }
        public long? WarrantyClaimId { get; set; }
        public long? CustomerId { get; set; }

        [Display(Name = "Customer Name")]
        [StringLength(150)]
        public string? CustomerName { get; set; }

        [Display(Name = "Customer Phone")]
        [StringLength(30)]
        public string? CustomerPhone { get; set; }

        public long? DeviceUnitId { get; set; }

        [Required(ErrorMessage = "Device / Model Name is required.")]
        [Display(Name = "Device / Model Name")]
        [StringLength(150)]
        public string DeviceModelName { get; set; } = string.Empty;

        [Display(Name = "IMEI / Serial Number")]
        [StringLength(100)]
        public string? IMEIOrSerial { get; set; }

        public DateTime ReceivedDate { get; set; } = DateTime.UtcNow;

        [Required(ErrorMessage = "Problem description is required.")]
        [Display(Name = "Problem / Fault Description")]
        public string ProblemDescription { get; set; } = string.Empty;

        [Display(Name = "Estimated Cost (₹)")]
        [Range(0, 10000000)]
        public decimal EstimatedCost { get; set; }

        [Display(Name = "Final Repair Cost (₹)")]
        [Range(0, 10000000)]
        public decimal RepairCost { get; set; }

        [Display(Name = "Advance Paid (₹)")]
        [Range(0, 10000000)]
        public decimal AdvancePaid { get; set; }

        public string Status { get; set; } = "Received";
        public string Priority { get; set; } = "Normal";
        public string? TechnicianName { get; set; }
        public string? PasscodeOrPattern { get; set; }
        public string? AccessoriesReceived { get; set; }
        public DateTime? EstimatedDeliveryDate { get; set; }
        public int WarrantyDays { get; set; } = 30;
        public DateTime? CompletedDate { get; set; }
        public DateTime? DeliveredDate { get; set; }
        public string? TechnicianNotes { get; set; }
        public int? UserId { get; set; }

        public List<RepairJobPart> Parts { get; set; } = new();
        public List<RepairStatusHistory> History { get; set; } = new();
    }

    public class RepairJobPart
    {
        public long RepairJobPartId { get; set; }
        public long RepairJobId { get; set; }
        public int ProductId { get; set; }
        public string? ProductName { get; set; }
        public int Quantity { get; set; } = 1;
        public decimal UnitCost { get; set; }
        public decimal TotalCost { get; set; }
    }

    public class RepairStatusHistory
    {
        public long HistoryId { get; set; }
        public long RepairJobId { get; set; }
        public string? PreviousStatus { get; set; }
        public string NewStatus { get; set; } = string.Empty;
        public string? Remarks { get; set; }
        public DateTime ChangedAt { get; set; }
        public int? ChangedBy { get; set; }
    }

    public class UpdateRepairStatusReq
    {
        public long Id { get; set; }
        [Required]
        public string NewStatus { get; set; } = "InRepair";
        public decimal? FinalRepairCost { get; set; }
        public string? Remarks { get; set; }
    }

    public class AddRepairPartReq
    {
        public long RepairJobId { get; set; }
        public int ProductId { get; set; }
        public int Quantity { get; set; } = 1;
        public decimal? UnitCost { get; set; }
    }
}

namespace TestMVC.Models
{
    public class BusinessReportSummary
    {
        public decimal SalesRevenue { get; set; }
        public int SalesCount { get; set; }
        public decimal CostOfGoodsSold { get; set; }
        public decimal GrossProfit { get; set; }
        public decimal PurchaseTotal { get; set; }
        public decimal ExpenseTotal { get; set; }
        public decimal ReturnsTotal { get; set; }
        public decimal RepairRevenue { get; set; }
        public decimal NetProfit { get; set; }
        public decimal CustomerDueReceivable { get; set; }
    }

    public class LowStockAlertItem
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? Brand { get; set; }
        public string? Category { get; set; }
        public int QuantityOnHand { get; set; }
        public int ReorderLevel { get; set; }
        public decimal SellingPrice { get; set; }
    }

    public class TopSellingProductItem
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? Brand { get; set; }
        public int UnitsSold { get; set; }
        public decimal TotalSales { get; set; }
    }

    public class CustomerDueItem
    {
        public long CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public decimal DueBalance { get; set; }
    }

    public class BusinessReportViewModel
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public BusinessReportSummary Summary { get; set; } = new();
        public List<LowStockAlertItem> LowStockItems { get; set; } = new();
        public List<TopSellingProductItem> TopProducts { get; set; } = new();
        public List<CustomerDueItem> CustomerDues { get; set; } = new();
    }

    public class IMEILifecycleHeader
    {
        public long DeviceUnitId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? Brand { get; set; }
        public string? Category { get; set; }
        public string? RAM { get; set; }
        public string? Storage { get; set; }
        public string? Color { get; set; }
        public int WarrantyMonths { get; set; } = 12;
        public string? IMEI1 { get; set; }
        public string? IMEI2 { get; set; }
        public string? SerialNumber { get; set; }
        public byte CurrentStatus { get; set; }
        public decimal? CostPrice { get; set; }
        public decimal SellingPrice { get; set; }
        public DateTime? WarrantyStartDate { get; set; }
        public DateTime? WarrantyEndDate { get; set; }
        public string? Notes { get; set; }
        public DateTime CreatedDate { get; set; }
        public long? PurchaseId { get; set; }
        public string? PurchaseInvoiceNumber { get; set; }
        public DateTime? PurchaseDate { get; set; }
        public string? SupplierName { get; set; }
        public string? SupplierPhone { get; set; }

        public string StatusName => CurrentStatus switch
        {
            1 => "In Stock",
            2 => "Reserved",
            3 => "Sold",
            4 => "Returned",
            5 => "Under Repair",
            6 => "Damaged",
            _ => "Unknown"
        };
    }

    public class IMEISaleHistory
    {
        public long SalesInvoiceId { get; set; }
        public string? InvoiceNumber { get; set; }
        public DateTime InvoiceDate { get; set; }
        public decimal GrandTotal { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal DueAmount { get; set; }
        public string? InvoiceStatus { get; set; }
        public decimal SoldUnitPrice { get; set; }
        public bool IsReturned { get; set; }
        public long? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
    }

    public class IMEILifecycleRes
    {
        public IMEILifecycleHeader? Device { get; set; }
        public IMEISaleHistory? Sale { get; set; }
        public List<RepairJob> Repairs { get; set; } = new();
    }
}

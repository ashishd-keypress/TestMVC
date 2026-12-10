using System.ComponentModel.DataAnnotations;

namespace TestMVC.Models
{
    public class SalesReturn
    {
        public long SalesReturnId { get; set; }
        public string? ReturnNumber { get; set; }
        public long SalesInvoiceId { get; set; }
        public string? InvoiceNumber { get; set; }
        public long? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public DateTime ReturnDate { get; set; } = DateTime.UtcNow;
        public string? Reason { get; set; }
        public decimal RefundAmount { get; set; }
        public string Status { get; set; } = "Approved";
        public int? RefundMethodId { get; set; }
        public string? RefundMethodName { get; set; }
        public int TotalReturnedQty { get; set; }
        public int? UserId { get; set; }
    }

    public class InvoiceReturnLineItem
    {
        public long SalesInvoiceItemId { get; set; }
        public long SalesInvoiceId { get; set; }
        public int ProductId { get; set; }
        public string? ProductName { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalAmount { get; set; }
        public long? DeviceUnitId { get; set; }
        public string? IMEI1 { get; set; }
        public string? IMEI2 { get; set; }
        public bool IsReturned { get; set; }
        public int AlreadyReturnedQty { get; set; }
    }

    public class InvoiceForReturnRes
    {
        public long SalesInvoiceId { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public long? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public decimal GrandTotal { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal DueAmount { get; set; }
        public string Status { get; set; } = string.Empty;
        public List<InvoiceReturnLineItem> Items { get; set; } = new();
    }

    public class CreateSalesReturnReq
    {
        [Range(1, long.MaxValue, ErrorMessage = "Please select a sales invoice.")]
        public long SalesInvoiceId { get; set; }

        [Range(1, long.MaxValue, ErrorMessage = "Please select an invoice item to return.")]
        public long SalesInvoiceItemId { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Product is required.")]
        public int ProductId { get; set; }

        public long? DeviceUnitId { get; set; }

        [Range(1, 1000, ErrorMessage = "Quantity must be at least 1.")]
        public int Quantity { get; set; } = 1;

        public string ReturnCondition { get; set; } = "Good";

        [Range(0, 10000000, ErrorMessage = "Refund amount cannot be negative.")]
        public decimal RefundAmount { get; set; }

        public int? RefundMethodId { get; set; }
        public string? Reason { get; set; }
    }

    public class CollectPaymentReq
    {
        [Range(1, long.MaxValue)]
        public long SalesInvoiceId { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Please select a payment mode.")]
        public int PaymentMethodId { get; set; }

        [Range(0.01, 100000000, ErrorMessage = "Amount must be greater than zero.")]
        public decimal Amount { get; set; }

        public string? TransactionReference { get; set; }
    }
}

using Microsoft.Data.SqlClient;
using System.Data;
using TestMVC.Interface;
using TestMVC.Models;
using Utility;

namespace TestMVC.Repository
{
    public class SalesRepository : ISalesRepository
    {
        private readonly string _connectionString;

        public SalesRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection missing");
        }

        public async Task<List<SalesInvoice>> GetInvoices(string? search = null, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetSalesInvoices", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Search", (object?)search ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToList<SalesInvoice>();
        }

        public async Task<SalesInvoice?> GetInvoiceById(long invoiceId, int? userId = null)
        {
            SalesInvoice? invoice = null;
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using (var cmd = new SqlCommand("dbo.sp_GetSalesInvoiceById", connection))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.AddWithValue("@InvoiceId", invoiceId);
                cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

                using var reader = await cmd.ExecuteReaderAsync();
                invoice = reader.DataReaderMapToSingle<SalesInvoice>();

                if (invoice != null && await reader.NextResultAsync())
                {
                    invoice.Items = reader.DataReaderMapToList<SalesInvoiceItem>();
                }
            }

            return invoice;
        }

        public async Task<long> CreateSalesInvoice(SalesInvoice invoice)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
            using var transaction = connection.BeginTransaction();

            try
            {
                // Generate Invoice Number if not set
                if (string.IsNullOrWhiteSpace(invoice.InvoiceNumber))
                {
                    invoice.InvoiceNumber = $"INV-{DateTime.Now:yyyyMMdd}-{new Random().Next(1000, 9999)}";
                }

                int effectiveUserId = invoice.UserId ?? (invoice.CreatedBy.HasValue ? invoice.CreatedBy.Value : 1);

                // 1. Insert Sales Invoice Header via Stored Procedure
                long invoiceId;
                using (var headerCmd = new SqlCommand("dbo.sp_SaveSalesInvoiceHeader", connection, transaction))
                {
                    headerCmd.CommandType = CommandType.StoredProcedure;
                    headerCmd.Parameters.AddWithValue("@BranchId", invoice.BranchId > 0 ? invoice.BranchId : 1);
                    headerCmd.Parameters.AddWithValue("@CustomerId", (object?)invoice.CustomerId ?? DBNull.Value);
                    headerCmd.Parameters.AddWithValue("@InvoiceNumber", invoice.InvoiceNumber);
                    headerCmd.Parameters.AddWithValue("@SubTotal", invoice.SubTotal);
                    headerCmd.Parameters.AddWithValue("@Discount", invoice.Discount);
                    headerCmd.Parameters.AddWithValue("@TaxAmount", invoice.TaxAmount);
                    headerCmd.Parameters.AddWithValue("@GrandTotal", invoice.GrandTotal);
                    headerCmd.Parameters.AddWithValue("@PaidAmount", invoice.PaidAmount);
                    headerCmd.Parameters.AddWithValue("@DueAmount", invoice.DueAmount);
                    headerCmd.Parameters.AddWithValue("@Status", invoice.Status ?? "Completed");
                    headerCmd.Parameters.AddWithValue("@Notes", (object?)invoice.Notes ?? DBNull.Value);
                    headerCmd.Parameters.AddWithValue("@UserId", effectiveUserId);

                    var invoiceIdParam = new SqlParameter("@InvoiceId", SqlDbType.BigInt) { Direction = ParameterDirection.Output };
                    headerCmd.Parameters.Add(invoiceIdParam);

                    await headerCmd.ExecuteNonQueryAsync();
                    invoiceId = Convert.ToInt64(invoiceIdParam.Value);
                    invoice.SalesInvoiceId = invoiceId;
                }

                // 2. Insert Invoice Items and Update Inventory via Stored Procedure
                foreach (var item in invoice.Items)
                {
                    using var itemCmd = new SqlCommand("dbo.sp_SaveSalesInvoiceItem", connection, transaction);
                    itemCmd.CommandType = CommandType.StoredProcedure;
                    itemCmd.Parameters.AddWithValue("@SalesInvoiceId", invoiceId);
                    itemCmd.Parameters.AddWithValue("@ProductId", item.ProductId);
                    itemCmd.Parameters.AddWithValue("@Quantity", item.Quantity);
                    itemCmd.Parameters.AddWithValue("@UnitPrice", item.UnitPrice);
                    itemCmd.Parameters.AddWithValue("@Discount", item.Discount);
                    itemCmd.Parameters.AddWithValue("@TaxAmount", item.TaxAmount);
                    itemCmd.Parameters.AddWithValue("@TotalAmount", item.TotalAmount);
                    itemCmd.Parameters.AddWithValue("@DeviceUnitId", (object?)item.DeviceUnitId ?? DBNull.Value);

                    await itemCmd.ExecuteNonQueryAsync();
                }

                // 3. Record Payment via Stored Procedure
                if (invoice.PaidAmount > 0)
                {
                    int paymentMethodId = invoice.PaymentMethodId;
                    if (paymentMethodId <= 0)
                    {
                        // Retrieve first active payment method for user
                        using var pmCmd = new SqlCommand("dbo.sp_GetPaymentMethods", connection, transaction);
                        pmCmd.CommandType = CommandType.StoredProcedure;
                        pmCmd.Parameters.AddWithValue("@UserId", effectiveUserId);
                        using var pmReader = await pmCmd.ExecuteReaderAsync();
                        if (await pmReader.ReadAsync())
                        {
                            paymentMethodId = pmReader.GetInt32(0);
                        }
                        else
                        {
                            paymentMethodId = 1;
                        }
                    }

                    using var payCmd = new SqlCommand("dbo.sp_RecordSalesPayment", connection, transaction);
                    payCmd.CommandType = CommandType.StoredProcedure;
                    payCmd.Parameters.AddWithValue("@SalesInvoiceId", invoiceId);
                    payCmd.Parameters.AddWithValue("@PaymentMethodId", paymentMethodId);
                    payCmd.Parameters.AddWithValue("@Amount", invoice.PaidAmount);
                    payCmd.Parameters.AddWithValue("@TransactionReference", (object?)invoice.TransactionReference ?? DBNull.Value);
                    await payCmd.ExecuteNonQueryAsync();
                }

                // 4. Update Customer Balance if due amount > 0 via Stored Procedure
                if (invoice.CustomerId.HasValue && invoice.CustomerId.Value > 0 && invoice.DueAmount > 0)
                {
                    using var custCmd = new SqlCommand("dbo.sp_UpdateCustomerBalance", connection, transaction);
                    custCmd.CommandType = CommandType.StoredProcedure;
                    custCmd.Parameters.AddWithValue("@CustomerId", invoice.CustomerId.Value);
                    custCmd.Parameters.AddWithValue("@DueAmount", invoice.DueAmount);
                    await custCmd.ExecuteNonQueryAsync();
                }

                transaction.Commit();
                return invoiceId;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

        public async Task<List<PaymentMethod>> GetPaymentMethods(int? userId = null, bool includeInactive = false)
        {
            int effectiveUserId = userId.HasValue && userId.Value > 0 ? userId.Value : 1;
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetPaymentMethods", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@UserId", effectiveUserId);
            cmd.Parameters.AddWithValue("@IncludeInactive", includeInactive ? 1 : 0);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToList<PaymentMethod>();
        }

        public async Task<PaymentMethod?> GetPaymentMethodById(int paymentMethodId, int? userId = null)
        {
            if (paymentMethodId <= 0) return null;

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetPaymentMethodById", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@PaymentMethodId", paymentMethodId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToSingle<PaymentMethod>();
        }

        public async Task<(bool Success, string Message, PaymentMethod? PaymentMethod)> SavePaymentMethod(PaymentMethod paymentMethod)
        {
            string trimmedName = (paymentMethod.MethodName ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(trimmedName))
            {
                return (false, "Payment Mode name is required.", null);
            }
            if (trimmedName.Length > 100)
            {
                return (false, "Payment Mode name cannot exceed 100 characters.", null);
            }

            paymentMethod.MethodName = trimmedName;
            int ownerUserId = paymentMethod.UserId.HasValue && paymentMethod.UserId.Value > 0
                ? paymentMethod.UserId.Value
                : 1;

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_SavePaymentMethod", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@PaymentMethodId", paymentMethod.PaymentMethodId);
            cmd.Parameters.AddWithValue("@MethodName", trimmedName);
            cmd.Parameters.AddWithValue("@IsActive", paymentMethod.IsActive ? 1 : 0);
            cmd.Parameters.AddWithValue("@UserId", ownerUserId);

            var newIdParam = new SqlParameter("@NewId", SqlDbType.Int) { Direction = ParameterDirection.Output };
            var successParam = new SqlParameter("@Success", SqlDbType.Bit) { Direction = ParameterDirection.Output };
            var messageParam = new SqlParameter("@Message", SqlDbType.NVarChar, 250) { Direction = ParameterDirection.Output };
            cmd.Parameters.Add(newIdParam);
            cmd.Parameters.Add(successParam);
            cmd.Parameters.Add(messageParam);

            await cmd.ExecuteNonQueryAsync();

            bool success = successParam.Value != null && successParam.Value != DBNull.Value && Convert.ToBoolean(successParam.Value);
            string message = messageParam.Value?.ToString() ?? string.Empty;
            int newId = newIdParam.Value != null && newIdParam.Value != DBNull.Value ? Convert.ToInt32(newIdParam.Value) : 0;

            if (success)
            {
                paymentMethod.PaymentMethodId = newId > 0 ? newId : paymentMethod.PaymentMethodId;
                paymentMethod.UserId = ownerUserId;
                if (paymentMethod.PaymentMethodId > 0 && message.Contains("reactivated", StringComparison.OrdinalIgnoreCase))
                {
                    paymentMethod.IsActive = true;
                }
                return (true, message, paymentMethod);
            }

            return (false, message, null);
        }

        public async Task<(bool Success, bool IsActive, string Message)> TogglePaymentMethodStatus(int paymentMethodId, int? userId = null)
        {
            if (paymentMethodId <= 0)
            {
                return (false, false, "Invalid payment mode ID.");
            }

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_TogglePaymentMethodStatus", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@PaymentMethodId", paymentMethodId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            var successParam = new SqlParameter("@Success", SqlDbType.Bit) { Direction = ParameterDirection.Output };
            var newStatusParam = new SqlParameter("@NewStatus", SqlDbType.Bit) { Direction = ParameterDirection.Output };
            var messageParam = new SqlParameter("@Message", SqlDbType.NVarChar, 250) { Direction = ParameterDirection.Output };
            cmd.Parameters.Add(successParam);
            cmd.Parameters.Add(newStatusParam);
            cmd.Parameters.Add(messageParam);

            await cmd.ExecuteNonQueryAsync();

            bool success = successParam.Value != null && successParam.Value != DBNull.Value && Convert.ToBoolean(successParam.Value);
            bool isActive = newStatusParam.Value != null && newStatusParam.Value != DBNull.Value && Convert.ToBoolean(newStatusParam.Value);
            string message = messageParam.Value?.ToString() ?? string.Empty;

            return (success, isActive, message);
        }

        public async Task<(bool Success, string Message)> DeletePaymentMethod(int paymentMethodId, int? userId = null)
        {
            if (paymentMethodId <= 0)
            {
                return (false, "Invalid payment mode ID.");
            }

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_DeletePaymentMethod", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@PaymentMethodId", paymentMethodId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            var successParam = new SqlParameter("@Success", SqlDbType.Bit) { Direction = ParameterDirection.Output };
            var messageParam = new SqlParameter("@Message", SqlDbType.NVarChar, 250) { Direction = ParameterDirection.Output };
            cmd.Parameters.Add(successParam);
            cmd.Parameters.Add(messageParam);

            await cmd.ExecuteNonQueryAsync();

            bool success = successParam.Value != null && successParam.Value != DBNull.Value && Convert.ToBoolean(successParam.Value);
            string message = messageParam.Value?.ToString() ?? string.Empty;

            return (success, message);
        }

        public async Task<decimal> GetTodaySalesAmount(int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetTodaySalesAmount", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            var res = await cmd.ExecuteScalarAsync();
            return res != null && res != DBNull.Value ? Convert.ToDecimal(res) : 0;
        }

        public async Task<List<SalesInvoice>> GetRecentInvoices(int count = 5, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetRecentSalesInvoices", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Count", count);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToList<SalesInvoice>();
        }

        public async Task<(bool Success, string Message, decimal RemainingDue)> CollectCustomerPayment(long salesInvoiceId, int paymentMethodId, decimal amount, string? transactionReference = null, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_CollectCustomerPayment", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@SalesInvoiceId", salesInvoiceId);
            cmd.Parameters.AddWithValue("@PaymentMethodId", paymentMethodId);
            cmd.Parameters.AddWithValue("@Amount", amount);
            cmd.Parameters.AddWithValue("@TransactionReference", (object?)transactionReference ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                bool success = !reader.IsDBNull(0) && Convert.ToBoolean(reader.GetValue(0));
                string message = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                decimal remainingDue = reader.FieldCount > 2 && !reader.IsDBNull(2) ? Convert.ToDecimal(reader.GetValue(2)) : 0m;
                return (success, message, remainingDue);
            }

            return (false, "Unable to process payment.", 0m);
        }
    }
}

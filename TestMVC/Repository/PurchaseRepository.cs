using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using TestMVC.Interface;
using TestMVC.Models;
using Utility;

namespace TestMVC.Repository
{
    public class PurchaseRepository : IPurchaseRepository
    {
        private readonly string _connectionString;

        public PurchaseRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection missing");
        }

        public async Task<List<Purchase>> GetPurchases(string? search = null, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetPurchases", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Search", (object?)search ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToList<Purchase>();
        }

        public async Task<Purchase?> GetPurchaseById(long purchaseId, int? userId = null)
        {
            Purchase? purchase = null;
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using (var cmd = new SqlCommand("dbo.sp_GetPurchaseById", connection))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.AddWithValue("@PurchaseId", purchaseId);
                cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

                using var reader = await cmd.ExecuteReaderAsync();
                purchase = reader.DataReaderMapToSingle<Purchase>();

                if (purchase != null && await reader.NextResultAsync())
                {
                    purchase.Items = reader.DataReaderMapToList<PurchaseItem>();
                }
            }

            return purchase;
        }

        public async Task<long> SavePurchase(Purchase purchase)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
            using var transaction = connection.BeginTransaction();

            try
            {
                // 1. Insert Purchase Header via Stored Procedure
                long purchaseId;
                using (var headerCmd = new SqlCommand("dbo.sp_SavePurchaseHeader", connection, transaction))
                {
                    headerCmd.CommandType = CommandType.StoredProcedure;
                    headerCmd.Parameters.AddWithValue("@SupplierId", purchase.SupplierId);
                    headerCmd.Parameters.AddWithValue("@BranchId", purchase.BranchId > 0 ? purchase.BranchId : 1);
                    headerCmd.Parameters.AddWithValue("@InvoiceNumber", purchase.InvoiceNumber);
                    headerCmd.Parameters.AddWithValue("@PurchaseDate", purchase.PurchaseDate);
                    headerCmd.Parameters.AddWithValue("@SubTotal", purchase.SubTotal);
                    headerCmd.Parameters.AddWithValue("@Discount", purchase.Discount);
                    headerCmd.Parameters.AddWithValue("@TaxAmount", purchase.TaxAmount);
                    headerCmd.Parameters.AddWithValue("@GrandTotal", purchase.GrandTotal);
                    headerCmd.Parameters.AddWithValue("@PaidAmount", purchase.PaidAmount);
                    headerCmd.Parameters.AddWithValue("@DueAmount", purchase.DueAmount);
                    headerCmd.Parameters.AddWithValue("@Status", purchase.Status ?? "Received");
                    headerCmd.Parameters.AddWithValue("@Notes", (object?)purchase.Notes ?? DBNull.Value);
                    headerCmd.Parameters.AddWithValue("@UserId", (object?)purchase.UserId ?? 1);

                    var purchaseIdParam = new SqlParameter("@PurchaseId", SqlDbType.BigInt) { Direction = ParameterDirection.Output };
                    headerCmd.Parameters.Add(purchaseIdParam);

                    await headerCmd.ExecuteNonQueryAsync();
                    purchaseId = Convert.ToInt64(purchaseIdParam.Value);
                    purchase.PurchaseId = purchaseId;
                }

                // 2. Insert Items, Update StockBalance, and Create DeviceUnits via Stored Procedures
                foreach (var item in purchase.Items)
                {
                    long purchaseItemId;
                    using (var itemCmd = new SqlCommand("dbo.sp_SavePurchaseItemAndStock", connection, transaction))
                    {
                        itemCmd.CommandType = CommandType.StoredProcedure;
                        itemCmd.Parameters.AddWithValue("@PurchaseId", purchaseId);
                        itemCmd.Parameters.AddWithValue("@ProductId", item.ProductId);
                        itemCmd.Parameters.AddWithValue("@Quantity", item.Quantity);
                        itemCmd.Parameters.AddWithValue("@UnitCost", item.UnitCost);
                        itemCmd.Parameters.AddWithValue("@Discount", item.Discount);
                        itemCmd.Parameters.AddWithValue("@TaxAmount", item.TaxAmount);
                        itemCmd.Parameters.AddWithValue("@TotalAmount", item.TotalAmount);

                        var purchaseItemIdParam = new SqlParameter("@PurchaseItemId", SqlDbType.BigInt) { Direction = ParameterDirection.Output };
                        itemCmd.Parameters.Add(purchaseItemIdParam);

                        await itemCmd.ExecuteNonQueryAsync();
                        purchaseItemId = Convert.ToInt64(purchaseItemIdParam.Value);
                    }

                    // If IMEIs provided, parse and create DeviceUnit records via Stored Procedure
                    if (!string.IsNullOrWhiteSpace(item.IMEINumbers))
                    {
                        var imeiLines = item.IMEINumbers
                            .Split(new[] { '\r', '\n', ',' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(s => s.Trim())
                            .Where(s => !string.IsNullOrEmpty(s))
                            .ToList();

                        foreach (var rawImei in imeiLines)
                        {
                            string imei1 = rawImei;
                            string? imei2 = null;

                            if (rawImei.Contains('/') || rawImei.Contains(';'))
                            {
                                var parts = rawImei.Split(new[] { '/', ';' }, StringSplitOptions.RemoveEmptyEntries);
                                imei1 = parts[0].Trim();
                                if (parts.Length > 1) imei2 = parts[1].Trim();
                            }

                            using var deviceCmd = new SqlCommand("dbo.sp_SaveDeviceUnit", connection, transaction);
                            deviceCmd.CommandType = CommandType.StoredProcedure;
                            deviceCmd.Parameters.AddWithValue("@ProductId", item.ProductId);
                            deviceCmd.Parameters.AddWithValue("@PurchaseItemId", purchaseItemId);
                            deviceCmd.Parameters.AddWithValue("@IMEI1", imei1);
                            deviceCmd.Parameters.AddWithValue("@IMEI2", (object?)imei2 ?? DBNull.Value);
                            deviceCmd.Parameters.AddWithValue("@CostPrice", item.UnitCost);

                            await deviceCmd.ExecuteNonQueryAsync();
                        }
                    }
                }

                // 3. Update Supplier Balance if due amount > 0 via Stored Procedure
                if (purchase.DueAmount > 0)
                {
                    using var suppCmd = new SqlCommand("dbo.sp_UpdateSupplierBalance", connection, transaction);
                    suppCmd.CommandType = CommandType.StoredProcedure;
                    suppCmd.Parameters.AddWithValue("@SupplierId", purchase.SupplierId);
                    suppCmd.Parameters.AddWithValue("@DueAmount", purchase.DueAmount);
                    await suppCmd.ExecuteNonQueryAsync();
                }

                transaction.Commit();
                return purchaseId;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }
    }
}

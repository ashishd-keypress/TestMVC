using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using TestMVC.Interface;
using TestMVC.Models;
using Utility;

namespace TestMVC.Repository
{
    public class SupplierRepository : ISupplierRepository
    {
        private readonly string _connectionString;

        public SupplierRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection missing");
        }

        public async Task<List<Supplier>> GetSuppliers(string? search = null, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetSuppliers", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Search", (object?)search ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToList<Supplier>();
        }

        public async Task<Supplier?> GetSupplierById(long supplierId, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetSupplierById", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Id", supplierId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToSingle<Supplier>();
        }

        public async Task<bool> SaveSupplier(Supplier supplier)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_SaveSupplier", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@SupplierId", supplier.SupplierId);
            cmd.Parameters.AddWithValue("@SupplierName", supplier.SupplierName);
            cmd.Parameters.AddWithValue("@ContactPerson", (object?)supplier.ContactPerson ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Phone", supplier.Phone);
            cmd.Parameters.AddWithValue("@Email", (object?)supplier.Email ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@GSTNumber", (object?)supplier.GSTNumber ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Address", (object?)supplier.Address ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@OpeningBalance", supplier.OpeningBalance);
            cmd.Parameters.AddWithValue("@IsActive", supplier.IsActive ? 1 : 0);
            cmd.Parameters.AddWithValue("@UserId", (object?)supplier.UserId ?? 1);

            var res = await cmd.ExecuteScalarAsync();
            return res != null && Convert.ToInt64(res) > 0;
        }

        public async Task<bool> DeleteSupplier(long supplierId, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_DeleteSupplier", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Id", supplierId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            var res = await cmd.ExecuteScalarAsync();
            return res != null && Convert.ToInt32(res) > 0;
        }

        public async Task<bool> ToggleStatus(long supplierId, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_ToggleSupplierStatus", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Id", supplierId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            var res = await cmd.ExecuteScalarAsync();
            return res != null && Convert.ToBoolean(res);
        }

        public async Task<int> GetSupplierCount(int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetSupplierCount", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            var res = await cmd.ExecuteScalarAsync();
            return res != null ? Convert.ToInt32(res) : 0;
        }
    }
}

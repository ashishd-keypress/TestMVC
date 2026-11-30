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
    public class CustomerRepository : ICustomerRepository
    {
        private readonly string _connectionString;

        public CustomerRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection missing");
        }

        public async Task<List<Customer>> GetCustomers(string? search = null, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetCustomers", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Search", (object?)search ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToList<Customer>();
        }

        public async Task<Customer?> GetCustomerById(long customerId, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetCustomerById", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Id", customerId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToSingle<Customer>();
        }

        public async Task<Customer?> GetCustomerByPhone(string phone, int? userId = null)
        {
            if (string.IsNullOrWhiteSpace(phone)) return null;

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetCustomerByPhone", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Phone", phone.Trim());
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToSingle<Customer>();
        }

        public async Task<long> SaveCustomer(Customer customer)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_SaveCustomer", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@CustomerId", customer.CustomerId);
            cmd.Parameters.AddWithValue("@CustomerName", customer.CustomerName);
            cmd.Parameters.AddWithValue("@Phone", customer.Phone);
            cmd.Parameters.AddWithValue("@Email", (object?)customer.Email ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@GSTNumber", (object?)customer.GSTNumber ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Address", (object?)customer.Address ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@OpeningBalance", customer.OpeningBalance);
            cmd.Parameters.AddWithValue("@IsActive", customer.IsActive ? 1 : 0);
            cmd.Parameters.AddWithValue("@UserId", (object?)customer.UserId ?? 1);

            var res = await cmd.ExecuteScalarAsync();
            return res != null ? Convert.ToInt64(res) : 0;
        }

        public async Task<bool> DeleteCustomer(long customerId, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_DeleteCustomer", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Id", customerId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            var res = await cmd.ExecuteScalarAsync();
            return res != null && Convert.ToInt32(res) > 0;
        }

        public async Task<bool> ToggleStatus(long customerId, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_ToggleCustomerStatus", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Id", customerId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            var res = await cmd.ExecuteScalarAsync();
            return res != null && Convert.ToBoolean(res);
        }

        public async Task<int> GetCustomerCount(int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetCustomerCount", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            var res = await cmd.ExecuteScalarAsync();
            return res != null ? Convert.ToInt32(res) : 0;
        }
    }
}

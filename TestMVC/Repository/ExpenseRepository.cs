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
    public class ExpenseRepository : IExpenseRepository
    {
        private readonly string _connectionString;

        public ExpenseRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection missing");
        }

        public async Task<List<Expense>> GetExpenses(
            string? search = null, 
            int? userId = null, 
            int? year = null, 
            int? month = null, 
            int? paymentMethodId = null, 
            string? sortBy = null, 
            string? sortOrder = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetExpenses", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Search", (object?)search ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Year", (object?)year ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Month", (object?)month ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@PaymentMethodId", (object?)paymentMethodId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@SortBy", (object?)sortBy ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@SortOrder", (object?)sortOrder ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToList<Expense>();
        }

        public async Task<Expense?> GetExpenseById(long expenseId, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetExpenseById", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@ExpenseId", expenseId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToSingle<Expense>();
        }

        public async Task<bool> SaveExpense(Expense expense)
        {
            int effectiveUserId = expense.UserId ?? expense.CreatedBy ?? 1;
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_SaveExpense", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@ExpenseId", expense.ExpenseId);
            cmd.Parameters.AddWithValue("@ExpenseCategoryId", expense.ExpenseCategoryId);
            cmd.Parameters.AddWithValue("@BranchId", expense.BranchId > 0 ? expense.BranchId : 1);
            cmd.Parameters.AddWithValue("@ExpenseDate", expense.ExpenseDate);
            cmd.Parameters.AddWithValue("@Amount", expense.Amount);
            cmd.Parameters.AddWithValue("@Description", (object?)expense.Description ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@PaymentMethodId", (object?)expense.PaymentMethodId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UserId", effectiveUserId);

            var res = await cmd.ExecuteScalarAsync();
            if (res != null)
            {
                long id = Convert.ToInt64(res);
                if (id > 0)
                {
                    expense.ExpenseId = id;
                    return true;
                }
            }
            return false;
        }

        public async Task<bool> DeleteExpense(long expenseId, int? userId = null)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_DeleteExpense", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@ExpenseId", expenseId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            var res = await cmd.ExecuteScalarAsync();
            return res != null && Convert.ToInt32(res) > 0;
        }

        public async Task<List<ExpenseCategory>> GetExpenseCategories()
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetExpenseCategories", connection);
            cmd.CommandType = CommandType.StoredProcedure;

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToList<ExpenseCategory>();
        }

        public async Task<ExpenseCategory?> GetExpenseCategoryById(int expenseCategoryId)
        {
            if (expenseCategoryId <= 0) return null;

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetExpenseCategoryById", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@ExpenseCategoryId", expenseCategoryId);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToSingle<ExpenseCategory>();
        }

        public async Task<(bool Success, string Message, ExpenseCategory? Category)> SaveExpenseCategory(ExpenseCategory category)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_SaveExpenseCategory", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@ExpenseCategoryId", category.ExpenseCategoryId);
            cmd.Parameters.AddWithValue("@CategoryName", category.CategoryName ?? string.Empty);
            cmd.Parameters.AddWithValue("@IsActive", category.IsActive ? 1 : 0);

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

            if (success && newId > 0)
            {
                category.ExpenseCategoryId = newId;
                return (true, message, category);
            }

            return (success, message, success ? category : null);
        }

        public async Task<(bool Success, string Message)> DeleteExpenseCategory(int expenseCategoryId)
        {
            if (expenseCategoryId <= 0)
            {
                return (false, "Invalid expense category ID.");
            }

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_DeleteExpenseCategory", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@ExpenseCategoryId", expenseCategoryId);

            var successParam = new SqlParameter("@Success", SqlDbType.Bit) { Direction = ParameterDirection.Output };
            var messageParam = new SqlParameter("@Message", SqlDbType.NVarChar, 250) { Direction = ParameterDirection.Output };
            cmd.Parameters.Add(successParam);
            cmd.Parameters.Add(messageParam);

            await cmd.ExecuteNonQueryAsync();

            bool success = successParam.Value != null && successParam.Value != DBNull.Value && Convert.ToBoolean(successParam.Value);
            string message = messageParam.Value?.ToString() ?? string.Empty;

            return (success, message);
        }
    }
}

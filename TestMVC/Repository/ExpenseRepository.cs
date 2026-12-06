using Microsoft.Data.SqlClient;
using System.Data;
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

        public async Task<List<ExpenseCategory>> GetExpenseCategories(int? userId = null, bool includeInactive = false)
        {
            int effectiveUserId = userId.HasValue && userId.Value > 0 ? userId.Value : 1;
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetExpenseCategories", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@UserId", effectiveUserId);
            cmd.Parameters.AddWithValue("@IncludeInactive", includeInactive ? 1 : 0);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToList<ExpenseCategory>();
        }

        public async Task<ExpenseCategory?> GetExpenseCategoryById(int expenseCategoryId, int? userId = null)
        {
            if (expenseCategoryId <= 0) return null;

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_GetExpenseCategoryById", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@ExpenseCategoryId", expenseCategoryId);
            cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            return reader.DataReaderMapToSingle<ExpenseCategory>();
        }

        public async Task<(bool Success, string Message, ExpenseCategory? Category)> SaveExpenseCategory(ExpenseCategory category)
        {
            string trimmedName = (category.CategoryName ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(trimmedName))
            {
                return (false, "Category Name is required.", null);
            }
            if (trimmedName.Length > 100)
            {
                return (false, "Category Name cannot exceed 100 characters.", null);
            }

            category.CategoryName = trimmedName;
            int ownerUserId = category.UserId.HasValue && category.UserId.Value > 0
                ? category.UserId.Value
                : 1;

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_SaveExpenseCategory", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@ExpenseCategoryId", category.ExpenseCategoryId);
            cmd.Parameters.AddWithValue("@CategoryName", trimmedName);
            cmd.Parameters.AddWithValue("@IsActive", category.IsActive ? 1 : 0);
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
                category.ExpenseCategoryId = newId > 0 ? newId : category.ExpenseCategoryId;
                category.UserId = ownerUserId;
                if (category.ExpenseCategoryId > 0 && message.Contains("reactivated", StringComparison.OrdinalIgnoreCase))
                {
                    category.IsActive = true;
                }
                return (true, message, category);
            }

            return (false, message, null);
        }

        public async Task<(bool Success, bool IsActive, string Message)> ToggleExpenseCategoryStatus(int expenseCategoryId, int? userId = null)
        {
            if (expenseCategoryId <= 0)
            {
                return (false, false, "Invalid expense category ID.");
            }

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new SqlCommand("dbo.sp_ToggleExpenseCategoryStatus", connection);
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@ExpenseCategoryId", expenseCategoryId);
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

        public async Task<(bool Success, string Message)> DeleteExpenseCategory(int expenseCategoryId, int? userId = null)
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
    }
}

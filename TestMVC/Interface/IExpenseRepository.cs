using TestMVC.Models;

namespace TestMVC.Interface
{
    public interface IExpenseRepository
    {
        Task<List<Expense>> GetExpenses(string? search = null, int? userId = null, int? year = null, int? month = null, int? paymentMethodId = null, string? sortBy = null, string? sortOrder = null);
        Task<Expense?> GetExpenseById(long expenseId, int? userId = null);
        Task<bool> SaveExpense(Expense expense);
        Task<bool> DeleteExpense(long expenseId, int? userId = null);
        Task<List<ExpenseCategory>> GetExpenseCategories(int? userId = null, bool includeInactive = false);
        Task<ExpenseCategory?> GetExpenseCategoryById(int expenseCategoryId, int? userId = null);
        Task<(bool Success, string Message, ExpenseCategory? Category)> SaveExpenseCategory(ExpenseCategory category);
        Task<(bool Success, bool IsActive, string Message)> ToggleExpenseCategoryStatus(int expenseCategoryId, int? userId = null);
        Task<(bool Success, string Message)> DeleteExpenseCategory(int expenseCategoryId, int? userId = null);
    }

    public interface IExpenseService
    {
        Task<List<Expense>> GetExpenses(string? search = null, int? userId = null, int? year = null, int? month = null, int? paymentMethodId = null, string? sortBy = null, string? sortOrder = null);
        Task<Expense?> GetExpenseById(long expenseId, int? userId = null);
        Task<bool> SaveExpense(Expense expense);
        Task<bool> DeleteExpense(long expenseId, int? userId = null);
        Task<List<ExpenseCategory>> GetExpenseCategories(int? userId = null, bool includeInactive = false);
        Task<ExpenseCategory?> GetExpenseCategoryById(int expenseCategoryId, int? userId = null);
        Task<(bool Success, string Message, ExpenseCategory? Category)> SaveExpenseCategory(ExpenseCategory category);
        Task<(bool Success, bool IsActive, string Message)> ToggleExpenseCategoryStatus(int expenseCategoryId, int? userId = null);
        Task<(bool Success, string Message)> DeleteExpenseCategory(int expenseCategoryId, int? userId = null);
    }
}

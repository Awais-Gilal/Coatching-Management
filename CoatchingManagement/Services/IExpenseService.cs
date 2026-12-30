using CoatchingManagement.Models;
using CoatchingManagement.Services.Results;

namespace CoatchingManagement.Services
{
    public record ExpenseCategorySummary(
        string Category,
        int Count,
        decimal TotalAmount,
        int SharePercent);

    public record MonthlyExpenseSummary(
        int Year,
        int Month,
        decimal TotalExpenses,
        decimal CashSpent,
        decimal OnlineSpent,
        int ExpenseCount,
        string TopCategory,
        decimal TopCategoryAmount,
        List<ExpenseCategorySummary> CategoryBreakdown);

    public interface IExpenseService
    {
        Task<ServiceResult<Expense>> AddExpenseAsync(
            Expense expense,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<Expense>> UpdateExpenseAsync(
            Expense expense,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<bool>> DeleteExpenseAsync(
            int expenseId,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<Expense>> GetExpenseByIdAsync(
            int expenseId,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<List<Expense>>> GetExpensesAsync(
            int year,
            int month,
            string? category = null,
            string? search = null,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<MonthlyExpenseSummary>> GetMonthlyExpenseSummaryAsync(
            int year,
            int month,
            CancellationToken cancellationToken = default);
    }
}
using System.Security.Claims;
using CoatchingManagement.Data;
using CoatchingManagement.Models;
using CoatchingManagement.Services.Results;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

namespace CoatchingManagement.Services
{
    public class ExpenseService : IExpenseService
    {
        private readonly IDbContextFactory<AppDbContext> _dbFactory;
        private readonly AuthenticationStateProvider _authStateProvider;
        private readonly ILogger<ExpenseService> _logger;

        public ExpenseService(
            IDbContextFactory<AppDbContext> dbFactory,
            AuthenticationStateProvider authStateProvider,
            ILogger<ExpenseService> logger)
        {
            _dbFactory = dbFactory;
            _authStateProvider = authStateProvider;
            _logger = logger;
        }

        public async Task<ServiceResult<Expense>> AddExpenseAsync(
            Expense expense,
            CancellationToken cancellationToken = default)
        {
            if (expense is null)
                return ServiceResult<Expense>.Fail("Invalid expense data.");

            if (string.IsNullOrWhiteSpace(expense.Title))
                return ServiceResult<Expense>.Fail("Expense title is required.");

            if (expense.Amount <= 0)
                return ServiceResult<Expense>.Fail("Expense amount must be greater than zero.");

            try
            {
                var (userId, userName) = await GetCurrentUserAsync();

                expense.Title = expense.Title.Trim();
                expense.Category = string.IsNullOrWhiteSpace(expense.Category) ? "Other" : expense.Category.Trim();
                expense.PaymentMethod = string.IsNullOrWhiteSpace(expense.PaymentMethod) ? "Cash" : expense.PaymentMethod.Trim();
                expense.Remarks = string.IsNullOrWhiteSpace(expense.Remarks) ? null : expense.Remarks.Trim();
                expense.RecordedByUserId = userId;
                expense.RecordedByName = userName;
                expense.CreatedAt = DateTime.UtcNow;

                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
                db.Expenses.Add(expense);
                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Expense>.Ok(expense, $"Expense '{expense.Title}' (PKR {expense.Amount:N0}) recorded.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding expense.");
                return ServiceResult<Expense>.Fail($"Could not add expense: {ex.Message}");
            }
        }

        public async Task<ServiceResult<Expense>> UpdateExpenseAsync(
            Expense expense,
            CancellationToken cancellationToken = default)
        {
            if (expense is null || expense.ExpenseId <= 0)
                return ServiceResult<Expense>.Fail("Invalid expense record.");

            if (string.IsNullOrWhiteSpace(expense.Title))
                return ServiceResult<Expense>.Fail("Expense title is required.");

            if (expense.Amount <= 0)
                return ServiceResult<Expense>.Fail("Expense amount must be greater than zero.");

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
                var existing = await db.Expenses
                    .FirstOrDefaultAsync(e => e.ExpenseId == expense.ExpenseId, cancellationToken);

                if (existing is null)
                    return ServiceResult<Expense>.Fail("Expense record not found.");

                existing.Title = expense.Title.Trim();
                existing.Category = string.IsNullOrWhiteSpace(expense.Category) ? "Other" : expense.Category.Trim();
                existing.Amount = expense.Amount;
                existing.ExpenseDate = expense.ExpenseDate;
                existing.PaymentMethod = string.IsNullOrWhiteSpace(expense.PaymentMethod) ? "Cash" : expense.PaymentMethod.Trim();
                existing.Remarks = string.IsNullOrWhiteSpace(expense.Remarks) ? null : expense.Remarks.Trim();
                existing.ReceiptPath = expense.ReceiptPath;

                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Expense>.Ok(existing, $"Expense '{existing.Title}' updated.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating expense {ExpenseId}.", expense.ExpenseId);
                return ServiceResult<Expense>.Fail($"Could not update expense: {ex.Message}");
            }
        }

        public async Task<ServiceResult<bool>> DeleteExpenseAsync(
            int expenseId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var authState = await _authStateProvider.GetAuthenticationStateAsync();
                var user = authState.User;

                if (user.Identity?.IsAuthenticated != true || !user.IsInRole("Admin"))
                    return ServiceResult<bool>.Fail("Only an Admin can delete expense records.");

                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
                var existing = await db.Expenses
                    .FirstOrDefaultAsync(e => e.ExpenseId == expenseId, cancellationToken);

                if (existing is null)
                    return ServiceResult<bool>.Fail("Expense record not found.");

                db.Expenses.Remove(existing);
                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<bool>.Ok(true, $"Expense '{existing.Title}' deleted.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting expense {ExpenseId}.", expenseId);
                return ServiceResult<bool>.Fail($"Could not delete expense: {ex.Message}");
            }
        }

        public async Task<ServiceResult<Expense>> GetExpenseByIdAsync(
            int expenseId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
                var existing = await db.Expenses
                    .AsNoTracking()
                    .FirstOrDefaultAsync(e => e.ExpenseId == expenseId, cancellationToken);

                if (existing is null)
                    return ServiceResult<Expense>.Fail("Expense record not found.");

                return ServiceResult<Expense>.Ok(existing);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading expense {ExpenseId}.", expenseId);
                return ServiceResult<Expense>.Fail($"Could not load expense: {ex.Message}");
            }
        }

        public async Task<ServiceResult<List<Expense>>> GetExpensesAsync(
            int year,
            int month,
            string? category = null,
            string? search = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var start = new DateTime(year, month, 1);
                var end = start.AddMonths(1);

                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
                var query = db.Expenses
                    .AsNoTracking()
                    .Where(e => e.ExpenseDate >= start && e.ExpenseDate < end);

                if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category, "All", StringComparison.OrdinalIgnoreCase))
                    query = query.Where(e => e.Category == category);

                if (!string.IsNullOrWhiteSpace(search))
                {
                    var s = search.Trim().ToLower();
                    query = query.Where(e =>
                        e.Title.ToLower().Contains(s) ||
                        e.Category.ToLower().Contains(s) ||
                        (e.Remarks != null && e.Remarks.ToLower().Contains(s)) ||
                        e.RecordedByName.ToLower().Contains(s));
                }

                var list = await query
                    .OrderByDescending(e => e.ExpenseDate)
                    .ThenByDescending(e => e.ExpenseId)
                    .ToListAsync(cancellationToken);

                return ServiceResult<List<Expense>>.Ok(list);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading expenses for {Year}-{Month}.", year, month);
                return ServiceResult<List<Expense>>.Fail($"Could not load expenses: {ex.Message}");
            }
        }

        public async Task<ServiceResult<MonthlyExpenseSummary>> GetMonthlyExpenseSummaryAsync(
            int year,
            int month,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var start = new DateTime(year, month, 1);
                var end = start.AddMonths(1);

                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
                var items = await db.Expenses
                    .AsNoTracking()
                    .Where(e => e.ExpenseDate >= start && e.ExpenseDate < end)
                    .ToListAsync(cancellationToken);

                decimal total = items.Sum(e => e.Amount);
                decimal cash = items
                    .Where(e => e.PaymentMethod.Contains("Cash", StringComparison.OrdinalIgnoreCase))
                    .Sum(e => e.Amount);
                decimal online = total - cash;

                var breakdown = items
                    .GroupBy(e => e.Category)
                    .OrderByDescending(g => g.Sum(x => x.Amount))
                    .Select(g =>
                    {
                        decimal sum = g.Sum(x => x.Amount);
                        int pct = total > 0 ? (int)Math.Round((sum / total) * 100m) : 0;
                        return new ExpenseCategorySummary(g.Key, g.Count(), sum, pct);
                    })
                    .ToList();

                var top = breakdown.FirstOrDefault();

                var summary = new MonthlyExpenseSummary(
                    Year: year,
                    Month: month,
                    TotalExpenses: total,
                    CashSpent: cash,
                    OnlineSpent: online,
                    ExpenseCount: items.Count,
                    TopCategory: top?.Category ?? "None",
                    TopCategoryAmount: top?.TotalAmount ?? 0m,
                    CategoryBreakdown: breakdown);

                return ServiceResult<MonthlyExpenseSummary>.Ok(summary);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error computing monthly expense summary for {Year}-{Month}.", year, month);
                return ServiceResult<MonthlyExpenseSummary>.Fail($"Could not compute expense summary: {ex.Message}");
            }
        }

        private async Task<(string UserId, string UserName)> GetCurrentUserAsync()
        {
            var authState = await _authStateProvider.GetAuthenticationStateAsync();
            var user = authState.User;

            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "system";
            var userName = user.Identity?.Name ?? "System";
            return (userId, userName);
        }
    }
}
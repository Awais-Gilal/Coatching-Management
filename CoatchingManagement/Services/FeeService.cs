using System.Security.Claims;
using CoatchingManagement.Data;
using CoatchingManagement.Models;
using CoatchingManagement.Services.Helpers;
using CoatchingManagement.Services.Results;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoatchingManagement.Services
{
    public class FeeService : IFeeService
    {
        private readonly IDbContextFactory<AppDbContext> _dbFactory;
        private readonly AuthenticationStateProvider _authStateProvider;
        private readonly ILogger<FeeService> _logger;

        private static readonly string[] MonthNames =
        {
            "January", "February", "March", "April", "May", "June",
            "July", "August", "September", "October", "November", "December"
        };

        private static readonly string[] MonthShorts =
        {
            "Jan", "Feb", "Mar", "Apr", "May", "Jun",
            "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"
        };

        public FeeService(
            IDbContextFactory<AppDbContext> dbFactory,
            AuthenticationStateProvider authStateProvider,
            ILogger<FeeService> logger)
        {
            _dbFactory = dbFactory;
            _authStateProvider = authStateProvider;
            _logger = logger;
        }

        private async Task<(string? UserId, string UserName)> GetCurrentActorAsync(AppDbContext db, CancellationToken cancellationToken)
        {
            try
            {
                var authState = await _authStateProvider.GetAuthenticationStateAsync();
                var principal = authState.User;

                if (principal.Identity?.IsAuthenticated != true)
                    return (null, "System");

                var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
                var email = principal.FindFirstValue(ClaimTypes.Email) ?? principal.Identity.Name;

                if (!string.IsNullOrWhiteSpace(userId))
                {
                    var user = await db.Users
                        .AsNoTracking()
                        .Where(u => u.Id == userId)
                        .Select(u => new { u.FirstName, u.LastName, u.Email })
                        .FirstOrDefaultAsync(cancellationToken);

                    if (user is not null)
                    {
                        var fullName = $"{user.FirstName} {user.LastName}".Trim();
                        return (userId, !string.IsNullOrWhiteSpace(fullName) ? fullName : (user.Email ?? email ?? "User"));
                    }
                }

                return (userId, email ?? "User");
            }
            catch
            {
                return (null, "System");
            }
        }

        public async Task<ServiceResult<StudentFeeLedger>> GenerateMonthlyFeeLedgerAsync(
            int sessionId,
            int feeMonth,
            int feeYear,
            decimal discountAmount = 0,
            CancellationToken cancellationToken = default)
        {
            if (feeMonth < 1 || feeMonth > 12)
                return ServiceResult<StudentFeeLedger>.Fail("Invalid fee month. Must be between 1 and 12.");

            if (feeYear < 2000 || feeYear > 2100)
                return ServiceResult<StudentFeeLedger>.Fail("Invalid fee year.");

            if (discountAmount < 0)
                return ServiceResult<StudentFeeLedger>.Fail("Discount amount cannot be negative.");

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var session = await db.EnrollmentSessions
                    .Include(es => es.Enrollment)
                        .ThenInclude(e => e.Student)
                    .Include(es => es.Enrollment)
                        .ThenInclude(e => e.Course)
                    .FirstOrDefaultAsync(es => es.SessionId == sessionId, cancellationToken);

                if (session is null)
                    return ServiceResult<StudentFeeLedger>.Fail("Enrollment session not found.");

                if (!string.Equals(session.Status, "Active", StringComparison.OrdinalIgnoreCase))
                    return ServiceResult<StudentFeeLedger>.Fail("Cannot generate monthly fee for an inactive or closed session.");

                if (session.StartDate.Year == feeYear && session.StartDate.Month == feeMonth)
                    return ServiceResult<StudentFeeLedger>.Fail("First month's tuition is already included in the Admission Fee.");

                var targetMonthStart = new DateOnly(feeYear, feeMonth, 1);
                var sessionStartMonth = new DateOnly(session.StartDate.Year, session.StartDate.Month, 1);
                if (targetMonthStart < sessionStartMonth)
                    return ServiceResult<StudentFeeLedger>.Fail("Cannot generate a fee ledger prior to the session start month.");

                bool alreadyExists = await db.StudentFeeLedgers
                    .AsNoTracking()
                    .AnyAsync(fl =>
                        fl.SessionId == sessionId &&
                        fl.FeeMonth == feeMonth &&
                        fl.FeeYear == feeYear &&
                        fl.Head == "Monthly Fee", cancellationToken);

                if (alreadyExists)
                    return ServiceResult<StudentFeeLedger>.Fail($"Monthly fee ledger for {feeMonth:D2}/{feeYear} already exists for this session.");

                var course = session.Enrollment.Course;
                var student = session.Enrollment.Student;

                if (discountAmount > course.MonthlyFee)
                    return ServiceResult<StudentFeeLedger>.Fail($"Discount ({discountAmount:N0}) cannot exceed course monthly fee ({course.MonthlyFee:N0}).");

                var (actorUserId, actorName) = await GetCurrentActorAsync(db, cancellationToken);

                var ledger = new StudentFeeLedger
                {
                    SessionId = session.SessionId,
                    FeeMonth = feeMonth,
                    FeeYear = feeYear,
                    TotalAmount = course.MonthlyFee - discountAmount,
                    DiscountAmount = discountAmount,
                    StudentFullName = student.StudentName,
                    CourseFullName = course.CourseName,
                    Head = "Monthly Fee",
                    CreatedAt = DateTime.Now,
                    CreatedByUserId = actorUserId,
                    CreatedByName = actorName
                };

                db.StudentFeeLedgers.Add(ledger);
                await db.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Monthly fee ledger {LedgerId} ({Month}/{Year}) generated for {Student} by {Actor}.",
                    ledger.FeeLedgerId, feeMonth, feeYear, student.StudentName, actorName);

                return ServiceResult<StudentFeeLedger>.Ok(ledger, $"Monthly fee ledger generated for {feeMonth:D2}/{feeYear}.");
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Database error generating ledger for session {SessionId}.", sessionId);
                return ServiceResult<StudentFeeLedger>.Fail("A duplicate ledger already exists or database constraint failed.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error generating ledger for session {SessionId}.", sessionId);
                return ServiceResult<StudentFeeLedger>.Fail($"Failed to generate monthly ledger: {ex.Message}");
            }
        }

        public Task<ServiceResult<int>> GenerateBulkMonthlyLedgersAsync(
            int feeMonth,
            int feeYear,
            CancellationToken cancellationToken = default)
        {
            return GenerateBulkMonthlyLedgersFilteredAsync(feeMonth, feeYear, null, "Monthly Fee", cancellationToken);
        }

        public async Task<ServiceResult<FeeTransaction>> RecordPaymentAsync(
            int ledgerId,
            decimal amountPaid,
            string paymentMethod = "Cash",
            string? remarks = null,
            CancellationToken cancellationToken = default)
        {
            if (amountPaid <= 0)
                return ServiceResult<FeeTransaction>.Fail("Payment amount must be greater than zero.");

            if (string.IsNullOrWhiteSpace(paymentMethod))
                return ServiceResult<FeeTransaction>.Fail("Payment method is required.");

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var ledger = await db.StudentFeeLedgers
                    .Include(fl => fl.FeeTransactions)
                    .FirstOrDefaultAsync(fl => fl.FeeLedgerId == ledgerId, cancellationToken);

                if (ledger is null)
                    return ServiceResult<FeeTransaction>.Fail("Fee ledger record not found.");

                decimal alreadyPaid = ledger.FeeTransactions.Sum(t => t.AmountPaid);
                decimal remainingBalance = ledger.TotalAmount - alreadyPaid;

                if (remainingBalance <= 0)
                    return ServiceResult<FeeTransaction>.Fail("This fee ledger has no remaining due balance.");

                if (amountPaid > remainingBalance)
                    return ServiceResult<FeeTransaction>.Fail($"Payment ({amountPaid:N0}) exceeds remaining balance ({remainingBalance:N0}).");

                var (actorUserId, actorName) = await GetCurrentActorAsync(db, cancellationToken);
                var now = DateTime.Now;

                var transaction = new FeeTransaction
                {
                    LedgerId = ledger.FeeLedgerId,
                    AmountPaid = amountPaid,
                    PaymentDate = now,
                    PaymentMethod = paymentMethod.Trim(),
                    Remarks = string.IsNullOrWhiteSpace(remarks) ? string.Empty : remarks.Trim(),
                    ReceivedByUserId = actorUserId,
                    ReceivedByName = actorName
                };

                db.FeeTransactions.Add(transaction);
                await db.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Fee payment of {Amount} recorded on Ledger {LedgerId} by {Actor} at {Time}.",
                    amountPaid, ledgerId, actorName, now);

                return ServiceResult<FeeTransaction>.Ok(transaction, $"Payment of Rs. {amountPaid:N0} recorded successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error recording payment on ledger {LedgerId}.", ledgerId);
                return ServiceResult<FeeTransaction>.Fail($"Failed to record fee payment: {ex.Message}");
            }
        }

        public async Task<ServiceResult<StudentFeeLedger>> UpdateLedgerDiscountAsync(
            int ledgerId,
            decimal newDiscountAmount,
            CancellationToken cancellationToken = default)
        {
            if (newDiscountAmount < 0)
                return ServiceResult<StudentFeeLedger>.Fail("Discount amount cannot be negative.");

            try
            {
                var authState = await _authStateProvider.GetAuthenticationStateAsync();
                if (authState.User.Identity?.IsAuthenticated != true || !authState.User.IsInRole("Admin"))
                    return ServiceResult<StudentFeeLedger>.Fail("Only an Admin can modify ledger discounts.");

                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var ledger = await db.StudentFeeLedgers
                    .Include(fl => fl.FeeTransactions)
                    .FirstOrDefaultAsync(fl => fl.FeeLedgerId == ledgerId, cancellationToken);

                if (ledger is null)
                    return ServiceResult<StudentFeeLedger>.Fail("Fee ledger not found.");

                decimal grossAmount = ledger.TotalAmount + ledger.DiscountAmount;
                if (newDiscountAmount > grossAmount)
                    return ServiceResult<StudentFeeLedger>.Fail($"Discount (Rs. {newDiscountAmount:N0}) cannot exceed original fee (Rs. {grossAmount:N0}).");

                decimal newNetPayable = grossAmount - newDiscountAmount;
                decimal currentNetPaid = ledger.FeeTransactions.Sum(t => t.AmountPaid);
                decimal overpayment = currentNetPaid - newNetPayable;

                ledger.DiscountAmount = newDiscountAmount;
                ledger.TotalAmount = newNetPayable;

                await db.SaveChangesAsync(cancellationToken);

                string message = overpayment > 0
                    ? $"Discount updated to Rs. {newDiscountAmount:N0}. This ledger is now marked as Refund Due (Rs. {overpayment:N0}) — process the refund manually when ready."
                    : $"Ledger discount updated to Rs. {newDiscountAmount:N0}.";

                return ServiceResult<StudentFeeLedger>.Ok(ledger, message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating discount on ledger {LedgerId}.", ledgerId);
                return ServiceResult<StudentFeeLedger>.Fail($"Failed to update ledger discount: {ex.Message}");
            }
        }

        public async Task<ServiceResult<FeeTransaction>> RefundLedgerAsync(
            int ledgerId,
            decimal refundAmount,
            string paymentMethod = "Cash",
            string? remarks = null,
            CancellationToken cancellationToken = default)
        {
            if (refundAmount <= 0)
                return ServiceResult<FeeTransaction>.Fail("Refund amount must be greater than zero.");

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var ledger = await db.StudentFeeLedgers
                    .Include(l => l.FeeTransactions)
                    .FirstOrDefaultAsync(l => l.FeeLedgerId == ledgerId, cancellationToken);

                if (ledger is null)
                    return ServiceResult<FeeTransaction>.Fail("Fee ledger not found.");

                decimal netPaid = ledger.FeeTransactions.Sum(t => t.AmountPaid);
                decimal refundable = Math.Max(0, netPaid - ledger.TotalAmount);

                if (refundable <= 0)
                    return ServiceResult<FeeTransaction>.Fail("No overpayment exists on this ledger to refund.");

                if (refundAmount > refundable)
                    return ServiceResult<FeeTransaction>.Fail($"Refund amount cannot exceed refundable balance (Rs. {refundable:N0}).");

                var (actorUserId, actorName) = await GetCurrentActorAsync(db, cancellationToken);
                var cleanMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "Cash" : paymentMethod.Trim();
                var refundRemarks = string.IsNullOrWhiteSpace(remarks)
                    ? "Manual overpayment refund"
                    : remarks.Trim();

                var refundTx = new FeeTransaction
                {
                    LedgerId = ledger.FeeLedgerId,
                    AmountPaid = -refundAmount,
                    PaymentDate = DateTime.Now,
                    PaymentMethod = $"Refund - {cleanMethod}",
                    Remarks = refundRemarks,
                    ReceivedByUserId = actorUserId,
                    ReceivedByName = actorName
                };

                db.FeeTransactions.Add(refundTx);
                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<FeeTransaction>.Ok(refundTx, $"Refund of Rs. {refundAmount:N0} recorded successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refunding ledger {LedgerId}.", ledgerId);
                return ServiceResult<FeeTransaction>.Fail($"Failed to record refund: {ex.Message}");
            }
        }

        public async Task<ServiceResult<FeeTransaction>> RefundTransactionAsync(
            int transactionId,
            decimal refundAmount,
            string paymentMethod = "Cash",
            string? remarks = null,
            CancellationToken cancellationToken = default)
        {
            if (refundAmount <= 0)
                return ServiceResult<FeeTransaction>.Fail("Refund amount must be greater than zero.");

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var original = await db.FeeTransactions
                    .Include(t => t.StudentFeeLedger)
                        .ThenInclude(l => l.FeeTransactions)
                    .FirstOrDefaultAsync(t => t.TransactionId == transactionId, cancellationToken);

                if (original is null)
                    return ServiceResult<FeeTransaction>.Fail("Original payment transaction not found.");

                if (original.AmountPaid <= 0)
                    return ServiceResult<FeeTransaction>.Fail("Cannot refund an already-refunded or negative transaction.");

                decimal ledgerNetPaid = original.StudentFeeLedger.FeeTransactions.Sum(t => t.AmountPaid);
                decimal maxRefundable = Math.Min(original.AmountPaid, ledgerNetPaid);

                if (refundAmount > maxRefundable)
                    return ServiceResult<FeeTransaction>.Fail($"Refund amount cannot exceed Rs. {maxRefundable:N0}.");

                var (actorUserId, actorName) = await GetCurrentActorAsync(db, cancellationToken);
                var cleanMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "Cash" : paymentMethod.Trim();
                var refundRemarks = string.IsNullOrWhiteSpace(remarks)
                    ? $"Refund of payment dated {original.PaymentDate:dd MMM yyyy}"
                    : remarks.Trim();

                var refundTx = new FeeTransaction
                {
                    LedgerId = original.LedgerId,
                    AmountPaid = -refundAmount,
                    PaymentDate = DateTime.Now,
                    PaymentMethod = $"Refund - {cleanMethod}",
                    Remarks = refundRemarks,
                    ReceivedByUserId = actorUserId,
                    ReceivedByName = actorName
                };

                db.FeeTransactions.Add(refundTx);
                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<FeeTransaction>.Ok(refundTx, $"Refund of Rs. {refundAmount:N0} recorded successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refunding transaction {TransactionId}.", transactionId);
                return ServiceResult<FeeTransaction>.Fail($"Failed to record refund: {ex.Message}");
            }
        }

        public async Task<ServiceResult<bool>> DeleteLedgerAsync(
            int ledgerId,
            CancellationToken cancellationToken = default)
        {
            if (ledgerId <= 0)
                return ServiceResult<bool>.Fail("Invalid ledger ID.");

            try
            {
                var authState = await _authStateProvider.GetAuthenticationStateAsync();
                var user = authState.User;

                if (user.Identity?.IsAuthenticated != true || !user.IsInRole("Admin"))
                    return ServiceResult<bool>.Fail("Only an Admin can permanently delete a fee ledger.");

                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var ledger = await db.StudentFeeLedgers
                    .Include(l => l.FeeTransactions)
                    .FirstOrDefaultAsync(l => l.FeeLedgerId == ledgerId, cancellationToken);

                if (ledger is null)
                    return ServiceResult<bool>.Fail("Fee ledger not found.");

                int txnCount = ledger.FeeTransactions.Count;

                if (txnCount > 0)
                {
                    db.FeeTransactions.RemoveRange(ledger.FeeTransactions);
                }

                db.StudentFeeLedgers.Remove(ledger);
                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<bool>.Ok(true,
                    txnCount > 0
                        ? $"Fee ledger and its {txnCount} attached transaction(s) permanently deleted."
                        : "Fee ledger permanently deleted.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting fee ledger {LedgerId}.", ledgerId);
                return ServiceResult<bool>.Fail($"Failed to delete fee ledger: {ex.Message}");
            }
        }

        public async Task<ServiceResult<List<StudentFeeLedger>>> GetLedgersByStudentAsync(
            int keyYear,
            int keyMon,
            int keyNo,
            bool onlyUnpaid = false,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var ledgers = await db.StudentFeeLedgers
                    .AsNoTracking()
                    .Include(fl => fl.EnrollmentSession)
                    .Include(fl => fl.FeeTransactions)
                    .Where(fl =>
                        fl.EnrollmentSession != null &&
                        fl.EnrollmentSession.KeyYear == keyYear &&
                        fl.EnrollmentSession.KeyMon == keyMon &&
                        fl.EnrollmentSession.KeyNo == keyNo)
                    .OrderByDescending(fl => fl.FeeYear)
                    .ThenByDescending(fl => fl.FeeMonth)
                    .ThenByDescending(fl => fl.FeeLedgerId)
                    .ToListAsync(cancellationToken);

                if (onlyUnpaid)
                {
                    ledgers = ledgers
                        .Where(fl => fl.TotalAmount > fl.FeeTransactions.Sum(t => t.AmountPaid))
                        .ToList();
                }

                return ServiceResult<List<StudentFeeLedger>>.Ok(ledgers);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching fee ledgers for student {Year}-{Mon}-{No}.", keyYear, keyMon, keyNo);
                return ServiceResult<List<StudentFeeLedger>>.Fail($"Failed to load student ledgers: {ex.Message}");
            }
        }

        public async Task<ServiceResult<List<StudentFeeLedger>>> GetAllLedgersAsync(
            int? feeMonth = null,
            int? feeYear = null,
            string? statusFilter = null,
            string? searchTerm = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var query = db.StudentFeeLedgers
                    .AsNoTracking()
                    .Include(fl => fl.EnrollmentSession)
                    .Include(fl => fl.FeeTransactions)
                    .AsQueryable();

                if (feeMonth.HasValue && feeMonth.Value >= 1 && feeMonth.Value <= 12)
                    query = query.Where(fl => fl.FeeMonth == feeMonth.Value);

                if (feeYear.HasValue)
                    query = query.Where(fl => fl.FeeYear == feeYear.Value);

                if (!string.IsNullOrWhiteSpace(searchTerm))
                {
                    string term = searchTerm.Trim();
                    if (StudentIdHelper.TryParseStudentId(term.ToUpperInvariant(), out int y, out int m, out int n))
                    {
                        query = query.Where(fl =>
                            fl.EnrollmentSession != null &&
                            fl.EnrollmentSession.KeyYear == y &&
                            fl.EnrollmentSession.KeyMon == m &&
                            fl.EnrollmentSession.KeyNo == n);
                    }
                    else
                    {
                        string lower = term.ToLower();
                        query = query.Where(fl =>
                            fl.StudentFullName.ToLower().Contains(lower) ||
                            fl.CourseFullName.ToLower().Contains(lower));
                    }
                }

                var list = await query
                    .OrderByDescending(fl => fl.FeeYear)
                    .ThenByDescending(fl => fl.FeeMonth)
                    .ThenByDescending(fl => fl.FeeLedgerId)
                    .ToListAsync(cancellationToken);

                if (!string.IsNullOrWhiteSpace(statusFilter) && !string.Equals(statusFilter, "All", StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(statusFilter, "Paid", StringComparison.OrdinalIgnoreCase))
                    {
                        list = list.Where(fl => fl.FeeTransactions.Sum(t => t.AmountPaid) == fl.TotalAmount).ToList();
                    }
                    else if (string.Equals(statusFilter, "RefundDue", StringComparison.OrdinalIgnoreCase))
                    {
                        list = list.Where(fl => fl.FeeTransactions.Sum(t => t.AmountPaid) > fl.TotalAmount).ToList();
                    }
                    else if (string.Equals(statusFilter, "Partial", StringComparison.OrdinalIgnoreCase))
                    {
                        list = list.Where(fl =>
                            fl.FeeTransactions.Sum(t => t.AmountPaid) > 0 &&
                            fl.FeeTransactions.Sum(t => t.AmountPaid) < fl.TotalAmount).ToList();
                    }
                    else if (string.Equals(statusFilter, "Unpaid", StringComparison.OrdinalIgnoreCase))
                    {
                        list = list.Where(fl => fl.FeeTransactions.Sum(t => t.AmountPaid) == 0 && fl.TotalAmount > 0).ToList();
                    }
                }

                return ServiceResult<List<StudentFeeLedger>>.Ok(list);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching fee ledgers.");
                return ServiceResult<List<StudentFeeLedger>>.Fail($"Failed to retrieve fee ledgers: {ex.Message}");
            }
        }

        public async Task<ServiceResult<StudentFeeLedger>> GetLedgerByIdAsync(
            int ledgerId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var ledger = await db.StudentFeeLedgers
                    .AsNoTracking()
                    .Include(fl => fl.EnrollmentSession)
                        .ThenInclude(es => es.Enrollment)
                    .Include(fl => fl.FeeTransactions)
                    .FirstOrDefaultAsync(fl => fl.FeeLedgerId == ledgerId, cancellationToken);

                if (ledger is null)
                    return ServiceResult<StudentFeeLedger>.Fail("Fee ledger not found.");

                return ServiceResult<StudentFeeLedger>.Ok(ledger);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching ledger {LedgerId}.", ledgerId);
                return ServiceResult<StudentFeeLedger>.Fail($"Failed to load ledger details: {ex.Message}");
            }
        }

        public async Task<ServiceResult<List<FeeTransaction>>> GetTransactionsAsync(
            DateOnly? fromDate = null,
            DateOnly? toDate = null,
            string? receivedByUserId = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var query = db.FeeTransactions
                    .AsNoTracking()
                    .Include(t => t.StudentFeeLedger)
                    .AsQueryable();

                if (fromDate.HasValue)
                {
                    var start = fromDate.Value.ToDateTime(TimeOnly.MinValue);
                    query = query.Where(t => t.PaymentDate >= start);
                }

                if (toDate.HasValue)
                {
                    var endExclusive = toDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
                    query = query.Where(t => t.PaymentDate < endExclusive);
                }

                if (!string.IsNullOrWhiteSpace(receivedByUserId))
                {
                    query = query.Where(t => t.ReceivedByUserId == receivedByUserId.Trim());
                }

                var transactions = await query
                    .OrderByDescending(t => t.PaymentDate)
                    .ThenByDescending(t => t.TransactionId)
                    .ToListAsync(cancellationToken);

                return ServiceResult<List<FeeTransaction>>.Ok(transactions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching fee transactions.");
                return ServiceResult<List<FeeTransaction>>.Fail($"Failed to load fee transactions: {ex.Message}");
            }
        }

        public async Task<ServiceResult<bool>> DeleteTransactionAsync(
            int transactionId,
            CancellationToken cancellationToken = default)
        {
            if (transactionId <= 0)
                return ServiceResult<bool>.Fail("Invalid transaction ID.");

            try
            {
                var authState = await _authStateProvider.GetAuthenticationStateAsync();
                var user = authState.User;

                if (user.Identity?.IsAuthenticated != true)
                    return ServiceResult<bool>.Fail("User is not authenticated.");

                string? currentUserId = user.FindFirstValue(ClaimTypes.NameIdentifier);
                bool isAdmin = user.IsInRole("Admin");

                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var transaction = await db.FeeTransactions
                    .FirstOrDefaultAsync(t => t.TransactionId == transactionId, cancellationToken);

                if (transaction is null)
                    return ServiceResult<bool>.Fail("Payment transaction not found.");

                var age = DateTime.Now - transaction.PaymentDate;
                if (age.TotalHours > 12)
                    return ServiceResult<bool>.Fail("Transactions older than 12 hours cannot be deleted. Please use Refund instead.");

                if (!isAdmin &&
                    (string.IsNullOrWhiteSpace(currentUserId) ||
                     !string.Equals(transaction.ReceivedByUserId, currentUserId, StringComparison.OrdinalIgnoreCase)))
                {
                    return ServiceResult<bool>.Fail("You can only delete payments that you received.");
                }

                db.FeeTransactions.Remove(transaction);
                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<bool>.Ok(true, $"Payment of Rs. {transaction.AmountPaid:N0} deleted and balance reversed.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting fee transaction {TransactionId}.", transactionId);
                return ServiceResult<bool>.Fail($"Failed to delete transaction: {ex.Message}");
            }
        }

        public async Task<ServiceResult<FeeAnalyticsSnapshot>> GetFeeAnalyticsSnapshotAsync(
            int year,
            int month,
            string compareMode = "prev",
            CancellationToken cancellationToken = default)
        {
            if (month < 1 || month > 12) month = DateTime.Now.Month;
            if (year < 2000 || year > 2100) year = DateTime.Now.Year;

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                int prevYear = year - 1;

                var ledgers = await db.StudentFeeLedgers
                    .AsNoTracking()
                    .Include(l => l.EnrollmentSession)
                    .Include(l => l.FeeTransactions)
                    .Where(l => l.FeeYear == year || l.FeeYear == prevYear)
                    .ToListAsync(cancellationToken);

                var yearTxns = await db.FeeTransactions
                    .AsNoTracking()
                    .Where(t => t.PaymentDate.Year == year || t.PaymentDate.Year == prevYear)
                    .ToListAsync(cancellationToken);

                var yearSeries = BuildYearSeries(ledgers, yearTxns, year);
                var prevYearSeries = BuildYearSeries(ledgers, yearTxns, prevYear);

                var currentRow = yearSeries[month - 1];
                MonthlySummaryRow compRow;
                string compLabel;

                if (string.Equals(compareMode, "lastyear", StringComparison.OrdinalIgnoreCase))
                {
                    compRow = prevYearSeries[month - 1];
                    compLabel = $"{MonthShorts[month - 1]} {prevYear}";
                }
                else
                {
                    if (month > 1)
                    {
                        compRow = yearSeries[month - 2];
                        compLabel = $"{MonthShorts[month - 2]} {year}";
                    }
                    else
                    {
                        compRow = prevYearSeries[11];
                        compLabel = $"Dec {prevYear}";
                    }
                }

                decimal growthPct = compRow.Collected > 0
                    ? Math.Round(((currentRow.Collected - compRow.Collected) / compRow.Collected) * 100m, 1)
                    : (currentRow.Collected > 0 ? 100m : 0m);

                var monthStart = new DateTime(year, month, 1);
                var monthEnd = monthStart.AddMonths(1);

                var allMonthTxns = await db.FeeTransactions
                    .AsNoTracking()
                    .Include(t => t.StudentFeeLedger)
                        .ThenInclude(l => l.EnrollmentSession)
                    .Where(t => t.PaymentDate >= monthStart && t.PaymentDate < monthEnd)
                    .OrderByDescending(t => t.PaymentDate)
                    .ThenByDescending(t => t.TransactionId)
                    .ToListAsync(cancellationToken);

                var positiveMonthTxns = allMonthTxns.Where(t => t.AmountPaid > 0).ToList();

                int daysInMonth = DateTime.DaysInMonth(year, month);
                var dailySeries = new List<DailySummaryRow>(daysInMonth);

                for (int d = 1; d <= daysInMonth; d++)
                {
                    var dt = new DateTime(year, month, d);
                    var dayAllTxns = allMonthTxns.Where(t => t.PaymentDate.Day == d).ToList();
                    var dayReceipts = dayAllTxns.Where(t => t.AmountPaid > 0).ToList();

                    decimal cashAmt = dayAllTxns
                        .Where(t => t.PaymentMethod.Contains("Cash", StringComparison.OrdinalIgnoreCase))
                        .Sum(t => t.AmountPaid);
                    decimal onlineAmt = dayAllTxns.Sum(t => t.AmountPaid) - cashAmt;

                    dailySeries.Add(new DailySummaryRow(
                        Day: d,
                        DateLabel: dt.ToString("dd MMM yyyy"),
                        DayName: dt.ToString("ddd"),
                        ReceiptsCount: dayReceipts.Count,
                        CashAmount: cashAmt,
                        OnlineAmount: onlineAmt,
                        TotalAmount: cashAmt + onlineAmt));
                }

                decimal dailyAvg = daysInMonth > 0 ? Math.Round(currentRow.Collected / daysInMonth, 0) : 0m;
                int peakDay = dailySeries.OrderByDescending(d => d.TotalAmount).FirstOrDefault()?.Day ?? 1;

                var collectorIds = allMonthTxns
                    .Select(t => t.ReceivedByUserId)
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .Distinct()
                    .ToList();

                var userPictures = collectorIds.Count > 0
                    ? await db.Users
                        .AsNoTracking()
                        .Where(u => collectorIds.Contains(u.Id))
                        .ToDictionaryAsync(u => u.Id, u => u.ProfilePicture, cancellationToken)
                    : new Dictionary<string, string?>();

                decimal totalNetTxnSum = allMonthTxns.Sum(t => t.AmountPaid);
                var collectors = allMonthTxns
                    .GroupBy(t => new
                    {
                        UserId = string.IsNullOrWhiteSpace(t.ReceivedByUserId) ? "system" : t.ReceivedByUserId,
                        Name = string.IsNullOrWhiteSpace(t.ReceivedByName) ? "System" : t.ReceivedByName
                    })
                    .OrderByDescending(g => g.Sum(x => x.AmountPaid))
                    .Select(g =>
                    {
                        decimal colSum = g.Sum(x => x.AmountPaid);
                        int pct = totalNetTxnSum > 0 ? (int)Math.Round((colSum / totalNetTxnSum) * 100m) : 0;
                        userPictures.TryGetValue(g.Key.UserId, out var picUrl);

                        return new CollectorSummaryRow(
                            UserId: g.Key.UserId,
                            Name: g.Key.Name,
                            ReceiptsCount: g.Count(x => x.AmountPaid > 0),
                            TotalCollected: colSum,
                            SharePercent: pct,
                            ProfilePicture: picUrl);
                    })
                    .ToList();

                var recentReceipts = positiveMonthTxns
                    .Take(100)
                    .Select(t =>
                    {
                        var es = t.StudentFeeLedger?.EnrollmentSession;
                        string stuId = es is not null
                            ? $"STU-{es.KeyYear}-{es.KeyMon:D2}{es.KeyNo:D2}"
                            : "—";

                        return new RecentReceiptRow(
                            TransactionId: t.TransactionId,
                            TxnCode: $"TXN-{t.PaymentDate:yyMM}-{t.TransactionId:D3}",
                            PaymentDate: t.PaymentDate,
                            StudentName: t.StudentFeeLedger?.StudentFullName ?? "Unknown",
                            FatherName: t.StudentFeeLedger?.EnrollmentSession?.Enrollment?.Student?.FatherName ?? "—",
                            StudentId: stuId,
                            CourseName: t.StudentFeeLedger?.CourseFullName ?? "—",
                            Head: t.StudentFeeLedger?.Head ?? "—",
                            PaymentMethod: string.IsNullOrWhiteSpace(t.PaymentMethod) ? "Cash" : t.PaymentMethod,
                            ReceivedByUserId: string.IsNullOrWhiteSpace(t.ReceivedByUserId) ? "system" : t.ReceivedByUserId,
                            ReceivedByName: string.IsNullOrWhiteSpace(t.ReceivedByName) ? "System" : t.ReceivedByName,
                            AmountPaid: t.AmountPaid);
                    })
                    .ToList();

                var snapshot = new FeeAnalyticsSnapshot(
                    Year: year,
                    Month: month,
                    CurrentMonth: currentRow,
                    ComparisonMonth: compRow,
                    ComparisonLabel: compLabel,
                    GrowthPercent: growthPct,
                    DailyAverage: dailyAvg,
                    PeakDay: peakDay,
                    YearSeries: yearSeries,
                    PreviousYearSeries: prevYearSeries,
                    DailySeries: dailySeries,
                    Collectors: collectors,
                    RecentReceipts: recentReceipts);

                return ServiceResult<FeeAnalyticsSnapshot>.Ok(snapshot);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error building fee analytics snapshot for {Month}/{Year}.", month, year);
                return ServiceResult<FeeAnalyticsSnapshot>.Fail($"Failed to load analytics: {ex.Message}");
            }
        }

        public async Task<ServiceResult<(int Count, decimal EstimatedTotal)>> PreviewBulkMonthlyLedgersAsync(
            int feeMonth,
            int feeYear,
            string? courseId = null,
            string feeHead = "Monthly Fee",
            CancellationToken cancellationToken = default)
        {
            if (feeMonth < 1 || feeMonth > 12 || feeYear < 2000 || feeYear > 2100)
                return ServiceResult<(int, decimal)>.Fail("Invalid month or year.");

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                bool isAdmissionFee = string.Equals(feeHead, "Admission Fee", StringComparison.OrdinalIgnoreCase);

                var query = db.EnrollmentSessions
                    .AsNoTracking()
                    .Include(es => es.Enrollment)
                        .ThenInclude(e => e.Student)
                    .Include(es => es.Enrollment)
                        .ThenInclude(e => e.Course)
                    .Where(es =>
                        es.Status == "Active" &&
                        es.Enrollment.Student.Status == "Active" &&
                        (isAdmissionFee
                            ? (es.StartDate.Year < feeYear || (es.StartDate.Year == feeYear && es.StartDate.Month <= feeMonth))
                            : (es.StartDate.Year < feeYear || (es.StartDate.Year == feeYear && es.StartDate.Month < feeMonth))));

                if (!string.IsNullOrWhiteSpace(courseId) && !string.Equals(courseId, "ALL", StringComparison.OrdinalIgnoreCase))
                {
                    query = query.Where(es => es.CourseId == courseId);
                }

                var eligible = await query.ToListAsync(cancellationToken);
                if (eligible.Count == 0)
                    return ServiceResult<(int, decimal)>.Ok((0, 0m));

                var sessionIds = eligible.Select(s => s.SessionId).ToList();
                var existingIds = await db.StudentFeeLedgers
                    .AsNoTracking()
                    .Where(fl => fl.SessionId.HasValue &&
                                 sessionIds.Contains(fl.SessionId.Value) &&
                                 fl.FeeMonth == feeMonth &&
                                 fl.FeeYear == feeYear &&
                                 fl.Head == feeHead)
                    .Select(fl => fl.SessionId!.Value)
                    .ToHashSetAsync(cancellationToken);

                int count = 0;
                decimal total = 0m;

                foreach (var s in eligible)
                {
                    if (existingIds.Contains(s.SessionId)) continue;

                    decimal fee = isAdmissionFee
                        ? s.Enrollment.Course.AdmissionFee
                        : s.Enrollment.Course.MonthlyFee;

                    if (fee <= 0) continue;

                    count++;
                    total += fee;
                }

                return ServiceResult<(int, decimal)>.Ok((count, total));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error previewing bulk ledgers.");
                return ServiceResult<(int, decimal)>.Fail($"Preview error: {ex.Message}");
            }
        }

        public async Task<ServiceResult<int>> GenerateBulkMonthlyLedgersFilteredAsync(
            int feeMonth,
            int feeYear,
            string? courseId = null,
            string feeHead = "Monthly Fee",
            CancellationToken cancellationToken = default)
        {
            if (feeMonth < 1 || feeMonth > 12)
                return ServiceResult<int>.Fail("Invalid fee month.");

            if (feeYear < 2000 || feeYear > 2100)
                return ServiceResult<int>.Fail("Invalid fee year.");

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                bool isAdmissionFee = string.Equals(feeHead, "Admission Fee", StringComparison.OrdinalIgnoreCase);

                var query = db.EnrollmentSessions
                    .AsNoTracking()
                    .Include(es => es.Enrollment)
                        .ThenInclude(e => e.Student)
                    .Include(es => es.Enrollment)
                        .ThenInclude(e => e.Course)
                    .Where(es =>
                        es.Status == "Active" &&
                        es.Enrollment.Student.Status == "Active" &&
                        (isAdmissionFee
                            ? (es.StartDate.Year < feeYear || (es.StartDate.Year == feeYear && es.StartDate.Month <= feeMonth))
                            : (es.StartDate.Year < feeYear || (es.StartDate.Year == feeYear && es.StartDate.Month < feeMonth))));

                if (!string.IsNullOrWhiteSpace(courseId) && !string.Equals(courseId, "ALL", StringComparison.OrdinalIgnoreCase))
                {
                    query = query.Where(es => es.CourseId == courseId);
                }

                var eligibleSessions = await query.ToListAsync(cancellationToken);
                if (!eligibleSessions.Any())
                    return ServiceResult<int>.Ok(0, "No eligible active sessions found.");

                var sessionIds = eligibleSessions.Select(s => s.SessionId).ToList();
                var existingIds = await db.StudentFeeLedgers
                    .AsNoTracking()
                    .Where(fl => fl.SessionId.HasValue &&
                                 sessionIds.Contains(fl.SessionId.Value) &&
                                 fl.FeeMonth == feeMonth &&
                                 fl.FeeYear == feeYear &&
                                 fl.Head == feeHead)
                    .Select(fl => fl.SessionId!.Value)
                    .ToHashSetAsync(cancellationToken);

                var (actorUserId, actorName) = await GetCurrentActorAsync(db, cancellationToken);
                var newLedgers = new List<StudentFeeLedger>();

                foreach (var session in eligibleSessions)
                {
                    if (existingIds.Contains(session.SessionId)) continue;

                    decimal amount = isAdmissionFee
                        ? session.Enrollment.Course.AdmissionFee
                        : session.Enrollment.Course.MonthlyFee;

                    if (amount <= 0) continue;

                    newLedgers.Add(new StudentFeeLedger
                    {
                        SessionId = session.SessionId,
                        FeeMonth = feeMonth,
                        FeeYear = feeYear,
                        TotalAmount = amount,
                        DiscountAmount = 0m,
                        StudentFullName = session.Enrollment.Student.StudentName,
                        CourseFullName = session.Enrollment.Course.CourseName,
                        Head = feeHead,
                        CreatedAt = DateTime.Now,
                        CreatedByUserId = actorUserId,
                        CreatedByName = actorName
                    });
                }

                if (newLedgers.Count == 0)
                    return ServiceResult<int>.Ok(0, $"All eligible {feeHead} ledgers for {feeMonth:D2}/{feeYear} already exist.");

                db.StudentFeeLedgers.AddRange(newLedgers);
                await db.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Generated {Count} {Head} ledgers for {Month}/{Year} by {Actor}.",
                    newLedgers.Count, feeHead, feeMonth, feeYear, actorName);

                return ServiceResult<int>.Ok(newLedgers.Count, $"{newLedgers.Count} {feeHead} ledger(s) generated for {feeMonth:D2}/{feeYear}.");
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Database constraint error during bulk ledger generation.");
                return ServiceResult<int>.Fail("Some ledgers already exist or a database constraint failed.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating filtered bulk ledgers.");
                return ServiceResult<int>.Fail($"Failed to generate ledgers: {ex.Message}");
            }
        }

        public async Task<ServiceResult<List<DefaulterStudentItem>>> GetDefaulterStudentsAsync(
            int unpaidMonthsThreshold,
            CancellationToken cancellationToken = default)
        {
            if (unpaidMonthsThreshold < 1) unpaidMonthsThreshold = 1;

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var activeLedgers = await db.StudentFeeLedgers
                    .AsNoTracking()
                    .Where(l =>
                        l.TotalAmount > 0 &&
                        l.EnrollmentSession != null &&
                        l.EnrollmentSession.Enrollment.Student.Status == "Active")
                    .Select(l => new
                    {
                        l.FeeYear,
                        l.FeeMonth,
                        l.TotalAmount,
                        PaidAmount = l.FeeTransactions.Select(t => t.AmountPaid).ToList(),
                        Student = l.EnrollmentSession!.Enrollment.Student
                    })
                    .ToListAsync(cancellationToken);

                var defaulters = activeLedgers
                    .Select(x => new
                    {
                        x.FeeYear,
                        x.FeeMonth,
                        Due = x.TotalAmount - x.PaidAmount.Sum(),
                        x.Student
                    })
                    .Where(x => x.Due > 0m)
                    .GroupBy(x => new { x.Student.KeyYear, x.Student.KeyMon, x.Student.KeyNo })
                    .Select(g =>
                    {
                        var first = g.First().Student;
                        var distinctMonths = g
                            .Select(m => (m.FeeYear, m.FeeMonth))
                            .Distinct()
                            .OrderBy(m => m.FeeYear)
                            .ThenBy(m => m.FeeMonth)
                            .ToList();

                        if (distinctMonths.Count < unpaidMonthsThreshold)
                            return null;

                        var oldest = distinctMonths.First();
                        int mIdx = Math.Clamp(oldest.FeeMonth - 1, 0, 11);

                        return new DefaulterStudentItem(
                            StudentId: first.StudentId,
                            KeyYear: first.KeyYear,
                            KeyMon: first.KeyMon,
                            KeyNo: first.KeyNo,
                            StudentName: first.StudentName,
                            Contact: first.Contact ?? "—",
                            UnpaidMonthsCount: distinctMonths.Count,
                            TotalDueAmount: g.Sum(x => x.Due),
                            OldestUnpaidMonth: $"{MonthShorts[mIdx]} {oldest.FeeYear}");
                    })
                    .Where(d => d is not null)
                    .Select(d => d!)
                    .OrderByDescending(d => d.UnpaidMonthsCount)
                    .ThenByDescending(d => d.TotalDueAmount)
                    .ToList();

                return ServiceResult<List<DefaulterStudentItem>>.Ok(defaulters);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error finding defaulter students.");
                return ServiceResult<List<DefaulterStudentItem>>.Fail($"Failed to scan defaulters: {ex.Message}");
            }
        }

        public async Task<ServiceResult<int>> DeactivateDefaultersAsync(
            List<string> studentIds,
            bool closeActiveSessions = true,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            if (studentIds is null || studentIds.Count == 0)
                return ServiceResult<int>.Fail("No students selected for deactivation.");

            try
            {
                var authState = await _authStateProvider.GetAuthenticationStateAsync();
                if (authState.User.Identity?.IsAuthenticated != true || !authState.User.IsInRole("Admin"))
                    return ServiceResult<int>.Fail("Only an Admin can deactivate defaulter students.");

                var parsedKeys = new HashSet<(int Year, int Mon, int No)>();
                foreach (var rawId in studentIds.Distinct())
                {
                    if (StudentIdHelper.TryParseStudentId(rawId, out int y, out int m, out int n))
                        parsedKeys.Add((y, m, n));
                }

                if (parsedKeys.Count == 0)
                    return ServiceResult<int>.Fail("No valid student IDs provided.");

                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var years = parsedKeys.Select(k => k.Year).Distinct().ToList();
                var candidateStudents = await db.Students
                    .Include(s => s.Enrollments)
                        .ThenInclude(e => e.EnrollmentSessions)
                    .Where(s => years.Contains(s.KeyYear) && s.Status != "Inactive")
                    .ToListAsync(cancellationToken);

                var targetStudents = candidateStudents
                    .Where(s => parsedKeys.Contains((s.KeyYear, s.KeyMon, s.KeyNo)))
                    .ToList();

                if (targetStudents.Count == 0)
                    return ServiceResult<int>.Ok(0, "No active students matched the selection.");

                var (actorUserId, actorName) = await GetCurrentActorAsync(db, cancellationToken);
                var today = DateOnly.FromDateTime(DateTime.Today);
                string cleanReason = string.IsNullOrWhiteSpace(reason) ? "Auto-deactivated due to unpaid fees" : reason.Trim();

                int affected = 0;

                foreach (var student in targetStudents)
                {
                    student.Status = "Inactive";

                    if (closeActiveSessions)
                    {
                        foreach (var es in student.Enrollments.SelectMany(e => e.EnrollmentSessions))
                        {
                            if (string.Equals(es.Status, "Active", StringComparison.OrdinalIgnoreCase))
                            {
                                es.Status = "Left";
                                es.EndDate = today;
                                es.LeavingReason = cleanReason;
                                es.ClosedByUserId = actorUserId;
                                es.ClosedByName = actorName;
                            }
                        }
                    }

                    affected++;
                }

                await db.SaveChangesAsync(cancellationToken);
                return ServiceResult<int>.Ok(affected, $"{affected} defaulter student(s) deactivated successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deactivating defaulter students.");
                return ServiceResult<int>.Fail($"Deactivation failed: {ex.Message}");
            }
        }

        private static List<MonthlySummaryRow> BuildYearSeries(
            List<StudentFeeLedger> allLedgers,
            List<FeeTransaction> allYearTransactions,
            int year)
        {
            var list = new List<MonthlySummaryRow>(12);

            for (int m = 1; m <= 12; m++)
            {
                // Billing Basis (by Ledger FeeYear / FeeMonth)
                var monthLedgers = allLedgers.Where(l => l.FeeYear == year && l.FeeMonth == m).ToList();
                decimal billed = monthLedgers.Sum(l => l.TotalAmount + l.DiscountAmount);
                decimal discount = monthLedgers.Sum(l => l.DiscountAmount);
                decimal settledOnLedgers = monthLedgers.SelectMany(l => l.FeeTransactions).Sum(t => t.AmountPaid);
                decimal due = monthLedgers.Sum(l => Math.Max(0m, l.TotalAmount - l.FeeTransactions.Sum(t => t.AmountPaid)));
                int pendingCount = monthLedgers.Count(l => (l.TotalAmount - l.FeeTransactions.Sum(t => t.AmountPaid)) > 0m);

                // Cash Basis (by actual PaymentDate across ALL ledgers, including next year's advance)
                decimal cashCollected = allYearTransactions
                    .Where(t => t.PaymentDate.Year == year && t.PaymentDate.Month == m)
                    .Sum(t => t.AmountPaid);

                // Difference = Advance / Previous month dues received in this month
                decimal advanceOrCrossMonth = cashCollected - settledOnLedgers;

                list.Add(new MonthlySummaryRow(
                    Year: year,
                    Month: m,
                    MonthName: MonthNames[m - 1],
                    MonthShort: MonthShorts[m - 1],
                    Billed: billed,
                    Discount: discount,
                    Collected: cashCollected,
                    Due: due,
                    PendingCount: pendingCount,
                    SettledOnLedgers: settledOnLedgers,
                    AdvanceOrCrossMonth: advanceOrCrossMonth));
            }
            return list;
        }

        public async Task<ServiceResult<FeeAnalyticsSnapshot>> GetFeeAnalyticsSnapshotAsync(
            string analysisMode,
            int year,
            int month,
            DateTime? startTime = null,
            DateTime? endTime = null,
            string compareMode = "prev",
            CancellationToken cancellationToken = default)
        {
            string mode = string.IsNullOrWhiteSpace(analysisMode)
                ? "monthly"
                : analysisMode.Trim().ToLowerInvariant();

            if (mode != "daily" && mode != "yearly")
                mode = "monthly";

            if (month < 1 || month > 12) month = DateTime.Now.Month;
            if (year < 2000 || year > 2100) year = DateTime.Now.Year;

            DateTime rangeStart;
            DateTime rangeEnd;

            if (mode == "daily")
            {
                rangeStart = startTime ?? DateTime.Today;
                rangeEnd = endTime ?? rangeStart.AddDays(1);

                if (rangeEnd <= rangeStart)
                    return ServiceResult<FeeAnalyticsSnapshot>.Fail("End time must be greater than start time.");

                year = rangeStart.Year;
                month = rangeStart.Month;
            }
            else if (mode == "yearly")
            {
                rangeStart = new DateTime(year, 1, 1);
                rangeEnd = new DateTime(year + 1, 1, 1);
            }
            else
            {
                rangeStart = new DateTime(year, month, 1);
                rangeEnd = rangeStart.AddMonths(1);
            }

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                int prevYear = year - 1;

                var ledgers = await db.StudentFeeLedgers
                    .AsNoTracking()
                    .Include(l => l.EnrollmentSession)
                    .Include(l => l.FeeTransactions)
                    .Where(l => l.FeeYear == year || l.FeeYear == prevYear)
                    .ToListAsync(cancellationToken);

                var yearTxns = await db.FeeTransactions
                    .AsNoTracking()
                    .Where(t => t.PaymentDate.Year == year || t.PaymentDate.Year == prevYear)
                    .ToListAsync(cancellationToken);

                var yearSeries = BuildYearSeries(ledgers, yearTxns, year);
                var prevYearSeries = BuildYearSeries(ledgers, yearTxns, prevYear);

                var txnsInRange = await db.FeeTransactions
                    .AsNoTracking()
                    .Include(t => t.StudentFeeLedger)
                        .ThenInclude(l => l.EnrollmentSession)
                    .Where(t => t.PaymentDate >= rangeStart && t.PaymentDate < rangeEnd)
                    .OrderByDescending(t => t.PaymentDate)
                    .ThenByDescending(t => t.TransactionId)
                    .ToListAsync(cancellationToken);

                MonthlySummaryRow activeSummary;
                MonthlySummaryRow compRow;
                string compLabel;

                if (mode == "daily")
                {
                    var span = rangeEnd - rangeStart;
                    var prevStart = rangeStart - span;
                    var prevEnd = rangeStart;

                    var prevTxns = await db.FeeTransactions
                        .AsNoTracking()
                        .Where(t => t.PaymentDate >= prevStart && t.PaymentDate < prevEnd)
                        .ToListAsync(cancellationToken);

                    decimal todayCollected = txnsInRange.Sum(t => t.AmountPaid);
                    decimal prevCollected = prevTxns.Sum(t => t.AmountPaid);

                    var activeLedgers = ledgers.Where(l => l.FeeYear == year && l.FeeMonth == month).ToList();
                    decimal currentDue = activeLedgers.Sum(l => Math.Max(0m, l.TotalAmount - l.FeeTransactions.Sum(t => t.AmountPaid)));
                    int pendingCount = activeLedgers.Count(l => (l.TotalAmount - l.FeeTransactions.Sum(t => t.AmountPaid)) > 0m);

                    activeSummary = new MonthlySummaryRow(
                        Year: year,
                        Month: month,
                        MonthName: rangeStart.ToString("dd MMM yyyy"),
                        MonthShort: rangeStart.ToString("dd MMM"),
                        Billed: todayCollected,
                        Discount: 0m,
                        Collected: todayCollected,
                        Due: currentDue,
                        PendingCount: pendingCount);

                    compRow = new MonthlySummaryRow(
                        Year: prevStart.Year,
                        Month: prevStart.Month,
                        MonthName: prevStart.ToString("dd MMM yyyy"),
                        MonthShort: prevStart.ToString("dd MMM"),
                        Billed: prevCollected,
                        Discount: 0m,
                        Collected: prevCollected,
                        Due: 0m,
                        PendingCount: 0);

                    compLabel = prevStart.ToString("dd MMM");
                }
                else if (mode == "yearly")
                {
                    activeSummary = new MonthlySummaryRow(
                        Year: year,
                        Month: 0,
                        MonthName: $"Year {year}",
                        MonthShort: year.ToString(),
                        Billed: yearSeries.Sum(x => x.Billed),
                        Discount: yearSeries.Sum(x => x.Discount),
                        Collected: yearSeries.Sum(x => x.Collected),
                        Due: yearSeries.Sum(x => x.Due),
                        PendingCount: yearSeries.Sum(x => x.PendingCount));

                    compRow = new MonthlySummaryRow(
                        Year: prevYear,
                        Month: 0,
                        MonthName: $"Year {prevYear}",
                        MonthShort: prevYear.ToString(),
                        Billed: prevYearSeries.Sum(x => x.Billed),
                        Discount: prevYearSeries.Sum(x => x.Discount),
                        Collected: prevYearSeries.Sum(x => x.Collected),
                        Due: prevYearSeries.Sum(x => x.Due),
                        PendingCount: prevYearSeries.Sum(x => x.PendingCount));

                    compLabel = prevYear.ToString();
                }
                else
                {
                    activeSummary = yearSeries[month - 1];

                    if (string.Equals(compareMode, "lastyear", StringComparison.OrdinalIgnoreCase))
                    {
                        compRow = prevYearSeries[month - 1];
                        compLabel = $"{MonthShorts[month - 1]} {prevYear}";
                    }
                    else
                    {
                        if (month > 1)
                        {
                            compRow = yearSeries[month - 2];
                            compLabel = $"{MonthShorts[month - 2]} {year}";
                        }
                        else
                        {
                            compRow = prevYearSeries[11];
                            compLabel = $"Dec {prevYear}";
                        }
                    }
                }

                decimal growthPct = compRow.Collected > 0
                    ? Math.Round(((activeSummary.Collected - compRow.Collected) / compRow.Collected) * 100m, 1)
                    : (activeSummary.Collected > 0 ? 100m : 0m);

                var dailySeries = new List<DailySummaryRow>();
                decimal avgValue;
                int peakSlot;

                if (mode == "daily")
                {
                    for (int h = 0; h < 24; h++)
                    {
                        var slotStart = rangeStart.Date.AddHours(h);
                        var slotEnd = slotStart.AddHours(1);
                        var slotTxns = txnsInRange.Where(t => t.PaymentDate >= slotStart && t.PaymentDate < slotEnd).ToList();
                        var slotReceipts = slotTxns.Where(t => t.AmountPaid > 0).ToList();

                        decimal cashAmt = slotTxns
                            .Where(t => t.PaymentMethod.Contains("Cash", StringComparison.OrdinalIgnoreCase))
                            .Sum(t => t.AmountPaid);
                        decimal onlineAmt = slotTxns.Sum(t => t.AmountPaid) - cashAmt;

                        dailySeries.Add(new DailySummaryRow(
                            Day: h,
                            DateLabel: $"{slotStart:hh:mm tt} - {slotEnd:hh:mm tt}",
                            DayName: slotStart.ToString("hh tt"),
                            ReceiptsCount: slotReceipts.Count,
                            CashAmount: cashAmt,
                            OnlineAmount: onlineAmt,
                            TotalAmount: cashAmt + onlineAmt));
                    }

                    int activeHours = dailySeries.Count(d => d.TotalAmount > 0);
                    avgValue = activeHours > 0 ? Math.Round(activeSummary.Collected / activeHours, 0) : activeSummary.Collected;
                    peakSlot = dailySeries.OrderByDescending(d => d.TotalAmount).FirstOrDefault()?.Day ?? 0;
                }
                else if (mode == "yearly")
                {
                    for (int m = 1; m <= 12; m++)
                    {
                        var mTxns = txnsInRange.Where(t => t.PaymentDate.Month == m).ToList();
                        var mReceipts = mTxns.Where(t => t.AmountPaid > 0).ToList();

                        decimal cashAmt = mTxns
                            .Where(t => t.PaymentMethod.Contains("Cash", StringComparison.OrdinalIgnoreCase))
                            .Sum(t => t.AmountPaid);
                        decimal onlineAmt = mTxns.Sum(t => t.AmountPaid) - cashAmt;

                        dailySeries.Add(new DailySummaryRow(
                            Day: m,
                            DateLabel: $"{MonthNames[m - 1]} {year}",
                            DayName: MonthShorts[m - 1],
                            ReceiptsCount: mReceipts.Count,
                            CashAmount: cashAmt,
                            OnlineAmount: onlineAmt,
                            TotalAmount: cashAmt + onlineAmt));
                    }

                    avgValue = Math.Round(activeSummary.Collected / 12m, 0);
                    peakSlot = dailySeries.OrderByDescending(d => d.TotalAmount).FirstOrDefault()?.Day ?? 1;
                }
                else
                {
                    int daysInMonth = DateTime.DaysInMonth(year, month);
                    for (int d = 1; d <= daysInMonth; d++)
                    {
                        var dt = new DateTime(year, month, d);
                        var dayAllTxns = txnsInRange.Where(t => t.PaymentDate.Day == d).ToList();
                        var dayReceipts = dayAllTxns.Where(t => t.AmountPaid > 0).ToList();

                        decimal cashAmt = dayAllTxns
                            .Where(t => t.PaymentMethod.Contains("Cash", StringComparison.OrdinalIgnoreCase))
                            .Sum(t => t.AmountPaid);
                        decimal onlineAmt = dayAllTxns.Sum(t => t.AmountPaid) - cashAmt;

                        dailySeries.Add(new DailySummaryRow(
                            Day: d,
                            DateLabel: dt.ToString("dd MMM yyyy"),
                            DayName: dt.ToString("ddd"),
                            ReceiptsCount: dayReceipts.Count,
                            CashAmount: cashAmt,
                            OnlineAmount: onlineAmt,
                            TotalAmount: cashAmt + onlineAmt));
                    }

                    avgValue = daysInMonth > 0 ? Math.Round(activeSummary.Collected / daysInMonth, 0) : 0m;
                    peakSlot = dailySeries.OrderByDescending(d => d.TotalAmount).FirstOrDefault()?.Day ?? 1;
                }

                var collectorIds = txnsInRange
                    .Select(t => t.ReceivedByUserId)
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .Distinct()
                    .ToList();

                var userPictures = collectorIds.Count > 0
                    ? await db.Users
                        .AsNoTracking()
                        .Where(u => collectorIds.Contains(u.Id))
                        .ToDictionaryAsync(u => u.Id, u => u.ProfilePicture, cancellationToken)
                    : new Dictionary<string, string?>();

                decimal totalNetTxnSum = txnsInRange.Sum(t => t.AmountPaid);
                var collectors = txnsInRange
                    .GroupBy(t => new
                    {
                        UserId = string.IsNullOrWhiteSpace(t.ReceivedByUserId) ? "system" : t.ReceivedByUserId,
                        Name = string.IsNullOrWhiteSpace(t.ReceivedByName) ? "System" : t.ReceivedByName
                    })
                    .OrderByDescending(g => g.Sum(x => x.AmountPaid))
                    .Select(g =>
                    {
                        decimal colSum = g.Sum(x => x.AmountPaid);
                        int pct = totalNetTxnSum > 0 ? (int)Math.Round((colSum / totalNetTxnSum) * 100m) : 0;
                        userPictures.TryGetValue(g.Key.UserId, out var picUrl);

                        return new CollectorSummaryRow(
                            UserId: g.Key.UserId,
                            Name: g.Key.Name,
                            ReceiptsCount: g.Count(x => x.AmountPaid > 0),
                            TotalCollected: colSum,
                            SharePercent: pct,
                            ProfilePicture: picUrl);
                    })
                    .ToList();

                var recentReceipts = txnsInRange
                    .Where(t => t.AmountPaid > 0)
                    .Take(mode == "daily" ? 500 : 150)
                    .Select(t =>
                    {
                        var es = t.StudentFeeLedger?.EnrollmentSession;
                        string stuId = es is not null
                            ? $"STU-{es.KeyYear}-{es.KeyMon:D2}{es.KeyNo:D2}"
                            : "—";

                        return new RecentReceiptRow(
                            TransactionId: t.TransactionId,
                            TxnCode: $"TXN-{t.PaymentDate:yyMM}-{t.TransactionId:D3}",
                            PaymentDate: t.PaymentDate,
                            StudentName: t.StudentFeeLedger?.StudentFullName ?? "Unknown",
                            FatherName: t.StudentFeeLedger?.EnrollmentSession?.Enrollment?.Student?.FatherName ?? "—",
                            StudentId: stuId,
                            CourseName: t.StudentFeeLedger?.CourseFullName ?? "—",
                            Head: t.StudentFeeLedger?.Head ?? "—",
                            PaymentMethod: string.IsNullOrWhiteSpace(t.PaymentMethod) ? "Cash" : t.PaymentMethod,
                            ReceivedByUserId: string.IsNullOrWhiteSpace(t.ReceivedByUserId) ? "system" : t.ReceivedByUserId,
                            ReceivedByName: string.IsNullOrWhiteSpace(t.ReceivedByName) ? "System" : t.ReceivedByName,
                            AmountPaid: t.AmountPaid);
                    })
                    .ToList();

                var snapshot = new FeeAnalyticsSnapshot(
                    Year: year,
                    Month: month,
                    CurrentMonth: activeSummary,
                    ComparisonMonth: compRow,
                    ComparisonLabel: compLabel,
                    GrowthPercent: growthPct,
                    DailyAverage: avgValue,
                    PeakDay: peakSlot,
                    YearSeries: yearSeries,
                    PreviousYearSeries: prevYearSeries,
                    DailySeries: dailySeries,
                    Collectors: collectors,
                    RecentReceipts: recentReceipts,
                    AnalysisMode: mode,
                    RangeStart: rangeStart,
                    RangeEnd: rangeEnd);

                return ServiceResult<FeeAnalyticsSnapshot>.Ok(snapshot);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error building fee analytics snapshot ({Mode}).", mode);
                return ServiceResult<FeeAnalyticsSnapshot>.Fail($"Failed to load analytics: {ex.Message}");
            }
        }
        public async Task<ServiceResult<int>> DeleteMultipleLedgersAsync(
            List<int> ledgerIds,
            CancellationToken cancellationToken = default)
        {
            if (ledgerIds is null || ledgerIds.Count == 0)
                return ServiceResult<int>.Fail("No ledgers selected for deletion.");

            try
            {
                var authState = await _authStateProvider.GetAuthenticationStateAsync();
                var user = authState.User;

                if (user.Identity?.IsAuthenticated != true || !user.IsInRole("Admin"))
                    return ServiceResult<int>.Fail("Only an Admin can bulk delete fee ledgers.");

                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var targetIds = ledgerIds.Distinct().ToList();
                var ledgers = await db.StudentFeeLedgers
                    .Include(l => l.FeeTransactions)
                    .Where(l => targetIds.Contains(l.FeeLedgerId))
                    .ToListAsync(cancellationToken);

                if (ledgers.Count == 0)
                    return ServiceResult<int>.Fail("No matching ledgers found.");

                int totalTxns = 0;
                foreach (var l in ledgers)
                {
                    if (l.FeeTransactions.Count > 0)
                    {
                        totalTxns += l.FeeTransactions.Count;
                        db.FeeTransactions.RemoveRange(l.FeeTransactions);
                    }
                }

                db.StudentFeeLedgers.RemoveRange(ledgers);
                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<int>.Ok(
                    ledgers.Count,
                    totalTxns > 0
                        ? $"{ledgers.Count} ledger(s) and {totalTxns} attached payment transaction(s) permanently deleted."
                        : $"{ledgers.Count} ledger(s) permanently deleted.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error bulk deleting fee ledgers.");
                return ServiceResult<int>.Fail($"Bulk delete failed: {ex.Message}");
            }
        }
    }
}
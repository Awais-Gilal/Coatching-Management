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
                    .AnyAsync(fl => fl.SessionId == sessionId && fl.FeeMonth == feeMonth && fl.FeeYear == feeYear, cancellationToken);

                if (alreadyExists)
                    return ServiceResult<StudentFeeLedger>.Fail($"Fee ledger for {feeMonth:D2}/{feeYear} already exists for this session.");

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
                return ServiceResult<StudentFeeLedger>.Fail($"Database constraint error: {dbEx.InnerException?.Message ?? dbEx.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error generating ledger for session {SessionId}.", sessionId);
                return ServiceResult<StudentFeeLedger>.Fail($"Failed to generate monthly ledger: {ex.Message}");
            }
        }

        public async Task<ServiceResult<int>> GenerateBulkMonthlyLedgersAsync(
            int feeMonth,
            int feeYear,
            CancellationToken cancellationToken = default)
        {
            if (feeMonth < 1 || feeMonth > 12)
                return ServiceResult<int>.Fail("Invalid fee month.");

            if (feeYear < 2000 || feeYear > 2100)
                return ServiceResult<int>.Fail("Invalid fee year.");

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var eligibleSessions = await db.EnrollmentSessions
                    .AsNoTracking()
                    .Include(es => es.Enrollment)
                        .ThenInclude(e => e.Student)
                    .Include(es => es.Enrollment)
                        .ThenInclude(e => e.Course)
                    .Where(es =>
                        es.Status == "Active" &&
                        es.Enrollment.Student.Status == "Active" &&
                        (es.StartDate.Year < feeYear || (es.StartDate.Year == feeYear && es.StartDate.Month < feeMonth)))
                    .ToListAsync(cancellationToken);

                if (!eligibleSessions.Any())
                    return ServiceResult<int>.Ok(0, "No eligible active sessions found for monthly fee generation.");

                var sessionIds = eligibleSessions.Select(s => s.SessionId).ToList();

                var existingSessionIds = await db.StudentFeeLedgers
                    .AsNoTracking()
                    .Where(fl => fl.SessionId.HasValue &&
                                 sessionIds.Contains(fl.SessionId.Value) &&
                                 fl.FeeMonth == feeMonth &&
                                 fl.FeeYear == feeYear)
                    .Select(fl => fl.SessionId!.Value)
                    .ToHashSetAsync(cancellationToken);

                var (actorUserId, actorName) = await GetCurrentActorAsync(db, cancellationToken);

                var newLedgers = new List<StudentFeeLedger>();
                foreach (var session in eligibleSessions)
                {
                    if (existingSessionIds.Contains(session.SessionId))
                        continue;

                    if (session.Enrollment.Course.MonthlyFee <= 0)
                        continue;

                    newLedgers.Add(new StudentFeeLedger
                    {
                        SessionId = session.SessionId,
                        FeeMonth = feeMonth,
                        FeeYear = feeYear,
                        TotalAmount = session.Enrollment.Course.MonthlyFee,
                        DiscountAmount = 0,
                        StudentFullName = session.Enrollment.Student.StudentName,
                        CourseFullName = session.Enrollment.Course.CourseName,
                        Head = "Monthly Fee",
                        CreatedAt = DateTime.Now,
                        CreatedByUserId = actorUserId,
                        CreatedByName = actorName
                    });
                }

                if (newLedgers.Count == 0)
                    return ServiceResult<int>.Ok(0, $"All eligible monthly ledgers for {feeMonth:D2}/{feeYear} are already generated.");

                db.StudentFeeLedgers.AddRange(newLedgers);
                await db.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Generated {Count} monthly fee ledgers for {Month}/{Year} by {Actor}.",
                    newLedgers.Count, feeMonth, feeYear, actorName);

                return ServiceResult<int>.Ok(newLedgers.Count, $"{newLedgers.Count} monthly fee ledger(s) generated for {feeMonth:D2}/{feeYear}.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during bulk monthly ledger generation for {Month}/{Year}.", feeMonth, feeYear);
                return ServiceResult<int>.Fail($"Failed to generate bulk ledgers: {ex.Message}");
            }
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

                if (user.Identity?.IsAuthenticated != true)
                    return ServiceResult<bool>.Fail("User is not authenticated.");

                if (!user.IsInRole("Admin"))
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
                    var end = toDate.Value.ToDateTime(TimeOnly.MaxValue);
                    query = query.Where(t => t.PaymentDate <= end);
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
    }
}
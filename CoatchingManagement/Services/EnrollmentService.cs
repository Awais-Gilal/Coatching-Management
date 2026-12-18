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
    public class EnrollmentService : IEnrollmentService
    {
        private readonly IDbContextFactory<AppDbContext> _dbFactory;
        private readonly AuthenticationStateProvider _authStateProvider;
        private readonly ILogger<EnrollmentService> _logger;

        public EnrollmentService(
            IDbContextFactory<AppDbContext> dbFactory,
            AuthenticationStateProvider authStateProvider,
            ILogger<EnrollmentService> logger)
        {
            _dbFactory = dbFactory;
            _authStateProvider = authStateProvider;
            _logger = logger;
        }

        private async Task<(string? UserId, string UserName, bool IsAdmin)> GetCurrentActorAsync(AppDbContext db, CancellationToken cancellationToken)
        {
            try
            {
                var authState = await _authStateProvider.GetAuthenticationStateAsync();
                var principal = authState.User;

                if (principal.Identity?.IsAuthenticated != true)
                    return (null, "System", false);

                bool isAdmin = principal.IsInRole("Admin");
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
                        return (userId, !string.IsNullOrWhiteSpace(fullName) ? fullName : (user.Email ?? email ?? "User"), isAdmin);
                    }
                }

                return (userId, email ?? "User", isAdmin);
            }
            catch
            {
                return (null, "System", false);
            }
        }

        public async Task<ServiceResult<EnrollmentSession>> EnrollStudentInCourseAsync(
            int keyYear,
            int keyMon,
            int keyNo,
            string courseId,
            decimal admissionFeePaid = 0,
            decimal admissionDiscount = 0,
            string paymentMethod = "Cash",
            string? paymentRemarks = null,
            string? sessionNotes = null,
            CancellationToken cancellationToken = default)
        {
            var validation = new ServiceResult<EnrollmentSession>();

            if (string.IsNullOrWhiteSpace(courseId))
                validation.AddError(nameof(courseId), "Course selection is required.");

            if (admissionFeePaid < 0)
                validation.AddError(nameof(admissionFeePaid), "Admission fee paid cannot be negative.");

            if (admissionDiscount < 0)
                validation.AddError(nameof(admissionDiscount), "Admission discount cannot be negative.");

            if (admissionFeePaid > 0 && string.IsNullOrWhiteSpace(paymentMethod))
                validation.AddError(nameof(paymentMethod), "Payment method is required when fee is paid.");

            if (!validation.Success)
            {
                validation.Message = "Please fix the validation errors before enrolling.";
                return validation;
            }

            string cleanCourseId = courseId.Trim();

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var student = await db.Students
                    .FirstOrDefaultAsync(s => s.KeyYear == keyYear && s.KeyMon == keyMon && s.KeyNo == keyNo, cancellationToken);

                if (student is null)
                    return ServiceResult<EnrollmentSession>.Fail("Student record not found.");

                var course = await db.Courses
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.CourseId == cleanCourseId, cancellationToken);

                if (course is null)
                    return ServiceResult<EnrollmentSession>.Fail($"Selected course '{cleanCourseId}' does not exist.");

                if (!string.Equals(course.Status, "Active", StringComparison.OrdinalIgnoreCase))
                    return ServiceResult<EnrollmentSession>.Fail($"Course '{course.CourseName}' is currently inactive.");

                if (admissionDiscount > course.AdmissionFee)
                {
                    var err = new ServiceResult<EnrollmentSession> { Message = "Invalid discount amount." };
                    err.AddError(nameof(admissionDiscount), $"Discount ({admissionDiscount:N0}) cannot exceed admission fee ({course.AdmissionFee:N0}).");
                    return err;
                }

                decimal netAdmissionFee = course.AdmissionFee - admissionDiscount;

                if (admissionFeePaid > netAdmissionFee)
                {
                    var err = new ServiceResult<EnrollmentSession> { Message = "Overpayment is not allowed." };
                    err.AddError(nameof(admissionFeePaid), $"Paid amount ({admissionFeePaid:N0}) exceeds payable admission fee ({netAdmissionFee:N0}).");
                    return err;
                }

                bool hasActiveSession = await db.EnrollmentSessions
                    .AsNoTracking()
                    .AnyAsync(es =>
                        es.KeyYear == keyYear &&
                        es.KeyMon == keyMon &&
                        es.KeyNo == keyNo &&
                        es.CourseId == course.CourseId &&
                        es.Status == "Active",
                        cancellationToken);

                if (hasActiveSession)
                    return ServiceResult<EnrollmentSession>.Fail($"Student is already actively enrolled in '{course.CourseName}'.");

                var (actorUserId, actorName, _) = await GetCurrentActorAsync(db, cancellationToken);
                string formattedId = StudentIdHelper.FormatStudentId(keyYear, keyMon, keyNo);

                var strategy = db.Database.CreateExecutionStrategy();
                ServiceResult<EnrollmentSession>? executionResult = null;

                await strategy.ExecuteAsync(async () =>
                {
                    await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                    try
                    {
                        var now = DateTime.Now;
                        var today = DateOnly.FromDateTime(now);

                        if (!string.Equals(student.Status, "Active", StringComparison.OrdinalIgnoreCase))
                        {
                            student.Status = "Active";
                            student.UpdatedDate = today;
                            student.UpdatedByUserId = actorUserId;
                            student.UpdatedByName = actorName;
                        }

                        var enrollment = await db.Enrollments
                            .FirstOrDefaultAsync(e =>
                                e.KeyYear == keyYear &&
                                e.KeyMon == keyMon &&
                                e.KeyNo == keyNo &&
                                e.CourseId == course.CourseId,
                                cancellationToken);

                        if (enrollment is null)
                        {
                            enrollment = new Enrollment
                            {
                                KeyYear = keyYear,
                                KeyMon = keyMon,
                                KeyNo = keyNo,
                                CourseId = course.CourseId,
                                CompCode = formattedId,
                                EntryDate = today,
                                CreatedByUserId = actorUserId,
                                CreatedByName = actorName
                            };
                            db.Enrollments.Add(enrollment);
                            await db.SaveChangesAsync(cancellationToken);
                        }

                        var session = new EnrollmentSession
                        {
                            KeyYear = keyYear,
                            KeyMon = keyMon,
                            KeyNo = keyNo,
                            CourseId = course.CourseId,
                            StartDate = today,
                            Status = "Active",
                            Notes = string.IsNullOrWhiteSpace(sessionNotes) ? null : sessionNotes.Trim(),
                            CreatedByUserId = actorUserId,
                            CreatedByName = actorName
                        };
                        db.EnrollmentSessions.Add(session);
                        await db.SaveChangesAsync(cancellationToken);

                        string cleanMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "Cash" : paymentMethod.Trim();

                        if (netAdmissionFee > 0 || admissionFeePaid > 0)
                        {
                            var admissionLedger = new StudentFeeLedger
                            {
                                SessionId = session.SessionId,
                                FeeMonth = today.Month,
                                FeeYear = today.Year,
                                TotalAmount = netAdmissionFee,
                                DiscountAmount = admissionDiscount,
                                StudentFullName = student.StudentName,
                                CourseFullName = course.CourseName,
                                Head = "Admission Fee",
                                CreatedAt = now,
                                CreatedByUserId = actorUserId,
                                CreatedByName = actorName
                            };
                            db.StudentFeeLedgers.Add(admissionLedger);
                            await db.SaveChangesAsync(cancellationToken);

                            if (admissionFeePaid > 0)
                            {
                                db.FeeTransactions.Add(new FeeTransaction
                                {
                                    LedgerId = admissionLedger.FeeLedgerId,
                                    AmountPaid = admissionFeePaid,
                                    PaymentDate = now,
                                    PaymentMethod = cleanMethod,
                                    Remarks = string.IsNullOrWhiteSpace(paymentRemarks)
                                        ? "Course Admission Fee"
                                        : paymentRemarks.Trim(),
                                    ReceivedByUserId = actorUserId,
                                    ReceivedByName = actorName
                                });
                            }
                        }

                        await db.SaveChangesAsync(cancellationToken);
                        await transaction.CommitAsync(cancellationToken);

                        _logger.LogInformation("Student {StudentId} enrolled in {CourseId} (Session {SessionId}) by {Actor}.",
                            formattedId, course.CourseId, session.SessionId, actorName);

                        executionResult = ServiceResult<EnrollmentSession>.Ok(session, $"Student enrolled in '{course.CourseName}' successfully.");
                    }
                    catch
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        db.ChangeTracker.Clear();
                        throw;
                    }
                });

                return executionResult!;
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Database error enrolling student {Year}-{Mon}-{No} in {CourseId}.", keyYear, keyMon, keyNo, cleanCourseId);
                return ServiceResult<EnrollmentSession>.Fail($"Database error: {dbEx.InnerException?.Message ?? dbEx.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error enrolling student {Year}-{Mon}-{No} in {CourseId}.", keyYear, keyMon, keyNo, cleanCourseId);
                return ServiceResult<EnrollmentSession>.Fail($"Failed to enroll student: {ex.Message}");
            }
        }

        public Task<ServiceResult<EnrollmentSession>> EnrollStudentByFormattedIdAsync(
            string formattedStudentId,
            string courseId,
            decimal admissionFeePaid = 0,
            decimal admissionDiscount = 0,
            string paymentMethod = "Cash",
            string? paymentRemarks = null,
            string? sessionNotes = null,
            CancellationToken cancellationToken = default)
        {
            if (!StudentIdHelper.TryParseStudentId(formattedStudentId, out int year, out int mon, out int no))
                return Task.FromResult(ServiceResult<EnrollmentSession>.Fail("Invalid Student ID format. Expected format: STU-YYYY-MMNN."));

            return EnrollStudentInCourseAsync(
                year, mon, no, courseId,
                admissionFeePaid, admissionDiscount,
                paymentMethod, paymentRemarks, sessionNotes,
                cancellationToken);
        }

        public async Task<ServiceResult<EnrollmentSession>> CloseSessionAsync(
            int sessionId,
            string closingStatus = "Left",
            string? leavingReason = null,
            string? certNo = null,
            string? notes = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(closingStatus))
                return ServiceResult<EnrollmentSession>.Fail("Closing status (e.g. Left or Completed) is required.");

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var session = await db.EnrollmentSessions
                    .Include(s => s.Enrollment)
                    .FirstOrDefaultAsync(s => s.SessionId == sessionId, cancellationToken);

                if (session is null)
                    return ServiceResult<EnrollmentSession>.Fail("Enrollment session not found.");

                if (!string.Equals(session.Status, "Active", StringComparison.OrdinalIgnoreCase))
                    return ServiceResult<EnrollmentSession>.Fail($"Session is already closed with status '{session.Status}'.");

                var (actorUserId, actorName, _) = await GetCurrentActorAsync(db, cancellationToken);
                var today = DateOnly.FromDateTime(DateTime.Now);

                session.Status = closingStatus.Trim();
                session.EndDate = today;
                session.LeavingReason = string.IsNullOrWhiteSpace(leavingReason) ? null : leavingReason.Trim();
                session.ClosedByUserId = actorUserId;
                session.ClosedByName = actorName;

                if (!string.IsNullOrWhiteSpace(notes))
                    session.Notes = notes.Trim();

                if (!string.IsNullOrWhiteSpace(certNo) && session.Enrollment is not null)
                    session.Enrollment.CertNo = certNo.Trim();

                bool hasOtherActiveSessions = await db.EnrollmentSessions
                    .AsNoTracking()
                    .AnyAsync(s =>
                        s.KeyYear == session.KeyYear &&
                        s.KeyMon == session.KeyMon &&
                        s.KeyNo == session.KeyNo &&
                        s.SessionId != session.SessionId &&
                        s.Status == "Active",
                        cancellationToken);

                if (!hasOtherActiveSessions)
                {
                    var student = await db.Students
                        .FirstOrDefaultAsync(s => s.KeyYear == session.KeyYear && s.KeyMon == session.KeyMon && s.KeyNo == session.KeyNo, cancellationToken);

                    if (student is not null && string.Equals(student.Status, "Active", StringComparison.OrdinalIgnoreCase))
                    {
                        student.Status = "Inactive";
                        student.UpdatedDate = today;
                        student.UpdatedByUserId = actorUserId;
                        student.UpdatedByName = actorName;
                    }
                }

                await db.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Session {SessionId} closed with status '{Status}' by {Actor}.", sessionId, session.Status, actorName);
                return ServiceResult<EnrollmentSession>.Ok(session, $"Session marked as '{session.Status}' successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error closing session {SessionId}.", sessionId);
                return ServiceResult<EnrollmentSession>.Fail($"Failed to close session: {ex.Message}");
            }
        }

        public async Task<ServiceResult<EnrollmentSession>> ReopenSessionAsync(
            int sessionId,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var (actorUserId, actorName, isAdmin) = await GetCurrentActorAsync(db, cancellationToken);
                if (!isAdmin)
                    return ServiceResult<EnrollmentSession>.Fail("Only Admin can re-open a closed session.");

                var session = await db.EnrollmentSessions
                    .FirstOrDefaultAsync(s => s.SessionId == sessionId, cancellationToken);

                if (session is null)
                    return ServiceResult<EnrollmentSession>.Fail("Enrollment session not found.");

                if (string.Equals(session.Status, "Active", StringComparison.OrdinalIgnoreCase))
                    return ServiceResult<EnrollmentSession>.Fail("This session is already Active.");

                // Make sure no other active session exists for the same student & course
                bool hasOtherActiveForSameCourse = await db.EnrollmentSessions
                    .AsNoTracking()
                    .AnyAsync(s =>
                        s.KeyYear == session.KeyYear &&
                        s.KeyMon == session.KeyMon &&
                        s.KeyNo == session.KeyNo &&
                        s.CourseId == session.CourseId &&
                        s.SessionId != session.SessionId &&
                        s.Status == "Active",
                        cancellationToken);

                if (hasOtherActiveForSameCourse)
                    return ServiceResult<EnrollmentSession>.Fail("Another active session already exists for this course.");

                var oldStatus = session.Status ?? "Closed";
                var today = DateOnly.FromDateTime(DateTime.Now);

                session.Status = "Active";
                session.EndDate = null;
                session.ClosedByUserId = null;
                session.ClosedByName = null;
                session.LeavingReason = null;
                session.UpdatedByUserId = actorUserId;

                string auditEntry = $"[Re-opened by {actorName} on {today:dd MMM yyyy} from '{oldStatus}'" +
                                    (string.IsNullOrWhiteSpace(reason) ? "]" : $": {reason.Trim()}]");
                session.Notes = string.IsNullOrWhiteSpace(session.Notes)
                    ? auditEntry
                    : $"{session.Notes} | {auditEntry}";

                // Reactivate student if currently Inactive
                var student = await db.Students
                    .FirstOrDefaultAsync(s => s.KeyYear == session.KeyYear && s.KeyMon == session.KeyMon && s.KeyNo == session.KeyNo, cancellationToken);

                if (student is not null && !string.Equals(student.Status, "Active", StringComparison.OrdinalIgnoreCase))
                {
                    student.Status = "Active";
                    student.UpdatedDate = today;
                    student.UpdatedByUserId = actorUserId;
                    student.UpdatedByName = actorName;
                }

                await db.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Session {SessionId} re-opened from '{OldStatus}' by Admin {Actor}.", sessionId, oldStatus, actorName);
                return ServiceResult<EnrollmentSession>.Ok(session, "Session re-opened and set to Active successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error re-opening session {SessionId}.", sessionId);
                return ServiceResult<EnrollmentSession>.Fail($"Failed to re-open session: {ex.Message}");
            }
        }

        public async Task<ServiceResult<EnrollmentSession>> UpdateSessionStatusAsync(
            int sessionId,
            string newStatus,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(newStatus))
                return ServiceResult<EnrollmentSession>.Fail("New status is required.");

            string cleanStatus = newStatus.Trim();

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var (actorUserId, actorName, isAdmin) = await GetCurrentActorAsync(db, cancellationToken);
                if (!isAdmin)
                    return ServiceResult<EnrollmentSession>.Fail("Only Admin can change a closed session's status.");

                var session = await db.EnrollmentSessions
                    .FirstOrDefaultAsync(s => s.SessionId == sessionId, cancellationToken);

                if (session is null)
                    return ServiceResult<EnrollmentSession>.Fail("Enrollment session not found.");

                if (string.Equals(cleanStatus, "Active", StringComparison.OrdinalIgnoreCase))
                {
                    return await ReopenSessionAsync(sessionId, reason, cancellationToken);
                }

                var oldStatus = session.Status ?? "Unknown";
                var today = DateOnly.FromDateTime(DateTime.Now);

                session.Status = cleanStatus;
                session.EndDate ??= today;
                session.LeavingReason = string.IsNullOrWhiteSpace(reason) ? session.LeavingReason : reason.Trim();
                session.ClosedByUserId = actorUserId;
                session.ClosedByName = actorName;
                session.UpdatedByUserId = actorUserId;

                string auditEntry = $"[Status changed by {actorName} on {today:dd MMM yyyy}: '{oldStatus}' -> '{cleanStatus}'" +
                                    (string.IsNullOrWhiteSpace(reason) ? "]" : $" ({reason.Trim()})]");
                session.Notes = string.IsNullOrWhiteSpace(session.Notes)
                    ? auditEntry
                    : $"{session.Notes} | {auditEntry}";

                // Sync Student Active/Inactive status
                bool hasAnyActiveSession = await db.EnrollmentSessions
                    .AsNoTracking()
                    .AnyAsync(s =>
                        s.KeyYear == session.KeyYear &&
                        s.KeyMon == session.KeyMon &&
                        s.KeyNo == session.KeyNo &&
                        s.SessionId != session.SessionId &&
                        s.Status == "Active",
                        cancellationToken);

                var student = await db.Students
                    .FirstOrDefaultAsync(s => s.KeyYear == session.KeyYear && s.KeyMon == session.KeyMon && s.KeyNo == session.KeyNo, cancellationToken);

                if (student is not null)
                {
                    student.Status = hasAnyActiveSession ? "Active" : "Inactive";
                    student.UpdatedDate = today;
                    student.UpdatedByUserId = actorUserId;
                    student.UpdatedByName = actorName;
                }

                await db.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Session {SessionId} status changed '{OldStatus}' -> '{NewStatus}' by Admin {Actor}.",
                    sessionId, oldStatus, cleanStatus, actorName);
                return ServiceResult<EnrollmentSession>.Ok(session, $"Session status updated to '{cleanStatus}' successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating status for session {SessionId}.", sessionId);
                return ServiceResult<EnrollmentSession>.Fail($"Failed to update session status: {ex.Message}");
            }
        }

        public async Task<ServiceResult<Enrollment>> UpdateEnrollmentMetaAsync(
            int keyYear,
            int keyMon,
            int keyNo,
            string courseId,
            string? certNo,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var enrollment = await db.Enrollments
                    .FirstOrDefaultAsync(e =>
                        e.KeyYear == keyYear &&
                        e.KeyMon == keyMon &&
                        e.KeyNo == keyNo &&
                        e.CourseId == courseId.Trim(),
                        cancellationToken);

                if (enrollment is null)
                    return ServiceResult<Enrollment>.Fail("Enrollment record not found.");

                enrollment.CertNo = string.IsNullOrWhiteSpace(certNo) ? null : certNo.Trim();
                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Enrollment>.Ok(enrollment, "Certificate number updated successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating enrollment metadata for {Year}-{Mon}-{No} ({CourseId}).", keyYear, keyMon, keyNo, courseId);
                return ServiceResult<Enrollment>.Fail($"Failed to update enrollment: {ex.Message}");
            }
        }

        public async Task<ServiceResult<Enrollment>> UpdateEnrollmentMetaCourseAsync(
            int keyYear,
            int keyMon,
            int keyNo,
            string courseId,
            string updatedCourseId,
            bool updateLedgerCourseNames = true,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(courseId) || string.IsNullOrWhiteSpace(updatedCourseId))
                return ServiceResult<Enrollment>.Fail("Old and new Course IDs are required.");

            string oldCourseId = courseId.Trim();
            string newCourseId = updatedCourseId.Trim();

            if (string.Equals(oldCourseId, newCourseId, StringComparison.OrdinalIgnoreCase))
                return ServiceResult<Enrollment>.Fail("The new course is the same as the current course.");

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var targetCourse = await db.Courses
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.CourseId == newCourseId, cancellationToken);

                if (targetCourse is null)
                    return ServiceResult<Enrollment>.Fail($"Target course '{newCourseId}' does not exist.");

                if (!string.Equals(targetCourse.Status, "Active", StringComparison.OrdinalIgnoreCase))
                    return ServiceResult<Enrollment>.Fail($"Target course '{targetCourse.CourseName}' is not active.");

                bool alreadyEnrolled = await db.Enrollments
                    .AsNoTracking()
                    .AnyAsync(e =>
                        e.KeyYear == keyYear &&
                        e.KeyMon == keyMon &&
                        e.KeyNo == keyNo &&
                        e.CourseId == targetCourse.CourseId,
                        cancellationToken);

                if (alreadyEnrolled)
                    return ServiceResult<Enrollment>.Fail($"Student is already enrolled in '{targetCourse.CourseName}' ({targetCourse.CourseId}).");

                var existingEnrollment = await db.Enrollments
                    .Include(en => en.EnrollmentSessions)
                        .ThenInclude(es => es.StudentFeeLedger)
                    .FirstOrDefaultAsync(e =>
                        e.KeyYear == keyYear &&
                        e.KeyMon == keyMon &&
                        e.KeyNo == keyNo &&
                        e.CourseId == oldCourseId,
                        cancellationToken);

                if (existingEnrollment is null)
                    return ServiceResult<Enrollment>.Fail("Current enrollment record not found.");

                var (actorUserId, actorName, _) = await GetCurrentActorAsync(db, cancellationToken);

                var strategy = db.Database.CreateExecutionStrategy();
                Enrollment? newEnrollment = null;

                await strategy.ExecuteAsync(async () =>
                {
                    await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                    try
                    {
                        newEnrollment = new Enrollment
                        {
                            KeyYear = existingEnrollment.KeyYear,
                            KeyMon = existingEnrollment.KeyMon,
                            KeyNo = existingEnrollment.KeyNo,
                            CourseId = targetCourse.CourseId,
                            CompCode = existingEnrollment.CompCode,
                            EntryDate = existingEnrollment.EntryDate,
                            CertNo = existingEnrollment.CertNo,
                            CreatedByUserId = existingEnrollment.CreatedByUserId,
                            CreatedByName = existingEnrollment.CreatedByName,
                            UpdatedByUserId = actorUserId
                        };

                        db.Enrollments.Add(newEnrollment);
                        await db.SaveChangesAsync(cancellationToken);

                        foreach (var session in existingEnrollment.EnrollmentSessions)
                        {
                            session.CourseId = targetCourse.CourseId;
                            session.UpdatedByUserId = actorUserId;

                            if (updateLedgerCourseNames && session.StudentFeeLedger != null)
                            {
                                foreach (var ledger in session.StudentFeeLedger)
                                {
                                    ledger.CourseFullName = targetCourse.CourseName;
                                }
                            }
                        }

                        await db.SaveChangesAsync(cancellationToken);

                        db.Enrollments.Remove(existingEnrollment);
                        await db.SaveChangesAsync(cancellationToken);

                        await transaction.CommitAsync(cancellationToken);
                    }
                    catch
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        db.ChangeTracker.Clear();
                        throw;
                    }
                });

                _logger.LogInformation(
                    "Student {Year}-{Mon}-{No} course switched from {OldCourse} to {NewCourse} by {Actor}.",
                    keyYear, keyMon, keyNo, oldCourseId, targetCourse.CourseId, actorName);

                return ServiceResult<Enrollment>.Ok(
                    newEnrollment!,
                    $"Course successfully changed to '{targetCourse.CourseName}' ({targetCourse.CourseId}).");
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Database error changing course for {Year}-{Mon}-{No} from {Old} to {New}.",
                    keyYear, keyMon, keyNo, courseId, updatedCourseId);
                return ServiceResult<Enrollment>.Fail($"Database constraint error: {dbEx.InnerException?.Message ?? dbEx.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error changing course for {Year}-{Mon}-{No} from {Old} to {New}.",
                    keyYear, keyMon, keyNo, courseId, updatedCourseId);
                return ServiceResult<Enrollment>.Fail($"Failed to change enrollment course: {ex.Message}");
            }
        }

        public async Task<ServiceResult<List<Enrollment>>> GetEnrollmentsByStudentAsync(
            int keyYear,
            int keyMon,
            int keyNo,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var enrollments = await db.Enrollments
                    .AsNoTracking()
                    .AsSplitQuery()
                    .Include(e => e.Course)
                    .Include(e => e.EnrollmentSessions)
                        .ThenInclude(es => es.StudentFeeLedger!)
                            .ThenInclude(fl => fl.FeeTransactions)
                    .Where(e => e.KeyYear == keyYear && e.KeyMon == keyMon && e.KeyNo == keyNo)
                    .OrderByDescending(e => e.EntryDate)
                    .ToListAsync(cancellationToken);

                return ServiceResult<List<Enrollment>>.Ok(enrollments);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching enrollments for student {Year}-{Mon}-{No}.", keyYear, keyMon, keyNo);
                return ServiceResult<List<Enrollment>>.Fail($"Failed to load enrollments: {ex.Message}");
            }
        }

        public async Task<ServiceResult<EnrollmentSession>> GetSessionByIdAsync(
            int sessionId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var session = await db.EnrollmentSessions
                    .AsNoTracking()
                    .AsSplitQuery()
                    .Include(es => es.Enrollment)
                        .ThenInclude(e => e.Student)
                    .Include(es => es.Enrollment)
                        .ThenInclude(e => e.Course)
                    .Include(es => es.StudentFeeLedger!)
                        .ThenInclude(fl => fl.FeeTransactions)
                    .FirstOrDefaultAsync(es => es.SessionId == sessionId, cancellationToken);

                if (session is null)
                    return ServiceResult<EnrollmentSession>.Fail("Enrollment session not found.");

                return ServiceResult<EnrollmentSession>.Ok(session);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching session {SessionId}.", sessionId);
                return ServiceResult<EnrollmentSession>.Fail($"Failed to fetch session details: {ex.Message}");
            }
        }
        public async Task<ServiceResult<bool>> DeleteSessionAsync(int sessionId)
        {
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync();

                var session = await db.EnrollmentSessions
                    .Include(s => s.StudentFeeLedger)
                    .FirstOrDefaultAsync(s => s.SessionId == sessionId);

                if (session is null)
                    return ServiceResult<bool>.Fail("Session not found.");

                int ledgerCount = session.StudentFeeLedger?.Count ?? 0;
                if (ledgerCount > 0)
                {
                    return ServiceResult<bool>.Fail(
                        $"This session currently has {ledgerCount} fee ledger(s) attached. Please manually delete them from the Fee Ledger section first, then return here to delete the session.");
                }

                // Check if this is the ONLY remaining session for this course enrollment
                int otherSessionsInSameCourse = await db.EnrollmentSessions
                    .CountAsync(s =>
                        s.SessionId != session.SessionId &&
                        s.KeyYear == session.KeyYear &&
                        s.KeyMon == session.KeyMon &&
                        s.KeyNo == session.KeyNo &&
                        s.CourseId == session.CourseId);

                bool deletedEnrollmentToo = false;
                bool markedStudentInactive = false;

                db.EnrollmentSessions.Remove(session);

                if (otherSessionsInSameCourse == 0)
                {
                    var enrollment = await db.Enrollments.FirstOrDefaultAsync(e =>
                        e.KeyYear == session.KeyYear &&
                        e.KeyMon == session.KeyMon &&
                        e.KeyNo == session.KeyNo &&
                        e.CourseId == session.CourseId);

                    if (enrollment is not null)
                    {
                        db.Enrollments.Remove(enrollment);
                        deletedEnrollmentToo = true;
                    }
                }

                // Check if the student has ANY other active session left across ALL courses
                bool hasAnyOtherActiveSession = await db.EnrollmentSessions
                    .AnyAsync(s =>
                        s.SessionId != session.SessionId &&
                        s.KeyYear == session.KeyYear &&
                        s.KeyMon == session.KeyMon &&
                        s.KeyNo == session.KeyNo &&
                        s.Status == "Active");

                if (!hasAnyOtherActiveSession)
                {
                    var student = await db.Students.FirstOrDefaultAsync(s =>
                        s.KeyYear == session.KeyYear &&
                        s.KeyMon == session.KeyMon &&
                        s.KeyNo == session.KeyNo);

                    if (student is not null && !string.Equals(student.Status, "Inactive", StringComparison.OrdinalIgnoreCase))
                    {
                        student.Status = "Inactive";
                        markedStudentInactive = true;
                    }
                }

                await db.SaveChangesAsync();

                string message = (deletedEnrollmentToo, markedStudentInactive) switch
                {
                    (true, true) => "Last session and course enrollment were deleted. Student has been marked as Inactive.",
                    (true, false) => "Last session and its course enrollment were permanently deleted.",
                    (false, true) => "Session deleted. No active sessions remain, so student has been marked as Inactive.",
                    _ => "Session permanently deleted."
                };

                return ServiceResult<bool>.Ok(true, message);
            }
            catch (Exception ex)
            {
                return ServiceResult<bool>.Fail($"Error deleting session: {ex.Message}");
            }
        }
    }
}
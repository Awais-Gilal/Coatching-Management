using System.Security.Claims;
using System.Text.RegularExpressions;
using CoatchingManagement.Data;
using CoatchingManagement.Models;
using CoatchingManagement.Services.Helpers;
using CoatchingManagement.Services.Results;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

namespace CoatchingManagement.Services
{
    public class StudentService : IStudentService
    {
        private readonly IDbContextFactory<AppDbContext> _dbFactory;
        private readonly IFileService _fileService;
        private readonly AuthenticationStateProvider _authStateProvider;
        private readonly ILogger<StudentService> _logger;

        public StudentService(
            IDbContextFactory<AppDbContext> dbFactory,
            IFileService fileService,
            AuthenticationStateProvider authStateProvider,
            ILogger<StudentService> logger)
        {
            _dbFactory = dbFactory;
            _fileService = fileService;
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

        public async Task<ServiceResult<Student>> AddStudentAsync(
            Student student,
            string courseId,
            decimal admissionFeePaid = 0,
            decimal admissionDiscount = 0,
            string paymentMethod = "Cash",
            string? paymentRemarks = null,
            Stream? imageStream = null,
            string? imageFileName = null,
            CancellationToken cancellationToken = default)
        {
            // Input & Entity Validation
            var validation = ValidateStudentData(student);

            if (string.IsNullOrWhiteSpace(courseId))
                validation.AddError(nameof(courseId), "Initial course selection is required.");

            if (admissionFeePaid < 0)
                validation.AddError(nameof(admissionFeePaid), "Admission fee paid cannot be negative.");

            if (admissionDiscount < 0)
                validation.AddError(nameof(admissionDiscount), "Admission discount cannot be negative.");

            if (admissionFeePaid > 0 && string.IsNullOrWhiteSpace(paymentMethod))
                validation.AddError(nameof(paymentMethod), "Payment method is required when fee is paid.");

            if (!validation.Success)
            {
                validation.Message = "Please fix the validation errors before submitting.";
                return validation;
            }

            string cleanCourseId = courseId.Trim();
            string? savedImagePath = null;

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                // 2. Business Rules & Database Pre-Checks
                var course = await db.Courses
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.CourseId == cleanCourseId, cancellationToken);

                if (course == null)
                    return ServiceResult<Student>.Fail($"Selected course '{cleanCourseId}' does not exist.");

                if (!string.Equals(course.Status, "Active", StringComparison.OrdinalIgnoreCase))
                    return ServiceResult<Student>.Fail($"Course '{course.CourseName}' is not active for new admissions.");

                if (admissionDiscount > course.AdmissionFee)
                {
                    var res = new ServiceResult<Student> { Message = "Invalid discount amount." };
                    res.AddError(nameof(admissionDiscount), $"Discount ({admissionDiscount:N0}) cannot exceed course admission fee ({course.AdmissionFee:N0}).");
                    return res;
                }

                decimal netAdmissionFee = course.AdmissionFee - admissionDiscount;

                if (admissionFeePaid > netAdmissionFee)
                {
                    var res = new ServiceResult<Student> { Message = "Overpayment is not allowed." };
                    res.AddError(nameof(admissionFeePaid), $"Paid amount ({admissionFeePaid:N0}) exceeds payable admission fee ({netAdmissionFee:N0}).");
                    return res;
                }

                // Prevent Duplicate Form-B Registration (if provided)
                if (!string.IsNullOrWhiteSpace(student.FormB))
                {
                    string cleanFormB = student.FormB.Trim();
                    bool formBExists = await db.Students
                        .AsNoTracking()
                        .AnyAsync(s => s.FormB == cleanFormB, cancellationToken);

                    if (formBExists)
                    {
                        var dupResult = new ServiceResult<Student> { Message = "Duplicate student record detected." };
                        dupResult.AddError(nameof(student.FormB), $"A student with Form-B '{cleanFormB}' is already registered.");
                        return dupResult;
                    }
                }

                // 3. Save Profile Picture Stream (if provided)
                if (imageStream != null && !string.IsNullOrWhiteSpace(imageFileName))
                {
                    var fileResult = await _fileService.SaveImageAsync(imageStream, imageFileName, "students", cancellationToken);
                    if (!fileResult.Success)
                        return ServiceResult<Student>.Fail(fileResult.Message);

                    savedImagePath = fileResult.Data;
                }

                var (actorUserId, actorName) = await GetCurrentActorAsync(db, cancellationToken);

                // 4. Execute Transactional Persistence
                var strategy = db.Database.CreateExecutionStrategy();
                ServiceResult<Student>? executionResult = null;

                await strategy.ExecuteAsync(async () =>
                {
                    await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                    try
                    {
                        var now = DateTime.Now;
                        var today = DateOnly.FromDateTime(now);

                        int keyYear = now.Year;
                        int keyMon = now.Month;

                        int maxKeyNo = await db.Students
                            .Where(s => s.KeyYear == keyYear && s.KeyMon == keyMon)
                            .MaxAsync(s => (int?)s.KeyNo, cancellationToken) ?? 0;

                        int nextKeyNo = maxKeyNo + 1;
                        if (nextKeyNo > 99)
                        {
                            throw new InvalidOperationException($"Monthly student sequence limit (99) reached for {keyYear}-{keyMon:D2}.");
                        }

                        string formattedId = StudentIdHelper.FormatStudentId(keyYear, keyMon, nextKeyNo);

                        // A. Normalize & Insert Student
                        student.KeyYear = keyYear;
                        student.KeyMon = keyMon;
                        student.KeyNo = nextKeyNo;
                        student.StudentName = student.StudentName.Trim();
                        student.Gender = student.Gender.Trim();
                        student.Caste = student.Caste.Trim();
                        student.FormB = string.IsNullOrWhiteSpace(student.FormB) ? null : student.FormB.Trim();
                        student.DOB = student.DOB;
                        student.Email = string.IsNullOrWhiteSpace(student.Email) ? null : student.Email.Trim();
                        student.Contact = student.Contact?.Trim() ?? string.Empty;
                        student.FatherName = student.FatherName?.Trim() ?? string.Empty;
                        student.FatherCNIC = string.IsNullOrWhiteSpace(student.FatherCNIC) ? null : student.FatherCNIC.Trim();
                        student.FatherContact = string.IsNullOrWhiteSpace(student.FatherContact) ? null : student.FatherContact.Trim();
                        student.Religion = string.IsNullOrWhiteSpace(student.Religion) ? "Islam" : student.Religion.Trim();
                        student.Profession = string.IsNullOrWhiteSpace(student.Profession) ? null : student.Profession.Trim();
                        student.Address = string.IsNullOrWhiteSpace(student.Address) ? null : student.Address.Trim();
                        student.ProfilePicture = savedImagePath;
                        student.Status = string.IsNullOrWhiteSpace(student.Status) ? "Active" : student.Status.Trim();
                        student.EntryDate = now;
                        student.UpdatedDate = today;
                        student.CreatedByUserId = actorUserId;
                        student.CreatedByName = actorName;

                        db.Students.Add(student);
                        await db.SaveChangesAsync(cancellationToken);

                        // B. Insert Initial Enrollment
                        var enrollment = new Enrollment
                        {
                            KeyYear = keyYear,
                            KeyMon = keyMon,
                            KeyNo = nextKeyNo,
                            CourseId = course.CourseId,
                            CompCode = formattedId,
                            EntryDate = today,
                            CreatedByUserId = actorUserId,
                            CreatedByName = actorName
                        };
                        db.Enrollments.Add(enrollment);
                        await db.SaveChangesAsync(cancellationToken);

                        // C. Insert Initial Enrollment Session
                        var session = new EnrollmentSession
                        {
                            KeyYear = keyYear,
                            KeyMon = keyMon,
                            KeyNo = nextKeyNo,
                            CourseId = course.CourseId,
                            StartDate = today,
                            Status = "Active",
                            CreatedByUserId = actorUserId,
                            CreatedByName = actorName
                        };
                        db.EnrollmentSessions.Add(session);
                        await db.SaveChangesAsync(cancellationToken);

                        string cleanMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "Cash" : paymentMethod.Trim();

                        // D. Single Admission Fee Ledger (First month's monthly fee is silently included in Admission Fee)
                        if (netAdmissionFee > 0 || admissionFeePaid > 0)
                        {
                            var admissionLedger = new StudentFeeLedger
                            {
                                SessionId = session.SessionId,
                                FeeMonth = keyMon,
                                FeeYear = keyYear,
                                TotalAmount = netAdmissionFee,
                                DiscountAmount = admissionDiscount,
                                StudentFullName = student.StudentName,
                                CourseFullName = course.CourseName,
                                Head = "Admission Fee",
                                CreatedAt = today,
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
                                        ? "Initial Admission Fee"
                                        : paymentRemarks.Trim(),
                                    ReceivedByUserId = actorUserId,
                                    ReceivedByName = actorName
                                });
                            }
                        }

                        await db.SaveChangesAsync(cancellationToken);
                        await transaction.CommitAsync(cancellationToken);

                        _logger.LogInformation("Student {StudentId} ({StudentName}) registered by {Actor} and enrolled in {CourseId}.",
                            formattedId, student.StudentName, actorName, course.CourseId);

                        executionResult = ServiceResult<Student>.Ok(student, $"Student registered successfully with ID: {formattedId}");
                    }
                    catch
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        db.ChangeTracker.Clear();

                        if (!string.IsNullOrEmpty(savedImagePath))
                        {
                            _fileService.DeleteFile(savedImagePath);
                            savedImagePath = null;
                        }

                        throw;
                    }
                });

                return executionResult!;
            }
            catch (DbUpdateException dbEx)
            {
                if (!string.IsNullOrEmpty(savedImagePath))
                    _fileService.DeleteFile(savedImagePath);

                _logger.LogError(dbEx, "Database update error while adding student {StudentName}.", student.StudentName);
                return ServiceResult<Student>.Fail($"Database constraint error: {dbEx.InnerException?.Message ?? dbEx.Message}");
            }
            catch (InvalidOperationException opEx)
            {
                if (!string.IsNullOrEmpty(savedImagePath))
                    _fileService.DeleteFile(savedImagePath);

                _logger.LogWarning(opEx, "Business rule violation while adding student {StudentName}.", student.StudentName);
                return ServiceResult<Student>.Fail(opEx.Message);
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrEmpty(savedImagePath))
                    _fileService.DeleteFile(savedImagePath);

                _logger.LogError(ex, "Unexpected error while adding student {StudentName}.", student.StudentName);
                return ServiceResult<Student>.Fail($"An unexpected error occurred: {ex.Message}");
            }
        }

        public async Task<ServiceResult<Student>> UpdateStudentAsync(
            Student student,
            Stream? newImageStream = null,
            string? newImageFileName = null,
            bool removeExistingImage = false,
            CancellationToken cancellationToken = default)
        {
            var validation = ValidateStudentData(student);
            if (!validation.Success)
            {
                validation.Message = "Please fix the validation errors before updating.";
                return validation;
            }

            string? newImagePath = null;

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var existing = await db.Students
                    .FirstOrDefaultAsync(s => s.KeyYear == student.KeyYear && s.KeyMon == student.KeyMon && s.KeyNo == student.KeyNo, cancellationToken);

                if (existing == null)
                    return ServiceResult<Student>.Fail("Student record not found.");

                if (!string.IsNullOrWhiteSpace(student.FormB))
                {
                    string cleanFormB = student.FormB.Trim();
                    bool duplicateFormB = await db.Students
                        .AsNoTracking()
                        .AnyAsync(s => s.FormB == cleanFormB &&
                                      !(s.KeyYear == student.KeyYear && s.KeyMon == student.KeyMon && s.KeyNo == student.KeyNo),
                                  cancellationToken);

                    if (duplicateFormB)
                    {
                        var dupResult = new ServiceResult<Student> { Message = "Duplicate Form-B number." };
                        dupResult.AddError(nameof(student.FormB), $"Form-B '{cleanFormB}' belongs to another student.");
                        return dupResult;
                    }
                }

                string? oldImagePath = existing.ProfilePicture;

                if (newImageStream != null && !string.IsNullOrWhiteSpace(newImageFileName))
                {
                    var uploadResult = await _fileService.SaveImageAsync(newImageStream, newImageFileName, "students", cancellationToken);
                    if (!uploadResult.Success)
                        return ServiceResult<Student>.Fail(uploadResult.Message);

                    newImagePath = uploadResult.Data;
                }

                var (actorUserId, actorName) = await GetCurrentActorAsync(db, cancellationToken);

                existing.StudentName = student.StudentName.Trim();
                existing.Gender = student.Gender.Trim();
                existing.Caste = student.Caste.Trim();
                existing.FormB = string.IsNullOrWhiteSpace(student.FormB) ? null : student.FormB.Trim();
                existing.DOB = student.DOB;
                existing.Religion = string.IsNullOrWhiteSpace(student.Religion) ? "Islam" : student.Religion.Trim();
                existing.Email = string.IsNullOrWhiteSpace(student.Email) ? null : student.Email.Trim();
                existing.Contact = student.Contact?.Trim() ?? string.Empty;
                existing.FatherName = student.FatherName?.Trim() ?? string.Empty;
                existing.FatherCNIC = string.IsNullOrWhiteSpace(student.FatherCNIC) ? null : student.FatherCNIC.Trim();
                existing.FatherContact = string.IsNullOrWhiteSpace(student.FatherContact) ? null : student.FatherContact.Trim();
                existing.Address = string.IsNullOrWhiteSpace(student.Address) ? null : student.Address.Trim();
                existing.Profession = string.IsNullOrWhiteSpace(student.Profession) ? null : student.Profession.Trim();
                existing.Status = string.IsNullOrWhiteSpace(student.Status) ? existing.Status : student.Status.Trim();
                existing.UpdatedDate = DateOnly.FromDateTime(DateTime.Now);
                existing.UpdatedByUserId = actorUserId;
                existing.UpdatedByName = actorName;

                if (newImagePath != null)
                    existing.ProfilePicture = newImagePath;
                else if (removeExistingImage)
                    existing.ProfilePicture = null;

                await db.SaveChangesAsync(cancellationToken);

                // Delete old file only after DB commit succeeds
                if ((newImagePath != null || removeExistingImage) &&
                    !string.IsNullOrEmpty(oldImagePath) &&
                    !string.Equals(oldImagePath, newImagePath, StringComparison.OrdinalIgnoreCase))
                {
                    _fileService.DeleteFile(oldImagePath);
                }

                _logger.LogInformation("Student {Year}-{Mon}-{No} updated by {Actor}.", existing.KeyYear, existing.KeyMon, existing.KeyNo, actorName);
                return ServiceResult<Student>.Ok(existing, "Student details updated successfully.");
            }
            catch (DbUpdateException dbEx)
            {
                if (!string.IsNullOrEmpty(newImagePath))
                    _fileService.DeleteFile(newImagePath);

                _logger.LogError(dbEx, "Database error updating student {Year}-{Mon}-{No}.", student.KeyYear, student.KeyMon, student.KeyNo);
                return ServiceResult<Student>.Fail($"Database error: {dbEx.InnerException?.Message ?? dbEx.Message}");
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrEmpty(newImagePath))
                    _fileService.DeleteFile(newImagePath);

                _logger.LogError(ex, "Unexpected error updating student {Year}-{Mon}-{No}.", student.KeyYear, student.KeyMon, student.KeyNo);
                return ServiceResult<Student>.Fail($"Failed to update student: {ex.Message}");
            }
        }

        public async Task<ServiceResult<bool>> DeleteStudentAsync(
            int keyYear,
            int keyMon,
            int keyNo,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var student = await db.Students
                    .FirstOrDefaultAsync(s => s.KeyYear == keyYear && s.KeyMon == keyMon && s.KeyNo == keyNo, cancellationToken);

                if (student == null)
                    return ServiceResult<bool>.Fail("Student record not found.");

                string? imagePath = student.ProfilePicture;

                db.Students.Remove(student);
                await db.SaveChangesAsync(cancellationToken);

                if (!string.IsNullOrEmpty(imagePath))
                    _fileService.DeleteFile(imagePath);

                _logger.LogInformation("Student {Year}-{Mon}-{No} deleted.", keyYear, keyMon, keyNo);
                return ServiceResult<bool>.Ok(true, "Student deleted successfully. Historical fee ledgers were preserved.");
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Database error deleting student {Year}-{Mon}-{No}.", keyYear, keyMon, keyNo);
                return ServiceResult<bool>.Fail($"Cannot delete student due to related records: {dbEx.InnerException?.Message ?? dbEx.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error deleting student {Year}-{Mon}-{No}.", keyYear, keyMon, keyNo);
                return ServiceResult<bool>.Fail($"Error deleting student: {ex.Message}");
            }
        }

        public Task<ServiceResult<bool>> DeleteStudentByFormattedIdAsync(
            string formattedStudentId,
            CancellationToken cancellationToken = default)
        {
            if (!StudentIdHelper.TryParseStudentId(formattedStudentId, out int year, out int mon, out int no))
                return Task.FromResult(ServiceResult<bool>.Fail("Invalid Student ID format. Expected format: STU-YYYY-MMNN."));

            return DeleteStudentAsync(year, mon, no, cancellationToken);
        }

        public async Task<ServiceResult<List<Student>>> GetAllStudentsAsync(
            string? statusFilter = null,
            string? searchTerm = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var query = db.Students
                    .AsNoTracking()
                    .AsSplitQuery()
                    .Include(s => s.Enrollments)
                        .ThenInclude(e => e.Course)
                    .Include(s => s.Enrollments)
                        .ThenInclude(e => e.EnrollmentSessions)
                            .ThenInclude(es => es.StudentFeeLedger!)
                                .ThenInclude(fl => fl.FeeTransactions)
                    .AsQueryable();

                if (!string.IsNullOrWhiteSpace(statusFilter) && !string.Equals(statusFilter, "All", StringComparison.OrdinalIgnoreCase))
                {
                    string status = statusFilter.Trim();
                    query = query.Where(s => s.Status == status);
                }

                if (!string.IsNullOrWhiteSpace(searchTerm))
                {
                    string term = searchTerm.Trim();
                    if (StudentIdHelper.TryParseStudentId(term.ToUpperInvariant(), out int y, out int m, out int n))
                    {
                        query = query.Where(s => s.KeyYear == y && s.KeyMon == m && s.KeyNo == n);
                    }
                    else
                    {
                        string lowerTerm = term.ToLower();
                        query = query.Where(s =>
                            s.StudentName.ToLower().Contains(lowerTerm) ||
                            (s.FatherName != null && s.FatherName.ToLower().Contains(lowerTerm)) ||
                            (s.Contact != null && s.Contact.Contains(term)) ||
                            (s.FormB != null && s.FormB.Contains(term)));
                    }
                }

                var list = await query
                    .OrderByDescending(s => s.KeyYear)
                    .ThenByDescending(s => s.KeyMon)
                    .ThenByDescending(s => s.KeyNo)
                    .ToListAsync(cancellationToken);

                return ServiceResult<List<Student>>.Ok(list);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving student list.");
                return ServiceResult<List<Student>>.Fail($"Failed to retrieve students: {ex.Message}");
            }
        }

        public async Task<ServiceResult<Student>> GetStudentByIdAsync(
            int keyYear,
            int keyMon,
            int keyNo,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

                var student = await db.Students
                    .AsNoTracking()
                    .AsSplitQuery()
                    .Include(s => s.Enrollments)
                        .ThenInclude(e => e.Course)
                    .Include(s => s.Enrollments)
                        .ThenInclude(e => e.EnrollmentSessions)
                            .ThenInclude(es => es.StudentFeeLedger!)
                                .ThenInclude(fl => fl.FeeTransactions)
                    .FirstOrDefaultAsync(s => s.KeyYear == keyYear && s.KeyMon == keyMon && s.KeyNo == keyNo, cancellationToken);

                if (student == null)
                    return ServiceResult<Student>.Fail("Student not found.");

                return ServiceResult<Student>.Ok(student);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching student {Year}-{Mon}-{No}.", keyYear, keyMon, keyNo);
                return ServiceResult<Student>.Fail($"Failed to fetch student details: {ex.Message}");
            }
        }

        public Task<ServiceResult<Student>> GetStudentByFormattedIdAsync(
            string formattedStudentId,
            CancellationToken cancellationToken = default)
        {
            if (!StudentIdHelper.TryParseStudentId(formattedStudentId, out int year, out int mon, out int no))
                return Task.FromResult(ServiceResult<Student>.Fail("Invalid Student ID format. Expected format: STU-YYYY-MMNN."));

            return GetStudentByIdAsync(year, mon, no, cancellationToken);
        }

        private static ServiceResult<Student> ValidateStudentData(Student student)
        {
            var result = new ServiceResult<Student>();

            if (student == null)
            {
                result.AddError(nameof(Student), "Student object cannot be null.");
                return result;
            }

            if (string.IsNullOrWhiteSpace(student.StudentName))
                result.AddError(nameof(student.StudentName), "Student name is required.");
            else if (student.StudentName.Trim().Length > MaxLengths.Name)
                result.AddError(nameof(student.StudentName), $"Student name cannot exceed {MaxLengths.Name} characters.");

            if (string.IsNullOrWhiteSpace(student.FatherName))
                result.AddError(nameof(student.FatherName), "Father name is required.");
            else if (student.FatherName.Trim().Length > MaxLengths.Name)
                result.AddError(nameof(student.FatherName), $"Father name cannot exceed {MaxLengths.Name} characters.");

            if (string.IsNullOrWhiteSpace(student.Gender))
                result.AddError(nameof(student.Gender), "Gender is required.");
            else if (student.Gender.Trim().Length > MaxLengths.Name)
                result.AddError(nameof(student.Gender), $"Gender cannot exceed {MaxLengths.Name} characters.");

            if (string.IsNullOrWhiteSpace(student.Caste))
                result.AddError(nameof(student.Caste), "Caste is required.");
            else if (student.Caste.Trim().Length > MaxLengths.Name)
                result.AddError(nameof(student.Caste), $"Caste cannot exceed {MaxLengths.Name} characters.");

            if (string.IsNullOrWhiteSpace(student.Contact))
                result.AddError(nameof(student.Contact), "Contact number is required.");
            else if (!Regex.IsMatch(student.Contact.Trim(), $@"^\d{{{MaxLengths.Contact}}}$"))
                result.AddError(nameof(student.Contact), $"Contact number must be exactly {MaxLengths.Contact} digits (e.g. 03001234567).");

            if (!string.IsNullOrWhiteSpace(student.FormB) && student.FormB.Trim().Length > MaxLengths.CNIC)
                result.AddError(nameof(student.FormB), $"Form-B / CNIC cannot exceed {MaxLengths.CNIC} characters.");

            if (!string.IsNullOrWhiteSpace(student.FatherCNIC) && student.FatherCNIC.Trim().Length > MaxLengths.CNIC)
                result.AddError(nameof(student.FatherCNIC), $"Father CNIC cannot exceed {MaxLengths.CNIC} characters.");

            if (!string.IsNullOrWhiteSpace(student.FatherContact) &&
                !Regex.IsMatch(student.FatherContact.Trim(), $@"^\d{{{MaxLengths.Contact}}}$"))
            {
                result.AddError(nameof(student.FatherContact), $"Father contact must be exactly {MaxLengths.Contact} digits (e.g. 03001234567).");
            }

            if (!string.IsNullOrWhiteSpace(student.Email))
            {
                var trimmedEmail = student.Email.Trim();
                if (trimmedEmail.Length > MaxLengths.Email)
                    result.AddError(nameof(student.Email), $"Email cannot exceed {MaxLengths.Email} characters.");
                else if (!Regex.IsMatch(trimmedEmail, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
                    result.AddError(nameof(student.Email), "Please enter a valid email address.");
            }

            if (!string.IsNullOrWhiteSpace(student.Religion) && student.Religion.Trim().Length > MaxLengths.Name)
                result.AddError(nameof(student.Religion), $"Religion cannot exceed {MaxLengths.Name} characters.");

            if (!string.IsNullOrWhiteSpace(student.Profession) && student.Profession.Trim().Length > MaxLengths.Profession)
                result.AddError(nameof(student.Profession), $"Profession cannot exceed {MaxLengths.Profession} characters.");

            return result;
        }
    }
}
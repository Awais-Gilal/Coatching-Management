//// CoatchingManagement/Services/Implementations/StudentService.cs
//using CoatchingManagement.Data; // Apne DbContext ka namespace check kar lein
//using CoatchingManagement.Models;
//using CoatchingManagement.Services.Helpers;
//using CoatchingManagement.Services.Results;
//using Microsoft.EntityFrameworkCore;
//using Microsoft.Extensions.Logging;

//namespace CoatchingManagement.Services
//{
//    public class StudentService : IStudentService
//    {
//        private readonly AppDbContext _context;
//        private readonly IFileService _fileService;
//        private readonly ILogger<StudentService> _logger;

//        public StudentService(AppDbContext context, IFileService fileService, ILogger<StudentService> logger)
//        {
//            _context = context;
//            _fileService = fileService;
//            _logger = logger;
//        }

//        public async Task<ServiceResult<Student>> AddStudentAsync(
//            Student student,
//            string courseId,
//            decimal admissionFeePaid = 0,
//            decimal monthlyFeePaid = 0,
//            string paymentMethod = "Cash",
//            string? paymentRemarks = null,
//            Stream? imageStream = null,
//            string? imageFileName = null,
//            CancellationToken cancellationToken = default)
//        {
//            // 1. Input & Entity Validation
//            var validation = ValidateStudentData(student);
//            if (string.IsNullOrWhiteSpace(courseId))
//                validation.AddError(nameof(courseId), "Initial course selection is required.");

//            if (admissionFeePaid < 0)
//                validation.AddError(nameof(admissionFeePaid), "Admission fee paid cannot be negative.");

//            if (monthlyFeePaid < 0)
//                validation.AddError(nameof(monthlyFeePaid), "Monthly fee paid cannot be negative.");

//            if ((admissionFeePaid > 0 || monthlyFeePaid > 0) && string.IsNullOrWhiteSpace(paymentMethod))
//                validation.AddError(nameof(paymentMethod), "Payment method is required when fee is paid.");

//            if (!validation.Success)
//            {
//                validation.Message = "Please fix the validation errors before submitting.";
//                return validation;
//            }

//            string cleanCourseId = courseId.Trim();

//            try
//            {
//                // 2. Business Rules & Database Pre-Checks
//                var course = await _context.Courses
//                    .AsNoTracking()
//                    .FirstOrDefaultAsync(c => c.CourseId == cleanCourseId, cancellationToken);

//                if (course == null)
//                    return ServiceResult<Student>.Fail($"Selected course '{cleanCourseId}' does not exist.");

//                if (!string.Equals(course.Status, "Active", StringComparison.OrdinalIgnoreCase))
//                    return ServiceResult<Student>.Fail($"Course '{course.CourseName}' is not active for new admissions.");

//                //if (admissionFeePaid > course.AdmissionFee)
//                //    return ServiceResult<Student>.Fail($"Admission fee paid ({admissionFeePaid:N2}) exceeds the course admission fee ({course.AdmissionFee:N2}).");

//                //if (monthlyFeePaid > course.MonthlyFee)
//                //    return ServiceResult<Student>.Fail($"Monthly fee paid ({monthlyFeePaid:N2}) exceeds the course monthly fee ({course.MonthlyFee:N2}).");

//                // Prevent Duplicate Form-B Registration (if provided)
//                if (!string.IsNullOrWhiteSpace(student.FormB))
//                {
//                    string cleanFormB = student.FormB.Trim();
//                    bool formBExists = await _context.Students
//                        .AsNoTracking()
//                        .AnyAsync(s => s.FormB == cleanFormB, cancellationToken);

//                    if (formBExists)
//                    {
//                        var dupResult = new ServiceResult<Student> { Message = "Duplicate student record detected." };
//                        dupResult.AddError(nameof(student.FormB), $"A student with Form-B '{cleanFormB}' is already registered.");
//                        return dupResult;
//                    }
//                }

//                // 3. Save Profile Picture (if provided)
//                string? savedImagePath = null;
//                if (imageStream != null && !string.IsNullOrWhiteSpace(imageFileName))
//                {
//                    var fileResult = await _fileService.SaveImageAsync(imageStream, imageFileName, "students", cancellationToken);
//                    if (!fileResult.Success)
//                        return ServiceResult<Student>.Fail(fileResult.Message);

//                    savedImagePath = fileResult.Data;
//                }

//                // 4. Execute Transactional Persistence with Execution Strategy
//                var strategy = _context.Database.CreateExecutionStrategy();
//                ServiceResult<Student>? executionResult = null;

//                await strategy.ExecuteAsync(async () =>
//                {
//                    await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
//                    try
//                    {
//                        var now = DateTime.Now;
//                        var today = DateOnly.FromDateTime(now);

//                        int keyYear = now.Year;
//                        int keyMon = now.Month;

//                        int maxKeyNo = await _context.Students
//                            .Where(s => s.KeyYear == keyYear && s.KeyMon == keyMon)
//                            .MaxAsync(s => (int?)s.KeyNo, cancellationToken) ?? 0;

//                        int nextKeyNo = maxKeyNo + 1;
//                        if (nextKeyNo > 99)
//                        {
//                            throw new InvalidOperationException($"Monthly student sequence limit (99) reached for {keyYear}-{keyMon:D2}.");
//                        }

//                        string formattedId = StudentIdHelper.FormatStudentId(keyYear, keyMon, nextKeyNo);

//                        // A. Normalize & Insert Student
//                        student.KeyYear = keyYear;
//                        student.KeyMon = keyMon;
//                        student.KeyNo = nextKeyNo;
//                        student.StudentName = student.StudentName.Trim();
//                        student.Gender = student.Gender.Trim();
//                        student.Caste = student.Caste.Trim();
//                        student.FormB = string.IsNullOrWhiteSpace(student.FormB) ? null : student.FormB.Trim();
//                        student.Email = string.IsNullOrWhiteSpace(student.Email) ? null : student.Email.Trim();
//                        student.Contact = student.Contact?.Trim() ?? string.Empty;
//                        student.FatherName = student.FatherName?.Trim() ?? string.Empty;
//                        student.FatherCNIC = string.IsNullOrWhiteSpace(student.FatherCNIC) ? null : student.FatherCNIC.Trim();
//                        student.FatherContact = string.IsNullOrWhiteSpace(student.FatherContact) ? null : student.FatherContact.Trim();
//                        student.Religion = string.IsNullOrWhiteSpace(student.Religion) ? "Islam" : student.Religion.Trim();
//                        student.Profession = string.IsNullOrWhiteSpace(student.Profession) ? null : student.Profession.Trim();
//                        student.Address = string.IsNullOrWhiteSpace(student.Address) ? null : student.Address.Trim();
//                        student.ProfilePicture = savedImagePath;
//                        student.Status = string.IsNullOrWhiteSpace(student.Status) ? "Active" : student.Status.Trim();
//                        student.EntryDate = now;
//                        student.UpdatedDate = today;

//                        _context.Students.Add(student);
//                        await _context.SaveChangesAsync(cancellationToken);

//                        // B. Insert Initial Enrollment
//                        var enrollment = new Enrollment
//                        {
//                            KeyYear = keyYear,
//                            KeyMon = keyMon,
//                            KeyNo = nextKeyNo,
//                            CourseId = course.CourseId,
//                            CompCode = formattedId,
//                            EntryDate = today
//                        };
//                        _context.Enrollments.Add(enrollment);
//                        await _context.SaveChangesAsync(cancellationToken);

//                        // C. Insert Initial Enrollment Session
//                        var session = new EnrollmentSession
//                        {
//                            KeyYear = keyYear,
//                            KeyMon = keyMon,
//                            KeyNo = nextKeyNo,
//                            CourseId = course.CourseId,
//                            StartDate = today,
//                            Status = "Active"
//                        };
//                        _context.EnrollmentSessions.Add(session);
//                        await _context.SaveChangesAsync(cancellationToken); // Populates SessionId

//                        string cleanMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "Cash" : paymentMethod.Trim();

//                        // D. Admission Fee Ledger & Transaction (if applicable)
//                        if (course.AdmissionFee > 0)
//                        {
//                            var admissionLedger = new StudentFeeLedger
//                            {
//                                SessionId = session.SessionId,
//                                FeeMonth = keyMon,
//                                FeeYear = keyYear,
//                                //TotalAmount = course.AdmissionFee,
//                                StudentFullName = student.StudentName,
//                                CourseFullName = course.CourseName,
//                                Head = "Admission Fee",
//                                CreatedAt = today
//                            };
//                            _context.StudentFeeLedgers.Add(admissionLedger);
//                            await _context.SaveChangesAsync(cancellationToken);

//                            if (admissionFeePaid > 0)
//                            {
//                                _context.FeeTransactions.Add(new FeeTransaction
//                                {
//                                    LedgerId = admissionLedger.FeeLedgerId,
//                                    AmountPaid = admissionFeePaid,
//                                    PaymentDate = now,
//                                    PaymentMethod = cleanMethod,
//                                    Remarks = string.IsNullOrWhiteSpace(paymentRemarks)
//                                        ? "Initial Admission Fee"
//                                        : paymentRemarks.Trim()
//                                });
//                            }
//                        }

//                        // E. First Month Fee Ledger & Transaction (if applicable)
//                        if (course.MonthlyFee > 0)
//                        {
//                            var monthlyLedger = new StudentFeeLedger
//                            {
//                                SessionId = session.SessionId,
//                                FeeMonth = keyMon,
//                                FeeYear = keyYear,
//                                //TotalAmount = course.MonthlyFee,
//                                StudentFullName = student.StudentName,
//                                CourseFullName = course.CourseName,
//                                Head = "Monthly Fee",
//                                CreatedAt = today
//                            };
//                            _context.StudentFeeLedgers.Add(monthlyLedger);
//                            await _context.SaveChangesAsync(cancellationToken);

//                            if (monthlyFeePaid > 0)
//                            {
//                                _context.FeeTransactions.Add(new FeeTransaction
//                                {
//                                    LedgerId = monthlyLedger.FeeLedgerId,
//                                    AmountPaid = monthlyFeePaid,
//                                    PaymentDate = now,
//                                    PaymentMethod = cleanMethod,
//                                    Remarks = string.IsNullOrWhiteSpace(paymentRemarks)
//                                        ? "First Month Tuition Fee"
//                                        : paymentRemarks.Trim()
//                                });
//                            }
//                        }

//                        await _context.SaveChangesAsync(cancellationToken);
//                        await transaction.CommitAsync(cancellationToken);

//                        _logger.LogInformation("Student {StudentId} ({StudentName}) registered and enrolled in {CourseId}.",
//                            formattedId, student.StudentName, course.CourseId);

//                        executionResult = ServiceResult<Student>.Ok(student, $"Student registered successfully with ID: {formattedId}");
//                    }
//                    catch
//                    {
//                        await transaction.RollbackAsync(cancellationToken);
//                        _context.ChangeTracker.Clear();

//                        if (!string.IsNullOrEmpty(savedImagePath))
//                            _fileService.DeleteFile(savedImagePath);

//                        throw;
//                    }
//                });

//                return executionResult!;
//            }
//            catch (DbUpdateException dbEx)
//            {
//                _logger.LogError(dbEx, "Database update error while adding student {StudentName}.", student.StudentName);
//                return ServiceResult<Student>.Fail($"Database constraint error: {dbEx.InnerException?.Message ?? dbEx.Message}");
//            }
//            catch (InvalidOperationException opEx)
//            {
//                _logger.LogWarning(opEx, "Business rule violation while adding student {StudentName}.", student.StudentName);
//                return ServiceResult<Student>.Fail(opEx.Message);
//            }
//            catch (Exception ex)
//            {
//                _logger.LogError(ex, "Unexpected error while adding student {StudentName}.", student.StudentName);
//                return ServiceResult<Student>.Fail($"An unexpected error occurred: {ex.Message}");
//            }
//        }

//        public async Task<ServiceResult<Student>> UpdateStudentAsync(
//            Student student,
//            Stream? newImageStream = null,
//            string? newImageFileName = null,
//            bool removeExistingImage = false,
//            CancellationToken cancellationToken = default)
//        {
//            var validation = ValidateStudentData(student);
//            if (!validation.Success)
//            {
//                validation.Message = "Please fix the validation errors before updating.";
//                return validation;
//            }

//            try
//            {
//                var existing = await _context.Students
//                    .FirstOrDefaultAsync(s => s.KeyYear == student.KeyYear && s.KeyMon == student.KeyMon && s.KeyNo == student.KeyNo, cancellationToken);

//                if (existing == null)
//                    return ServiceResult<Student>.Fail("Student record not found.");

//                // Duplicate Form-B check excluding current student
//                if (!string.IsNullOrWhiteSpace(student.FormB))
//                {
//                    string cleanFormB = student.FormB.Trim();
//                    bool duplicateFormB = await _context.Students
//                        .AsNoTracking()
//                        .AnyAsync(s => s.FormB == cleanFormB &&
//                                      !(s.KeyYear == student.KeyYear && s.KeyMon == student.KeyMon && s.KeyNo == student.KeyNo),
//                                  cancellationToken);

//                    if (duplicateFormB)
//                    {
//                        var dupResult = new ServiceResult<Student> { Message = "Duplicate Form-B number." };
//                        dupResult.AddError(nameof(student.FormB), $"Form-B '{cleanFormB}' belongs to another student.");
//                        return dupResult;
//                    }
//                }

//                string? oldImagePath = existing.ProfilePicture;
//                string? newImagePath = null;

//                if (newImageStream != null && !string.IsNullOrWhiteSpace(newImageFileName))
//                {
//                    var uploadResult = await _fileService.SaveImageAsync(newImageStream, newImageFileName, "students", cancellationToken);
//                    if (!uploadResult.Success)
//                        return ServiceResult<Student>.Fail(uploadResult.Message);

//                    newImagePath = uploadResult.Data;
//                }

//                existing.StudentName = student.StudentName.Trim();
//                existing.Gender = student.Gender.Trim();
//                existing.Caste = student.Caste.Trim();
//                existing.FormB = string.IsNullOrWhiteSpace(student.FormB) ? null : student.FormB.Trim();
//                existing.DOB = student.DOB;
//                existing.Religion = string.IsNullOrWhiteSpace(student.Religion) ? "Islam" : student.Religion.Trim();
//                existing.Email = string.IsNullOrWhiteSpace(student.Email) ? null : student.Email.Trim();
//                existing.Contact = student.Contact?.Trim() ?? string.Empty;
//                existing.FatherName = student.FatherName?.Trim() ?? string.Empty;
//                existing.FatherCNIC = string.IsNullOrWhiteSpace(student.FatherCNIC) ? null : student.FatherCNIC.Trim();
//                existing.FatherContact = string.IsNullOrWhiteSpace(student.FatherContact) ? null : student.FatherContact.Trim();
//                existing.Address = string.IsNullOrWhiteSpace(student.Address) ? null : student.Address.Trim();
//                existing.Profession = string.IsNullOrWhiteSpace(student.Profession) ? null : student.Profession.Trim();
//                existing.Status = string.IsNullOrWhiteSpace(student.Status) ? existing.Status : student.Status.Trim();
//                existing.UpdatedDate = DateOnly.FromDateTime(DateTime.Now);

//                if (newImagePath != null)
//                    existing.ProfilePicture = newImagePath;
//                else if (removeExistingImage)
//                    existing.ProfilePicture = null;

//                await _context.SaveChangesAsync(cancellationToken);

//                // Clean up old file only after DB commit succeeds
//                if ((newImagePath != null || removeExistingImage) && !string.IsNullOrEmpty(oldImagePath))
//                {
//                    _fileService.DeleteFile(oldImagePath);
//                }

//                _logger.LogInformation("Student {Year}-{Mon}-{No} updated successfully.", existing.KeyYear, existing.KeyMon, existing.KeyNo);
//                return ServiceResult<Student>.Ok(existing, "Student details updated successfully.");
//            }
//            catch (DbUpdateException dbEx)
//            {
//                _logger.LogError(dbEx, "Database error updating student {Year}-{Mon}-{No}.", student.KeyYear, student.KeyMon, student.KeyNo);
//                return ServiceResult<Student>.Fail($"Database error: {dbEx.InnerException?.Message ?? dbEx.Message}");
//            }
//            catch (Exception ex)
//            {
//                _logger.LogError(ex, "Unexpected error updating student {Year}-{Mon}-{No}.", student.KeyYear, student.KeyMon, student.KeyNo);
//                return ServiceResult<Student>.Fail($"Failed to update student: {ex.Message}");
//            }
//        }

//        public async Task<ServiceResult<bool>> DeleteStudentAsync(
//            int keyYear,
//            int keyMon,
//            int keyNo,
//            CancellationToken cancellationToken = default)
//        {
//            try
//            {
//                var student = await _context.Students
//                    .FirstOrDefaultAsync(s => s.KeyYear == keyYear && s.KeyMon == keyMon && s.KeyNo == keyNo, cancellationToken);

//                if (student == null)
//                    return ServiceResult<bool>.Fail("Student record not found.");

//                string? imagePath = student.ProfilePicture;

//                _context.Students.Remove(student);
//                await _context.SaveChangesAsync(cancellationToken);

//                if (!string.IsNullOrEmpty(imagePath))
//                    _fileService.DeleteFile(imagePath);

//                _logger.LogInformation("Student {Year}-{Mon}-{No} deleted.", keyYear, keyMon, keyNo);
//                return ServiceResult<bool>.Ok(true, "Student deleted successfully. Fee ledger records were preserved.");
//            }
//            catch (DbUpdateException dbEx)
//            {
//                _logger.LogError(dbEx, "Database error deleting student {Year}-{Mon}-{No}.", keyYear, keyMon, keyNo);
//                return ServiceResult<bool>.Fail($"Cannot delete student due to related records: {dbEx.InnerException?.Message ?? dbEx.Message}");
//            }
//            catch (Exception ex)
//            {
//                _logger.LogError(ex, "Unexpected error deleting student {Year}-{Mon}-{No}.", keyYear, keyMon, keyNo);
//                return ServiceResult<bool>.Fail($"Error deleting student: {ex.Message}");
//            }
//        }

//        public Task<ServiceResult<bool>> DeleteStudentByFormattedIdAsync(
//            string formattedStudentId,
//            CancellationToken cancellationToken = default)
//        {
//            if (!StudentIdHelper.TryParseStudentId(formattedStudentId, out int year, out int mon, out int no))
//                return Task.FromResult(ServiceResult<bool>.Fail("Invalid Student ID format. Expected format: STU-YYYY-MMNN."));

//            return DeleteStudentAsync(year, mon, no, cancellationToken);
//        }

//        public async Task<ServiceResult<List<Student>>> GetAllStudentsAsync(
//            string? statusFilter = null,
//            string? searchTerm = null,
//            CancellationToken cancellationToken = default)
//        {
//            try
//            {
//                var query = _context.Students
//                    .AsNoTracking()
//                    .Include(s => s.Enrollments)
//                        .ThenInclude(e => e.Course)
//                    .AsQueryable();

//                if (!string.IsNullOrWhiteSpace(statusFilter))
//                {
//                    string status = statusFilter.Trim();
//                    query = query.Where(s => s.Status == status);
//                }

//                if (!string.IsNullOrWhiteSpace(searchTerm))
//                {
//                    string term = searchTerm.Trim();
//                    if (StudentIdHelper.TryParseStudentId(term.ToUpperInvariant(), out int y, out int m, out int n))
//                    {
//                        query = query.Where(s => s.KeyYear == y && s.KeyMon == m && s.KeyNo == n);
//                    }
//                    else
//                    {
//                        string lowerTerm = term.ToLower();
//                        query = query.Where(s =>
//                            s.StudentName.ToLower().Contains(lowerTerm) ||
//                            (s.FatherName != null && s.FatherName.ToLower().Contains(lowerTerm)) ||
//                            (s.Contact != null && s.Contact.Contains(term)) ||
//                            (s.FormB != null && s.FormB.Contains(term)));
//                    }
//                }

//                var list = await query
//                    .OrderByDescending(s => s.KeyYear)
//                    .ThenByDescending(s => s.KeyMon)
//                    .ThenByDescending(s => s.KeyNo)
//                    .ToListAsync(cancellationToken);

//                return ServiceResult<List<Student>>.Ok(list);
//            }
//            catch (Exception ex)
//            {
//                _logger.LogError(ex, "Error retrieving student list.");
//                return ServiceResult<List<Student>>.Fail($"Failed to retrieve students: {ex.Message}");
//            }
//        }

//        public async Task<ServiceResult<Student>> GetStudentByIdAsync(
//            int keyYear,
//            int keyMon,
//            int keyNo,
//            CancellationToken cancellationToken = default)
//        {
//            try
//            {
//                var student = await _context.Students
//                    .AsNoTracking()
//                    .AsSplitQuery()
//                    .Include(s => s.Enrollments)
//                        .ThenInclude(e => e.Course)
//                    .Include(s => s.Enrollments)
//                        .ThenInclude(e => e.EnrollmentSessions)
//                            .ThenInclude(es => es.StudentFeeLedger)
//                                .ThenInclude(fl => fl.FeeTransactions)
//                    .FirstOrDefaultAsync(s => s.KeyYear == keyYear && s.KeyMon == keyMon && s.KeyNo == keyNo, cancellationToken);

//                if (student == null)
//                    return ServiceResult<Student>.Fail("Student not found.");

//                return ServiceResult<Student>.Ok(student);
//            }
//            catch (Exception ex)
//            {
//                _logger.LogError(ex, "Error fetching student {Year}-{Mon}-{No}.", keyYear, keyMon, keyNo);
//                return ServiceResult<Student>.Fail($"Failed to fetch student details: {ex.Message}");
//            }
//        }

//        public Task<ServiceResult<Student>> GetStudentByFormattedIdAsync(
//            string formattedStudentId,
//            CancellationToken cancellationToken = default)
//        {
//            if (!StudentIdHelper.TryParseStudentId(formattedStudentId, out int year, out int mon, out int no))
//                return Task.FromResult(ServiceResult<Student>.Fail("Invalid Student ID format. Expected format: STU-YYYY-MMNN."));

//            return GetStudentByIdAsync(year, mon, no, cancellationToken);
//        }

//        private static ServiceResult<Student> ValidateStudentData(Student student)
//        {
//            var result = new ServiceResult<Student>();

//            if (student == null)
//            {
//                result.AddError(nameof(Student), "Student object cannot be null.");
//                return result;
//            }

//            if (string.IsNullOrWhiteSpace(student.StudentName))
//                result.AddError(nameof(student.StudentName), "Student name is required.");
//            else if (student.StudentName.Trim().Length > 50)
//                result.AddError(nameof(student.StudentName), "Student name cannot exceed 50 characters.");

//            if (string.IsNullOrWhiteSpace(student.FatherName))
//                result.AddError(nameof(student.FatherName), "Father name is required.");
//            else if (student.FatherName.Trim().Length > 50)
//                result.AddError(nameof(student.FatherName), "Father name cannot exceed 50 characters.");

//            if (string.IsNullOrWhiteSpace(student.Gender))
//                result.AddError(nameof(student.Gender), "Gender is required.");
//            else if (student.Gender.Trim().Length > 50)
//                result.AddError(nameof(student.Gender), "Gender cannot exceed 50 characters.");

//            if (string.IsNullOrWhiteSpace(student.Caste))
//                result.AddError(nameof(student.Caste), "Caste is required.");
//            else if (student.Caste.Trim().Length > 50)
//                result.AddError(nameof(student.Caste), "Caste cannot exceed 50 characters.");

//            if (string.IsNullOrWhiteSpace(student.Contact))
//                result.AddError(nameof(student.Contact), "Contact number is required.");
//            else if (student.Contact.Trim().Length > 50)
//                result.AddError(nameof(student.Contact), "Contact number cannot exceed 50 characters.");

//            if (!string.IsNullOrWhiteSpace(student.FormB) && student.FormB.Trim().Length > 15)
//                result.AddError(nameof(student.FormB), "Form-B cannot exceed 15 characters.");

//            if (!string.IsNullOrWhiteSpace(student.FatherCNIC) && student.FatherCNIC.Trim().Length > 15)
//                result.AddError(nameof(student.FatherCNIC), "Father CNIC cannot exceed 15 characters.");

//            if (!string.IsNullOrWhiteSpace(student.Email) && student.Email.Trim().Length > 100)
//                result.AddError(nameof(student.Email), "Email cannot exceed 100 characters.");

//            return result;
//        }
//    }
//}
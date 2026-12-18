using System.Globalization;
using CoatchingManagement.Data;
using CoatchingManagement.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

namespace CoatchingManagement.Components.Pages.Students;

public partial class StudentDetails : ComponentBase
{
    [Parameter] public string StudentId { get; set; } = string.Empty;

    [Inject] private IDbContextFactory<AppDbContext> DbFactory { get; set; } = default!;
    [Inject] private AuthenticationStateProvider AuthenticationStateProvider { get; set; } = default!;
    [Inject] private NavigationManager NavigationManager { get; set; } = default!;

    private Student? student;
    private bool isLoading = true;
    private string? loadErrorMessage;

    // Real Role & Permission State
    private bool isAdmin;
    private bool employeeFullHistoryPermitted;
    private bool CanViewFullFeeHistory => isAdmin || employeeFullHistoryPermitted;

    // Filter State
    private string selectedLedgerCourseFilter = "ALL";

    // Popup Modal Visibility States
    private bool showCollectFeeModal;
    private bool showEnrollCourseModal;
    private bool showEditStudentModal;
    private bool showManageCourseModal;
    private bool showFeeSlipModal;
    private bool showDeleteStudentModal;

    private Enrollment? selectedEnrollmentForModal;
    private StudentFeeLedger? selectedLedgerForSlip;
    private int? preselectedLedgerId;

    protected override async Task OnParametersSetAsync()
    {
        await ResolveCurrentUserRoleAsync();
        await ReloadStudentAsync();
    }

    private async Task ResolveCurrentUserRoleAsync()
    {
        var authState = await AuthenticationStateProvider.GetAuthenticationStateAsync();
        var user = authState.User;

        isAdmin = user.IsInRole("Admin");
        employeeFullHistoryPermitted = isAdmin || user.HasClaim("Permission", "FullFeeHistory");
    }

    private async Task ReloadStudentAsync()
    {
        isLoading = true;
        loadErrorMessage = null;

        try
        {
            if (!TryParseStudentCompositeKey(StudentId, out int keyYear, out int keyMon, out int keyNo))
            {
                student = null;
                loadErrorMessage = $"Invalid Student ID format '{StudentId}'. Expected format like STU-2026-1201.";
                return;
            }

            await using var db = await DbFactory.CreateDbContextAsync();

            student = await db.Students
                .AsNoTracking()
                .Include(s => s.Enrollments)
                    .ThenInclude(e => e.Course)
                .Include(s => s.Enrollments)
                    .ThenInclude(e => e.EnrollmentSessions)
                        .ThenInclude(es => es.StudentFeeLedger!)
                            .ThenInclude(l => l.FeeTransactions)
                .FirstOrDefaultAsync(s => s.KeyYear == keyYear && s.KeyMon == keyMon && s.KeyNo == keyNo);
        }
        catch (Exception ex)
        {
            student = null;
            loadErrorMessage = $"Failed to load student details: {ex.Message}";
        }
        finally
        {
            isLoading = false;
        }
    }

    // =========================================================================
    // LEDGER & TRANSACTION FILTERING (WITH ROLE VISIBILITY RULES)
    // =========================================================================
    private List<StudentFeeLedger> AllStudentLedgers
    {
        get
        {
            if (student is null) return new();

            var query = student.Enrollments
                .Where(e => selectedLedgerCourseFilter == "ALL" || e.CourseId == selectedLedgerCourseFilter)
                .SelectMany(e => e.EnrollmentSessions)
                .Where(es => es.StudentFeeLedger is not null)
                .SelectMany(es => es.StudentFeeLedger!);

            return query
                .OrderByDescending(l => l.FeeYear)
                .ThenByDescending(l => l.FeeMonth)
                .ThenByDescending(l => l.FeeLedgerId)
                .ToList();
        }
    }

    private List<StudentFeeLedger> VisibleLedgers
    {
        get
        {
            var all = AllStudentLedgers;
            if (CanViewFullFeeHistory) return all;

            var now = DateTime.Now;
            var prevMonthDate = now.AddMonths(-1);

            return all.Where(l =>
            {
                decimal paid = l.FeeTransactions.Sum(t => t.AmountPaid);
                decimal due = Math.Max(0, l.TotalAmount - paid);

                bool isCurrentOrPrevMonth =
                    (l.FeeYear == now.Year && l.FeeMonth == now.Month) ||
                    (l.FeeYear == prevMonthDate.Year && l.FeeMonth == prevMonthDate.Month);

                return isCurrentOrPrevMonth || due > 0;
            }).ToList();
        }
    }

    private int HiddenOlderPaidCount => Math.Max(0, AllStudentLedgers.Count - VisibleLedgers.Count);

    private decimal VisibleNetPayable => VisibleLedgers.Sum(l => l.TotalAmount);
    private decimal VisibleTotalDiscount => VisibleLedgers.Sum(l => l.DiscountAmount);
    private decimal VisibleTotalPaid => VisibleLedgers.SelectMany(l => l.FeeTransactions).Sum(t => t.AmountPaid);
    private decimal VisibleRemainingDue => Math.Max(0, VisibleNetPayable - VisibleTotalPaid);

    private List<TransactionRowView> VisibleTransactions => VisibleLedgers
        .SelectMany(l => l.FeeTransactions.Select(t => new TransactionRowView(
            t.TransactionId,
            l.CourseFullName,
            string.IsNullOrWhiteSpace(t.PaymentMethod) ? "Cash" : t.PaymentMethod,
            t.PaymentDate,
            t.AmountPaid)))
        .OrderByDescending(x => x.PaymentDate)
        .ThenByDescending(x => x.TransactionId)
        .ToList();

    private sealed record TransactionRowView(
        int TransactionId,
        string CourseName,
        string PaymentMethod,
        DateTime PaymentDate,
        decimal AmountPaid);

    // =========================================================================
    // MODAL HANDLERS
    // =========================================================================
    private void CloseAllPopups()
    {
        showCollectFeeModal = false;
        showEnrollCourseModal = false;
        showEditStudentModal = false;
        showManageCourseModal = false;
        showFeeSlipModal = false;
        showDeleteStudentModal = false;
        selectedEnrollmentForModal = null;
        selectedLedgerForSlip = null;
        preselectedLedgerId = null;
    }

    private void OpenCollectFeePopup()
    {
        CloseAllPopups();
        preselectedLedgerId = null;
        showCollectFeeModal = true;
    }

    private void OpenCollectFeeForLedger(StudentFeeLedger ledger)
    {
        CloseAllPopups();
        preselectedLedgerId = ledger.FeeLedgerId;
        showCollectFeeModal = true;
    }

    private void OpenEnrollCoursePopup()
    {
        CloseAllPopups();
        showEnrollCourseModal = true;
    }

    private void OpenEditStudentPopup()
    {
        CloseAllPopups();
        showEditStudentModal = true;
    }

    private void OpenManageCoursePopup(Enrollment enrollment)
    {
        CloseAllPopups();
        selectedEnrollmentForModal = enrollment;
        showManageCourseModal = true;
    }

    private void HandleNavigateToLedger(string courseId)
    {
        CloseAllPopups();
        selectedLedgerCourseFilter = courseId;
    }

    private void OpenFeeSlipPopup(StudentFeeLedger? ledger)
    {
        CloseAllPopups();
        selectedLedgerForSlip = ledger;
        showFeeSlipModal = true;
    }

    private void OpenDeleteStudentPopup()
    {
        if (!isAdmin) return;
        CloseAllPopups();
        showDeleteStudentModal = true;
    }

    private void HandleStudentDeleted()
    {
        CloseAllPopups();
        NavigationManager.NavigateTo("students");
    }

    // =========================================================================
    // DISPLAY & PARSING HELPERS
    // =========================================================================
    private static string? StripAuditNotes(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes)) return null;

        var cleanedParts = notes
            .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(p => !p.StartsWith("[Re-opened by", StringComparison.OrdinalIgnoreCase) &&
                        !p.StartsWith("[Status changed by", StringComparison.OrdinalIgnoreCase));

        var result = string.Join(" | ", cleanedParts).Trim();
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private static bool TryParseStudentCompositeKey(string rawId, out int keyYear, out int keyMon, out int keyNo)
    {
        keyYear = 0;
        keyMon = 0;
        keyNo = 0;

        if (string.IsNullOrWhiteSpace(rawId)) return false;

        var cleaned = rawId.Trim().ToUpperInvariant();
        if (cleaned.StartsWith("STU-"))
            cleaned = cleaned[4..];

        var parts = cleaned.Split('-', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2) return false;

        if (!int.TryParse(parts[0], out keyYear)) return false;

        var tail = parts[1];
        if (tail.Length < 3) return false;

        if (!int.TryParse(tail[..2], out keyMon)) return false;
        if (!int.TryParse(tail[2..], out keyNo)) return false;

        return keyYear > 2000 && keyMon is >= 1 and <= 12 && keyNo > 0;
    }

    private static string GetInitials(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName)) return "ST";
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
        return parts[0].Length >= 2 ? parts[0][..2].ToUpperInvariant() : parts[0].ToUpperInvariant();
    }

    private static string CleanPhone(string phone) =>
        new string(phone.Where(char.IsDigit).ToArray());

    private static string FormatDobWithAge(DateOnly? dob)
    {
        if (dob is null) return "—";
        var today = DateOnly.FromDateTime(DateTime.Today);
        int age = today.Year - dob.Value.Year;
        if (dob.Value > today.AddYears(-age)) age--;
        return $"{dob.Value:dd MMM yyyy} ({Math.Max(0, age)}y)";
    }

    private static string FormatMonthYear(int year, int month)
    {
        int safeMonth = Math.Clamp(month, 1, 12);
        int safeYear = year > 0 ? year : DateTime.Now.Year;
        string monthName = CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(safeMonth);
        return $"{monthName} {safeYear}";
    }

    private static string GetEnrollmentStatusBadgeCss(string status) => status switch
    {
        "Active" => "text-[10px] font-bold px-2 py-0.5 rounded bg-emerald-50 text-emerald-700 border border-emerald-200",
        "Completed" => "text-[10px] font-bold px-2 py-0.5 rounded bg-indigo-50 text-indigo-700 border border-indigo-200",
        "Disabled" => "text-[10px] font-bold px-2 py-0.5 rounded bg-amber-50 text-amber-700 border border-amber-200",
        "Left" or "Cancelled" => "text-[10px] font-bold px-2 py-0.5 rounded bg-rose-50 text-rose-700 border border-rose-200",
        _ => "text-[10px] font-bold px-2 py-0.5 rounded bg-slate-100 text-slate-600 border border-slate-200"
    };
}
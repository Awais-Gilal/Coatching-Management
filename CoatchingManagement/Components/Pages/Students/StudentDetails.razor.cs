using System.Globalization;
using CoatchingManagement.Models;
using CoatchingManagement.Services;
using Microsoft.AspNetCore.Components;

namespace CoatchingManagement.Components.Pages.Students
{
    public partial class StudentDetails : ComponentBase
    {
        [Parameter] public string StudentId { get; set; } = string.Empty;

        [Inject] private IStudentService StudentService { get; set; } = default!;
        [Inject] private AlertService AlertService { get; set; } = default!;
        [Inject] private NavigationManager NavigationManager { get; set; } = default!;

        private Student? student;
        private bool isLoading = true;
        private string? loadErrorMessage;

        // Preview Role & Permission State
        private string previewRole = "Admin";
        private bool employeeFullHistoryPermitted = false;

        private bool IsAdminView => string.Equals(previewRole, "Admin", StringComparison.OrdinalIgnoreCase);
        private bool CanViewFullFeeHistory => IsAdminView || employeeFullHistoryPermitted;

        private string selectedLedgerCourseFilter = "ALL";

        // Modular Popup States & Selected Payloads
        private bool showEditStudentModal;
        private bool showManageCourseModal;
        private Enrollment? selectedEnrollmentForModal;

        private bool showDeleteStudentModal;
        private bool showCollectFeeModal;
        private bool showEnrollCourseModal;

        private bool showFeeSlipModal;
        private StudentFeeLedger? selectedLedgerForSlip;

        protected override async Task OnParametersSetAsync()
        {
            await ReloadStudentAsync();
        }

        private async Task ReloadStudentAsync()
        {
            isLoading = true;
            loadErrorMessage = null;

            var result = await StudentService.GetStudentByFormattedIdAsync(StudentId);
            if (result.Success && result.Data is not null)
            {
                student = result.Data;
            }
            else
            {
                student = null;
                loadErrorMessage = result.Message ?? "Failed to load student details.";
                AlertService.Show(loadErrorMessage, "alert-danger");
            }

            isLoading = false;
        }

        private void SetPreviewMode(string role, bool hasFullHistoryPermission)
        {
            previewRole = role;
            employeeFullHistoryPermitted = hasFullHistoryPermission;
        }

        // All Ledgers flattened across student's enrollments & sessions
        private List<StudentFeeLedger> AllStudentLedgers =>
            student?.Enrollments
                .SelectMany(e => e.EnrollmentSessions)
                .Where(es => es.StudentFeeLedger is not null)
                .SelectMany(es => es.StudentFeeLedger!)
                .ToList()
            ?? new List<StudentFeeLedger>();

        private IEnumerable<StudentFeeLedger> CourseFilteredLedgers
        {
            get
            {
                if (student is null) return Enumerable.Empty<StudentFeeLedger>();

                var enrollments = selectedLedgerCourseFilter == "ALL"
                    ? student.Enrollments
                    : student.Enrollments.Where(e => e.CourseId == selectedLedgerCourseFilter);

                return enrollments
                    .SelectMany(e => e.EnrollmentSessions)
                    .Where(es => es.StudentFeeLedger is not null)
                    .SelectMany(es => es.StudentFeeLedger!);
            }
        }

        private List<StudentFeeLedger> VisibleLedgers
        {
            get
            {
                var now = DateTime.Now;
                var currentMonthStart = new DateOnly(now.Year, now.Month, 1);
                var previousMonthStart = currentMonthStart.AddMonths(-1);

                return CourseFilteredLedgers
                    .Where(l =>
                    {
                        if (CanViewFullFeeHistory) return true;
                        decimal paid = l.FeeTransactions.Sum(t => t.AmountPaid);
                        decimal due = Math.Max(0, l.TotalAmount - paid);
                        if (due > 0) return true;

                        int safeMonth = Math.Clamp(l.FeeMonth, 1, 12);
                        int safeYear = l.FeeYear > 0 ? l.FeeYear : now.Year;
                        var ledgerMonth = new DateOnly(safeYear, safeMonth, 1);
                        return ledgerMonth >= previousMonthStart;
                    })
                    .OrderByDescending(l => l.FeeYear)
                    .ThenByDescending(l => l.FeeMonth)
                    .ThenByDescending(l => l.FeeLedgerId)
                    .ToList();
            }
        }

        private int HiddenOlderPaidCount => CourseFilteredLedgers.Count() - VisibleLedgers.Count;

        private decimal VisibleNetPayable => VisibleLedgers.Sum(l => l.TotalAmount);
        private decimal VisibleTotalDiscount => VisibleLedgers.Sum(l => l.DiscountAmount);
        private decimal VisibleTotalPaid => VisibleLedgers.SelectMany(l => l.FeeTransactions).Sum(t => t.AmountPaid);
        private decimal VisibleRemainingDue => Math.Max(0, VisibleNetPayable - VisibleTotalPaid);

        private List<TransactionRowVm> VisibleTransactions =>
            VisibleLedgers
                .SelectMany(l => l.FeeTransactions.Select(t => new TransactionRowVm
                {
                    TransactionId = t.TransactionId,
                    CourseName = l.CourseFullName,
                    PaymentMethod = string.IsNullOrWhiteSpace(t.PaymentMethod) ? "Cash" : t.PaymentMethod,
                    PaymentDate = t.PaymentDate,
                    AmountPaid = t.AmountPaid
                }))
                .OrderByDescending(t => t.PaymentDate)
                .ThenByDescending(t => t.TransactionId)
                .ToList();

        // Popup Open / Close Handlers
        private void OpenEditStudentPopup() => showEditStudentModal = true;

        private void OpenManageCoursePopup(Enrollment enrollment)
        {
            selectedEnrollmentForModal = enrollment;
            showManageCourseModal = true;
        }

        private void OpenDeleteStudentPopup() => showDeleteStudentModal = true;
        private void OpenCollectFeePopup() => showCollectFeeModal = true;
        private void OpenEnrollCoursePopup() => showEnrollCourseModal = true;

        private void OpenFeeSlipPopup(StudentFeeLedger? ledger)
        {
            selectedLedgerForSlip = ledger;
            showFeeSlipModal = true;
        }

        private void CloseAllPopups()
        {
            showEditStudentModal = false;
            showManageCourseModal = false;
            selectedEnrollmentForModal = null;
            showDeleteStudentModal = false;
            showCollectFeeModal = false;
            showEnrollCourseModal = false;
            showFeeSlipModal = false;
            selectedLedgerForSlip = null;
        }

        private void HandleStudentDeleted()
        {
            CloseAllPopups();
            NavigationManager.NavigateTo("students");
        }

        private static string GetEnrollmentStatusBadgeCss(string status) => status switch
        {
            "Active" => "text-[10px] font-bold px-2.5 py-0.5 rounded-lg bg-emerald-50 text-emerald-700 border border-emerald-200",
            "Disabled" => "text-[10px] font-bold px-2.5 py-0.5 rounded-lg bg-amber-50 text-amber-700 border border-amber-200",
            "Completed" => "text-[10px] font-bold px-2.5 py-0.5 rounded-lg bg-indigo-50 text-indigo-700 border border-indigo-200",
            "Cancelled" or "Left" => "text-[10px] font-bold px-2.5 py-0.5 rounded-lg bg-rose-50 text-rose-700 border border-rose-200",
            _ => "text-[10px] font-bold px-2.5 py-0.5 rounded-lg bg-slate-100 text-slate-600 border border-slate-200"
        };

        private static string FormatDobWithAge(DateOnly? dob)
        {
            if (!dob.HasValue) return "—";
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

        private static string GetInitials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "ST";
            var parts = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1) return parts[0][..1].ToUpperInvariant();
            return $"{parts[0][0]}{parts[^1][0]}".ToUpperInvariant();
        }

        private static string CleanPhone(string phone) =>
            new string(phone.Where(char.IsDigit).ToArray());

        private sealed class TransactionRowVm
        {
            public int TransactionId { get; set; }
            public string CourseName { get; set; } = string.Empty;
            public string PaymentMethod { get; set; } = string.Empty;
            public DateTime PaymentDate { get; set; }
            public decimal AmountPaid { get; set; }
        }
    }
}
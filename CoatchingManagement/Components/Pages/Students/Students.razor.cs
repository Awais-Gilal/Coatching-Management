using System.Globalization;
using CoatchingManagement.Models;
using CoatchingManagement.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;

namespace CoatchingManagement.Components.Pages.Students
{
    public partial class Students : ComponentBase
    {
        [Inject] private IStudentService StudentService { get; set; } = default!;
        [Inject] private IFeeService FeeService { get; set; } = default!;
        [Inject] private AuthenticationStateProvider AuthStateProvider { get; set; } = default!;
        [Inject] private AlertService AlertService { get; set; } = default!;
        [Inject] private NavigationManager NavigationManager { get; set; } = default!;
        [Inject] private IExportService ExportService { get; set; } = default!;
        [Inject] private IJSRuntime JS { get; set; } = default!;
        private List<StudentDirectoryRow> AllStudents { get; set; } = new();

        private bool isLoading = true;
        private bool isAdmin = false;
        private bool isFilterModalOpen = false;
        private bool isExporting = false;

        private decimal monthlyCollectedRevenue = 0m;
        private string currentMonthLabel = DateTime.Now.ToString("MMM yyyy");
        private string activeTab = "ALL";
        private string searchQuery = string.Empty;
        private string selectedCourseFilter = "ALL";

        private StudentAdvancedFilter activeAdvancedFilter = new();

        protected override async Task OnInitializedAsync()
        {
            var authState = await AuthStateProvider.GetAuthenticationStateAsync();
            isAdmin = authState.User.IsInRole("Admin");

            await LoadStudentsAsync();
        }

        private async Task LoadStudentsAsync()
        {
            isLoading = true;
            var now = DateTime.Now;
            currentMonthLabel = now.ToString("MMM yyyy");

            var result = await StudentService.GetAllStudentsAsync();
            if (result.Success && result.Data is not null)
            {
                AllStudents = result.Data.Select(s => MapToDirectoryRow(s, now)).ToList();
            }
            else
            {
                AlertService.Show(result.Message ?? "Failed to load students directory.", "alert-danger");
            }

            if (isAdmin)
            {
                var monthStart = new DateOnly(now.Year, now.Month, 1);
                var monthEnd = new DateOnly(now.Year, now.Month, DateTime.DaysInMonth(now.Year, now.Month));

                var txResult = await FeeService.GetTransactionsAsync(fromDate: monthStart, toDate: monthEnd);
                if (txResult.Success && txResult.Data is not null)
                {
                    monthlyCollectedRevenue = txResult.Data.Sum(t => t.AmountPaid);
                }
                else
                {
                    monthlyCollectedRevenue = 0m;
                    AlertService.Show(txResult.Message ?? "Failed to load monthly revenue.", "alert-danger");
                }
            }
            else
            {
                monthlyCollectedRevenue = 0m;
            }

            isLoading = false;
        }

        private static StudentDirectoryRow MapToDirectoryRow(Student s, DateTime now)
        {
            var allSessions = s.Enrollments
                .SelectMany(e => e.EnrollmentSessions)
                .ToList();

            var allLedgers = allSessions
                .Where(es => es.StudentFeeLedger is not null)
                .SelectMany(es => es.StudentFeeLedger!)
                .ToList();

            decimal totalPayable = allLedgers.Sum(l => l.TotalAmount);
            decimal totalPaid = allLedgers.SelectMany(l => l.FeeTransactions).Sum(t => t.AmountPaid);

            decimal totalDue = 0m;
            decimal totalRefundDue = 0m;

            // Track admission day-of-month per session for Day-Level filter
            var sessionSummaries = new List<SessionDaySummary>();
            foreach (var es in allSessions)
            {
                decimal sessionDue = 0m;
                if (es.StudentFeeLedger is not null)
                {
                    foreach (var ledger in es.StudentFeeLedger)
                    {
                        decimal ledgerPaid = ledger.FeeTransactions.Sum(t => t.AmountPaid);
                        decimal diff = ledger.TotalAmount - ledgerPaid;
                        if (diff > 0)
                        {
                            totalDue += diff;
                            sessionDue += diff;
                        }
                        else if (diff < 0)
                        {
                            totalRefundDue += Math.Abs(diff);
                        }
                    }
                }

                sessionSummaries.Add(new SessionDaySummary
                {
                    StartDate = es.StartDate,
                    DueAmount = sessionDue,
                    Status = es.Status
                });
            }

            // Re-enrolled: any enrollment with more than 1 session
            bool isReEnrolled = s.Enrollments.Any(e => e.EnrollmentSessions.Count > 1);
            var reEnrollDates = s.Enrollments
                .Where(e => e.EnrollmentSessions.Count > 1)
                .SelectMany(e => e.EnrollmentSessions.OrderBy(es => es.StartDate).Skip(1))
                .Select(es => es.StartDate)
                .ToList();

            var allCourses = s.Enrollments
                .Where(e => e.Course is not null)
                .Select(e => e.Course.CourseName)
                .Distinct()
                .ToList();

            var activeHighFeeCourses = s.Enrollments
                .Where(e => e.Course is not null &&
                            e.EnrollmentSessions.Any(es => string.Equals(es.Status, "Active", StringComparison.OrdinalIgnoreCase)))
                .Select(e => e.Course)
                .DistinctBy(c => c.CourseId)
                .OrderByDescending(c => c.MonthlyFee)
                .ThenByDescending(c => c.AdmissionFee)
                .Select(c => c.CourseName)
                .ToList();

            var displayCourses = activeHighFeeCourses.Take(2).ToList();
            int extraActiveCoursesCount = Math.Max(0, activeHighFeeCourses.Count - 2);
            bool isNewThisMonth = s.KeyYear == now.Year && s.KeyMon == now.Month;

            return new StudentDirectoryRow
            {
                KeyYear = s.KeyYear,
                KeyMon = s.KeyMon,
                KeyNo = s.KeyNo,
                StudentId = s.StudentId,
                StudentName = s.StudentName,
                Caste = s.Caste,
                Gender = s.Gender,
                FormB = s.FormB ?? string.Empty,
                Contact = s.Contact ?? string.Empty,
                FatherName = s.FatherName ?? string.Empty,
                Profession = s.Profession ?? string.Empty,
                Status = s.Status,
                AvatarUrl = s.ProfilePicture ?? string.Empty,
                IsNewAdmission = isNewThisMonth,
                IsReEnrolled = isReEnrolled,
                ReEnrollDates = reEnrollDates,
                SessionSummaries = sessionSummaries,
                CourseTitles = allCourses,
                DisplayCourseTitles = displayCourses,
                ExtraActiveCoursesCount = extraActiveCoursesCount,
                TotalPayable = totalPayable,
                TotalPaid = totalPaid,
                RemainingBalance = totalDue,
                TotalRefundDue = totalRefundDue
            };
        }

        private IEnumerable<string> AvailableCourses => AllStudents
            .SelectMany(s => s.CourseTitles)
            .Distinct()
            .OrderBy(c => c);

        private IEnumerable<StudentDirectoryRow> FilteredStudents => AllStudents.Where(st =>
        {
            // 1. Existing Tabs
            if (activeTab == "ACTIVE" && !string.Equals(st.Status, "Active", StringComparison.OrdinalIgnoreCase))
                return false;
            if (activeTab == "INACTIVE" && !string.Equals(st.Status, "Inactive", StringComparison.OrdinalIgnoreCase))
                return false;
            if (activeTab == "DEFAULTERS" && !st.HasDue)
                return false;
            if (activeTab == "NEW" && !st.IsNewAdmission)
                return false;

            // 2. Course Filter
            if (selectedCourseFilter != "ALL" && !st.CourseTitles.Contains(selectedCourseFilter))
                return false;

            // 3. Advanced Modal Filter (Day-Level Admission Date / Monthly New / Re-enrolled)
            if (activeAdvancedFilter.IsActive)
            {
                switch (activeAdvancedFilter.Mode)
                {
                    case "DAY_DEFAULTERS":
                        bool hasDefaulterInDayRange = st.SessionSummaries.Any(es =>
                            es.StartDate.Day >= activeAdvancedFilter.FromDay &&
                            es.StartDate.Day <= activeAdvancedFilter.ToDay &&
                            es.DueAmount > 0);
                        if (!hasDefaulterInDayRange) return false;
                        break;

                    case "DAY_ALL":
                        bool hasSessionInDayRange = st.SessionSummaries.Any(es =>
                            es.StartDate.Day >= activeAdvancedFilter.FromDay &&
                            es.StartDate.Day <= activeAdvancedFilter.ToDay);
                        if (!hasSessionInDayRange) return false;
                        break;

                    case "MONTHLY_NEW":
                        if (st.KeyYear != activeAdvancedFilter.SelectedYear || st.KeyMon != activeAdvancedFilter.SelectedMonth)
                            return false;
                        break;

                    case "RE_ENROLLED":
                        if (!st.IsReEnrolled) return false;
                        if (activeAdvancedFilter.SelectedMonth > 0)
                        {
                            bool reEnrolledInMonth = st.ReEnrollDates.Any(d =>
                                d.Year == activeAdvancedFilter.SelectedYear &&
                                d.Month == activeAdvancedFilter.SelectedMonth);
                            if (!reEnrolledInMonth) return false;
                        }
                        break;
                }
            }

            // 4. Search Query
            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                var q = searchQuery.Trim();
                bool match =
                    st.StudentId.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    st.StudentName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    st.FatherName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    st.Contact.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    st.FormB.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    st.Caste.Contains(q, StringComparison.OrdinalIgnoreCase);

                if (!match) return false;
            }

            return true;
        });

        private void ApplyAdvancedFilter(StudentAdvancedFilter filter)
        {
            activeAdvancedFilter = filter;
            isFilterModalOpen = false;
        }

        private void ClearAdvancedFilter()
        {
            activeAdvancedFilter = new StudentAdvancedFilter();
        }

        private string GetActiveFilterBadgeText() => activeAdvancedFilter.Mode switch
        {
            "DAY_DEFAULTERS" => $"Defaulters: Day {activeAdvancedFilter.FromDay}–{activeAdvancedFilter.ToDay} (Admission Date)",
            "DAY_ALL" => $"All: Day {activeAdvancedFilter.FromDay}–{activeAdvancedFilter.ToDay} (Admission Date)",
            "MONTHLY_NEW" => $"New Enrolled: {CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(activeAdvancedFilter.SelectedMonth)} {activeAdvancedFilter.SelectedYear}",
            "RE_ENROLLED" => activeAdvancedFilter.SelectedMonth > 0
                ? $"Re-enrolled: {CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(activeAdvancedFilter.SelectedMonth)} {activeAdvancedFilter.SelectedYear}"
                : "Re-enrolled: All Time",
            _ => string.Empty
        };

        // Admin-Only Report Export Stubs (Ready to connect with your ExportService)
        private async Task ExportStudentsExcelAsync()
        {
            if (!isAdmin) return;
            isExporting = true;
            try
            {
                var rowsToExport = FilteredStudents.ToList();
                string filterSummary = activeAdvancedFilter.IsActive
                    ? GetActiveFilterBadgeText()
                    : $"Tab: {activeTab} | Course: {selectedCourseFilter}";

                var bytes = await ExportService.ExportStudentsExcelAsync(
                    rowsToExport,
                    "Students Directory Report",
                    filterSummary);

                string fileName = $"Students_Report_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
                await JS.InvokeVoidAsync(
    "downloadBase64File",
    fileName,
    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
    Convert.ToBase64String(bytes));

                AlertService.Show($"Excel report downloaded ({rowsToExport.Count} student(s)).", "alert-success");
            }
            catch (Exception ex)
            {
                AlertService.Show($"Export failed: {ex.Message}", "alert-danger");
            }
            finally
            {
                isExporting = false;
            }
        }

        private async Task ExportStudentsWordAsync()
        {
            if (!isAdmin) return;
            isExporting = true;
            try
            {
                var rowsToExport = FilteredStudents.ToList();
                string filterSummary = activeAdvancedFilter.IsActive
                    ? GetActiveFilterBadgeText()
                    : $"Tab: {activeTab} | Course: {selectedCourseFilter}";

                var bytes = await ExportService.ExportStudentsWordAsync(
                    rowsToExport,
                    "Students Directory Report",
                    filterSummary);

                string fileName = $"Students_Report_{DateTime.Now:yyyyMMdd_HHmm}.docx";
                await JS.InvokeVoidAsync(
    "downloadBase64File",
    fileName,
    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
    Convert.ToBase64String(bytes));

                AlertService.Show($"Word (A4) report downloaded ({rowsToExport.Count} student(s)).", "alert-success");
            }
            catch (Exception ex)
            {
                AlertService.Show($"Export failed: {ex.Message}", "alert-danger");
            }
            finally
            {
                isExporting = false;
            }
        }

        private int TotalRegisteredCount => AllStudents.Count;
        private int ActiveStudentsCount => AllStudents.Count(s => string.Equals(s.Status, "Active", StringComparison.OrdinalIgnoreCase));
        private int InactiveStudentsCount => AllStudents.Count(s => string.Equals(s.Status, "Inactive", StringComparison.OrdinalIgnoreCase));
        private int NewAdmissionsCount => AllStudents.Count(s => s.IsNewAdmission);
        private int DueStudentsCount => AllStudents.Count(s => s.HasDue);
        private decimal TotalDueAmount => AllStudents.Sum(s => s.RemainingBalance);
        private double ActivePercentage => TotalRegisteredCount > 0
            ? Math.Round((double)ActiveStudentsCount / TotalRegisteredCount * 100, 1)
            : 0;

        private void NavigateToDetails(StudentDirectoryRow st)
        {
            NavigationManager.NavigateTo($"students/view/{st.StudentId}");
        }

        private static string GetInitials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "ST";
            var parts = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1) return parts[0][..1].ToUpperInvariant();
            return $"{parts[0][0]}{parts[^1][0]}".ToUpperInvariant();
        }
    }

    public sealed class StudentAdvancedFilter
    {
        public string Mode { get; set; } = "NONE";
        public int FromDay { get; set; } = 1;
        public int ToDay { get; set; } = 10;
        public int SelectedMonth { get; set; } = DateTime.Now.Month;
        public int SelectedYear { get; set; } = DateTime.Now.Year;
        public bool IsActive => Mode != "NONE";
    }

    public sealed class SessionDaySummary
    {
        public DateOnly StartDate { get; set; }
        public decimal DueAmount { get; set; }
        public string Status { get; set; } = "Active";
    }

    public sealed class StudentDirectoryRow
    {
        public int KeyYear { get; set; }
        public int KeyMon { get; set; }
        public int KeyNo { get; set; }
        public string StudentId { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public string Caste { get; set; } = string.Empty;
        public string Gender { get; set; } = string.Empty;
        public string FormB { get; set; } = string.Empty;
        public string Contact { get; set; } = string.Empty;
        public string FatherName { get; set; } = string.Empty;
        public string Profession { get; set; } = string.Empty;
        public string Status { get; set; } = "Active";
        public string AvatarUrl { get; set; } = string.Empty;
        public bool IsNewAdmission { get; set; }
        public bool IsReEnrolled { get; set; }
        public List<DateOnly> ReEnrollDates { get; set; } = new();
        public List<SessionDaySummary> SessionSummaries { get; set; } = new();
        public List<string> CourseTitles { get; set; } = new();
        public List<string> DisplayCourseTitles { get; set; } = new();
        public int ExtraActiveCoursesCount { get; set; }

        public decimal TotalPayable { get; set; }
        public decimal TotalPaid { get; set; }
        public decimal RemainingBalance { get; set; }
        public decimal TotalRefundDue { get; set; }

        public bool HasDue => RemainingBalance > 0;
        public bool HasRefund => TotalRefundDue > 0;
        public bool IsFullyPaid => !HasDue && !HasRefund;
    }
}
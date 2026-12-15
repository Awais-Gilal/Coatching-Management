using CoatchingManagement.Models;
using CoatchingManagement.Services;
using Microsoft.AspNetCore.Components;

namespace CoatchingManagement.Components.Pages.Students
{
    public partial class Students : ComponentBase
    {
        [Inject] private IStudentService StudentService { get; set; } = default!;
        [Inject] private AlertService AlertService { get; set; } = default!;
        [Inject] private NavigationManager NavigationManager { get; set; } = default!;

        private List<StudentDirectoryRow> AllStudents { get; set; } = new();

        private bool isLoading = true;
        private string activeTab = "ALL";
        private string searchQuery = string.Empty;
        private string selectedCourseFilter = "ALL";

        protected override async Task OnInitializedAsync()
        {
            await LoadStudentsAsync();
        }

        private async Task LoadStudentsAsync()
        {
            isLoading = true;
            var result = await StudentService.GetAllStudentsAsync();
            if (result.Success && result.Data is not null)
            {
                var now = DateTime.Now;
                AllStudents = result.Data.Select(s => MapToDirectoryRow(s, now)).ToList();
            }
            else
            {
                AlertService.Show(result.Message ?? "Failed to load students directory.", "alert-danger");
            }
            isLoading = false;
        }

        private static StudentDirectoryRow MapToDirectoryRow(Student s, DateTime now)
        {
            var allLedgers = s.Enrollments
                .SelectMany(e => e.EnrollmentSessions)
                .Where(es => es.StudentFeeLedger is not null)
                .SelectMany(es => es.StudentFeeLedger!)
                .ToList();

            decimal totalPayable = allLedgers.Sum(l => l.TotalAmount);
            decimal totalPaid = allLedgers.SelectMany(l => l.FeeTransactions).Sum(t => t.AmountPaid);

            var courses = s.Enrollments
                .Where(e => e.Course is not null)
                .Select(e => e.Course.CourseName)
                .Distinct()
                .ToList();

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
                CourseTitles = courses,
                TotalPayable = totalPayable,
                TotalPaid = totalPaid
            };
        }

        private IEnumerable<string> AvailableCourses => AllStudents
            .SelectMany(s => s.CourseTitles)
            .Distinct()
            .OrderBy(c => c);

        private IEnumerable<StudentDirectoryRow> FilteredStudents => AllStudents.Where(st =>
        {
            if (activeTab == "ACTIVE" && !string.Equals(st.Status, "Active", StringComparison.OrdinalIgnoreCase))
                return false;
            if (activeTab == "INACTIVE" && !string.Equals(st.Status, "Inactive", StringComparison.OrdinalIgnoreCase))
                return false;
            if (activeTab == "DEFAULTERS" && st.IsFullyPaid)
                return false;
            if (activeTab == "NEW" && !st.IsNewAdmission)
                return false;

            if (selectedCourseFilter != "ALL" && !st.CourseTitles.Contains(selectedCourseFilter))
                return false;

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

        private int TotalRegisteredCount => AllStudents.Count;
        private int ActiveStudentsCount => AllStudents.Count(s => string.Equals(s.Status, "Active", StringComparison.OrdinalIgnoreCase));
        private int InactiveStudentsCount => AllStudents.Count(s => string.Equals(s.Status, "Inactive", StringComparison.OrdinalIgnoreCase));
        private int NewAdmissionsCount => AllStudents.Count(s => s.IsNewAdmission);
        private int DueStudentsCount => AllStudents.Count(s => !s.IsFullyPaid);
        private decimal TotalDueAmount => AllStudents.Sum(s => s.RemainingBalance);
        private decimal TotalCollectedRevenue => AllStudents.Sum(s => s.TotalPaid);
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
        public List<string> CourseTitles { get; set; } = new();

        public decimal TotalPayable { get; set; }
        public decimal TotalPaid { get; set; }
        public decimal RemainingBalance => Math.Max(0, TotalPayable - TotalPaid);
        public bool IsFullyPaid => RemainingBalance == 0;
    }
}
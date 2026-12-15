using CoatchingManagement.Services;
using Microsoft.AspNetCore.Components;

namespace CoatchingManagement.Components.Pages.Students
{
    public partial class StudentDetails : ComponentBase
    {
        [Parameter] public string StudentId { get; set; } = string.Empty;

        [Inject] private AlertService AlertService { get; set; } = default!;
        [Inject] private NavigationManager NavigationManager { get; set; } = default!;

        // Preview Role & Permission State
        private string previewRole = "Admin";
        private bool employeeFullHistoryPermitted = false;

        private bool IsAdminView => string.Equals(previewRole, "Admin", StringComparison.OrdinalIgnoreCase);
        private bool CanViewFullFeeHistory => IsAdminView || employeeFullHistoryPermitted;

        private StudentProfileVm Student { get; set; } = new();
        private List<LedgerItemVm> AllLedgers { get; set; } = new();
        private List<ReceiptItemVm> AllTransactions { get; set; } = new();
        private List<CatalogCourseOption> AvailableCatalogCourses { get; set; } = new();

        private string selectedLedgerCourseFilter = "ALL";

        // Manage / Edit Enrolled Course Modal State
        private bool showManageCourseModal;
        private EnrolledCourseCardVm? managingCourse;
        private string editCourseStatus = "Active";
        private decimal editCourseMonthlyFee;
        private decimal editCourseDiscount;
        private string editCourseRemarks = string.Empty;

        // Collect Fee Modal State
        private bool showCollectFeeModal;
        private int selectedLedgerIdForPayment;
        private decimal collectAmountPaid;
        private string collectPaymentMethod = "Cash";
        private string collectRemarks = string.Empty;

        // Enroll New Course Modal State
        private bool showEnrollModal;
        private string enrollCourseId = string.Empty;
        private decimal enrollDiscount;
        private decimal enrollInitialPaid;
        private string enrollPaymentMethod = "Cash";

        // Receipt Modal State
        private bool showReceiptModal;
        private LedgerItemVm? selectedReceiptLedger;

        // Delete Student Modal State
        private bool showDeleteModal;

        protected override void OnInitialized()
        {
            LoadSampleStudentUiData();
        }

        private void SetPreviewMode(string role, bool hasFullHistoryPermission)
        {
            previewRole = role;
            employeeFullHistoryPermitted = hasFullHistoryPermission;
        }

        // Employee Rule: Current Month + Previous Month + Any Unpaid/Partial Dues
        private IEnumerable<LedgerItemVm> CourseFilteredLedgers =>
            selectedLedgerCourseFilter == "ALL"
                ? AllLedgers
                : AllLedgers.Where(l => l.CourseId == selectedLedgerCourseFilter);

        private List<LedgerItemVm> VisibleLedgers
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
                        if (l.RemainingDue > 0) return true;
                        var ledgerMonth = new DateOnly(l.FeeYear, l.FeeMonth, 1);
                        return ledgerMonth >= previousMonthStart;
                    })
                    .OrderByDescending(l => l.FeeYear)
                    .ThenByDescending(l => l.FeeMonth)
                    .ThenByDescending(l => l.LedgerId)
                    .ToList();
            }
        }

        private int HiddenOlderPaidCount => CourseFilteredLedgers.Count() - VisibleLedgers.Count;

        private decimal VisibleNetPayable => VisibleLedgers.Sum(l => l.NetAmount);
        private decimal VisibleTotalDiscount => VisibleLedgers.Sum(l => l.DiscountAmount);
        private decimal VisibleTotalPaid => VisibleLedgers.Sum(l => l.AmountPaid);
        private decimal VisibleRemainingDue => VisibleLedgers.Sum(l => l.RemainingDue);

        private List<ReceiptItemVm> VisibleTransactions
        {
            get
            {
                var visibleLedgerIds = VisibleLedgers.Select(l => l.LedgerId).ToHashSet();
                return AllTransactions
                    .Where(t => visibleLedgerIds.Contains(t.LedgerId))
                    .OrderByDescending(t => t.ReceiptId)
                    .ToList();
            }
        }

        private decimal SelectedLedgerDue =>
            AllLedgers.FirstOrDefault(l => l.LedgerId == selectedLedgerIdForPayment)?.RemainingDue ?? 0m;

        // =========================================================================
        // MANAGE / EDIT ENROLLED COURSE WORKFLOW
        // =========================================================================
        private void OpenManageCourseModal(EnrolledCourseCardVm course)
        {
            managingCourse = course;
            editCourseStatus = course.SessionStatus;
            editCourseMonthlyFee = course.MonthlyFee;
            editCourseDiscount = course.TotalDiscount;
            editCourseRemarks = course.StatusRemarks;
            showManageCourseModal = true;
        }

        private void SaveManageCoursePrototype()
        {
            if (managingCourse is null) return;

            decimal discountDelta = editCourseDiscount - managingCourse.TotalDiscount;
            managingCourse.SessionStatus = editCourseStatus;
            managingCourse.MonthlyFee = Math.Max(0, editCourseMonthlyFee);
            managingCourse.TotalDiscount = Math.Max(0, editCourseDiscount);
            managingCourse.TotalBilled = Math.Max(managingCourse.TotalPaid, managingCourse.TotalBilled - discountDelta);
            managingCourse.StatusRemarks = editCourseRemarks.Trim();

            showManageCourseModal = false;
            AlertService.Show($"Updated '{managingCourse.CourseTitle}' ({editCourseStatus}).", "alert-success");
            managingCourse = null;
        }

        private static string GetEnrollmentStatusBadgeCss(string status) => status switch
        {
            "Active" => "text-[10px] font-bold px-2.5 py-0.5 rounded-full bg-emerald-50 text-emerald-700 border border-emerald-200",
            "Disabled" => "text-[10px] font-bold px-2.5 py-0.5 rounded-full bg-amber-50 text-amber-700 border border-amber-200",
            "Completed" => "text-[10px] font-bold px-2.5 py-0.5 rounded-full bg-indigo-50 text-indigo-700 border border-indigo-200",
            "Cancelled" => "text-[10px] font-bold px-2.5 py-0.5 rounded-full bg-rose-50 text-rose-700 border border-rose-200",
            _ => "text-[10px] font-bold px-2.5 py-0.5 rounded-full bg-slate-100 text-slate-600 border border-slate-200"
        };

        // =========================================================================
        // COLLECT FEE WORKFLOW
        // =========================================================================
        private void OpenCollectFeeModal()
        {
            var firstDue = AllLedgers.FirstOrDefault(l => l.RemainingDue > 0) ?? AllLedgers.FirstOrDefault();
            selectedLedgerIdForPayment = firstDue?.LedgerId ?? 0;
            collectAmountPaid = firstDue?.RemainingDue ?? 0m;
            collectPaymentMethod = "Cash";
            collectRemarks = string.Empty;
            showCollectFeeModal = true;
        }

        private void OnPaymentLedgerChanged()
        {
            collectAmountPaid = SelectedLedgerDue;
        }

        private void SubmitCollectFeePrototype()
        {
            var ledger = AllLedgers.FirstOrDefault(l => l.LedgerId == selectedLedgerIdForPayment);
            if (ledger is null || collectAmountPaid <= 0)
            {
                AlertService.Show("Please enter a valid payment amount greater than zero.", "alert-warning");
                return;
            }

            if (collectAmountPaid > ledger.RemainingDue)
            {
                AlertService.Show($"Amount cannot exceed remaining due (PKR {ledger.RemainingDue:N0}).", "alert-danger");
                return;
            }

            ledger.AmountPaid += collectAmountPaid;

            var enr = Student.Enrollments.FirstOrDefault(e => e.CourseId == ledger.CourseId);
            if (enr is not null)
                enr.TotalPaid += collectAmountPaid;

            AllTransactions.Add(new ReceiptItemVm
            {
                ReceiptId = AllTransactions.Count + 101,
                ReceiptNo = $"RCP-{DateTime.Now:yyyy}-{Random.Shared.Next(1000, 9999)}",
                LedgerId = ledger.LedgerId,
                CourseTitle = ledger.CourseTitle,
                PaymentMethod = collectPaymentMethod,
                AmountPaid = collectAmountPaid,
                PaymentDateDisplay = DateTime.Now.ToString("dd MMM yyyy")
            });

            showCollectFeeModal = false;
            AlertService.Show($"PKR {collectAmountPaid:N0} collected for {ledger.MonthLabel} ({ledger.CourseTitle}).", "alert-success");
        }

        // =========================================================================
        // ENROLL COURSE WORKFLOW
        // =========================================================================
        private void OpenEnrollCourseModal()
        {
            var first = AvailableCatalogCourses.FirstOrDefault();
            enrollCourseId = first?.CourseId ?? string.Empty;
            enrollDiscount = 0;
            enrollInitialPaid = 0;
            enrollPaymentMethod = "Cash";
            showEnrollModal = true;
        }

        private void SubmitEnrollCoursePrototype()
        {
            var catalog = AvailableCatalogCourses.FirstOrDefault(c => c.CourseId == enrollCourseId);
            if (catalog is null) return;

            if (Student.Enrollments.Any(e => e.CourseId == catalog.CourseId && e.SessionStatus == "Active"))
            {
                AlertService.Show($"Student is already actively enrolled in {catalog.CourseTitle}.", "alert-warning");
                return;
            }

            decimal netAdmission = Math.Max(0, catalog.AdmissionFee - enrollDiscount);
            decimal paid = Math.Min(netAdmission, Math.Max(0, enrollInitialPaid));

            Student.Enrollments.Add(new EnrolledCourseCardVm
            {
                CourseId = catalog.CourseId,
                CourseTitle = catalog.CourseTitle,
                MonthlyFee = catalog.MonthlyFee,
                StartDateDisplay = DateTime.Now.ToString("dd MMM yyyy"),
                SessionStatus = "Active",
                TotalBilled = netAdmission,
                TotalDiscount = enrollDiscount,
                TotalPaid = paid
            });

            int newLedgerId = (AllLedgers.MaxBy(l => l.LedgerId)?.LedgerId ?? 10) + 1;
            AllLedgers.Add(new LedgerItemVm
            {
                LedgerId = newLedgerId,
                CourseId = catalog.CourseId,
                CourseTitle = catalog.CourseTitle,
                Head = "Admission Fee",
                FeeYear = DateTime.Now.Year,
                FeeMonth = DateTime.Now.Month,
                MonthLabel = DateTime.Now.ToString("MMM yyyy"),
                NetAmount = netAdmission,
                DiscountAmount = enrollDiscount,
                AmountPaid = paid
            });

            if (paid > 0)
            {
                AllTransactions.Add(new ReceiptItemVm
                {
                    ReceiptId = AllTransactions.Count + 101,
                    ReceiptNo = $"RCP-{DateTime.Now:yyyy}-{Random.Shared.Next(1000, 9999)}",
                    LedgerId = newLedgerId,
                    CourseTitle = catalog.CourseTitle,
                    PaymentMethod = enrollPaymentMethod,
                    AmountPaid = paid,
                    PaymentDateDisplay = DateTime.Now.ToString("dd MMM yyyy")
                });
            }

            showEnrollModal = false;
            AlertService.Show($"Enrolled in {catalog.CourseTitle} successfully.", "alert-success");
        }

        private void OpenReceiptModal(LedgerItemVm ledger)
        {
            selectedReceiptLedger = ledger;
            showReceiptModal = true;
        }

        private void OpenLatestSlipModal()
        {
            var target = VisibleLedgers.FirstOrDefault();
            if (target is not null)
                OpenReceiptModal(target);
        }

        private void HandleEditPlaceholderClick()
        {
            AlertService.Show("Dedicated Edit Student page will be connected in the next step.", "alert-info");
        }

        private void ConfirmDeletePrototype()
        {
            showDeleteModal = false;
            AlertService.Show($"Student {Student.StudentName} ({StudentId}) deleted (UI preview).", "alert-success");
            NavigationManager.NavigateTo("students");
        }

        private void CloseModals()
        {
            showManageCourseModal = false;
            managingCourse = null;
            showCollectFeeModal = false;
            showEnrollModal = false;
            showReceiptModal = false;
            showDeleteModal = false;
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

        private void LoadSampleStudentUiData()
        {
            var now = DateTime.Now;
            var m0 = now;
            var m1 = now.AddMonths(-1);
            var m2 = now.AddMonths(-2);
            var m3 = now.AddMonths(-3);

            Student = new StudentProfileVm
            {
                StudentName = "Mohammad Ali Gilal",
                FatherName = "Muhammad Sheeraz",
                Gender = "Male",
                Caste = "Gilal",
                DobDisplay = "12 Oct 2006 (20y)",
                FormB = "41201-7654321-1",
                FatherCNIC = "41201-1122334-5",
                Contact = "03031234567",
                FatherContact = "03009876543",
                Email = "mohammad.ali@example.pk",
                Religion = "Islam",
                Profession = "CS Undergrad",
                Address = "Near National Bank, Radhan Station, District Dadu",
                Status = "Active",
                Enrollments = new List<EnrolledCourseCardVm>
                {
                    new()
                    {
                        CourseId = "CRS-CS-101",
                        CourseTitle = "Computer Science & Programming",
                        MonthlyFee = 3000,
                        StartDateDisplay = m3.ToString("05 MMM yyyy"),
                        SessionStatus = "Active",
                        TotalBilled = 15000,
                        TotalDiscount = 1000,
                        TotalPaid = 12000
                    },
                    new()
                    {
                        CourseId = "CRS-NET-102",
                        CourseTitle = "Computer Communication & Networking",
                        MonthlyFee = 2500,
                        StartDateDisplay = m1.ToString("10 MMM yyyy"),
                        SessionStatus = "Active",
                        TotalBilled = 8000,
                        TotalDiscount = 0,
                        TotalPaid = 8000
                    }
                }
            };

            AllLedgers = new List<LedgerItemVm>
            {
                new() { LedgerId = 1, CourseId = "CRS-CS-101", CourseTitle = "Computer Science & Programming", Head = "Admission Fee", FeeYear = m3.Year, FeeMonth = m3.Month, MonthLabel = m3.ToString("MMM yyyy"), NetAmount = 6000, DiscountAmount = 1000, AmountPaid = 6000 },
                new() { LedgerId = 2, CourseId = "CRS-CS-101", CourseTitle = "Computer Science & Programming", Head = "Monthly Fee", FeeYear = m2.Year, FeeMonth = m2.Month, MonthLabel = m2.ToString("MMM yyyy"), NetAmount = 3000, DiscountAmount = 0, AmountPaid = 3000 },
                new() { LedgerId = 3, CourseId = "CRS-CS-101", CourseTitle = "Computer Science & Programming", Head = "Monthly Fee", FeeYear = m1.Year, FeeMonth = m1.Month, MonthLabel = m1.ToString("MMM yyyy"), NetAmount = 3000, DiscountAmount = 0, AmountPaid = 3000 },
                new() { LedgerId = 4, CourseId = "CRS-CS-101", CourseTitle = "Computer Science & Programming", Head = "Monthly Fee", FeeYear = m0.Year, FeeMonth = m0.Month, MonthLabel = m0.ToString("MMM yyyy"), NetAmount = 3000, DiscountAmount = 0, AmountPaid = 0 },
                new() { LedgerId = 5, CourseId = "CRS-NET-102", CourseTitle = "Computer Communication & Networking", Head = "Admission Fee", FeeYear = m1.Year, FeeMonth = m1.Month, MonthLabel = m1.ToString("MMM yyyy"), NetAmount = 5500, DiscountAmount = 0, AmountPaid = 5500 },
                new() { LedgerId = 6, CourseId = "CRS-NET-102", CourseTitle = "Computer Communication & Networking", Head = "Monthly Fee", FeeYear = m0.Year, FeeMonth = m0.Month, MonthLabel = m0.ToString("MMM yyyy"), NetAmount = 2500, DiscountAmount = 0, AmountPaid = 2500 }
            };

            AllTransactions = new List<ReceiptItemVm>
            {
                new() { ReceiptId = 101, ReceiptNo = "RCP-2026-0412", LedgerId = 1, CourseTitle = "Computer Science & Programming", PaymentMethod = "Cash", AmountPaid = 6000, PaymentDateDisplay = m3.ToString("05 MMM yyyy") },
                new() { ReceiptId = 102, ReceiptNo = "RCP-2026-0519", LedgerId = 2, CourseTitle = "Computer Science & Programming", PaymentMethod = "JazzCash", AmountPaid = 3000, PaymentDateDisplay = m2.ToString("07 MMM yyyy") },
                new() { ReceiptId = 103, ReceiptNo = "RCP-2026-0634", LedgerId = 3, CourseTitle = "Computer Science & Programming", PaymentMethod = "Cash", AmountPaid = 3000, PaymentDateDisplay = m1.ToString("06 MMM yyyy") },
                new() { ReceiptId = 104, ReceiptNo = "RCP-2026-0640", LedgerId = 5, CourseTitle = "Computer Communication & Networking", PaymentMethod = "Bank Transfer", AmountPaid = 5500, PaymentDateDisplay = m1.ToString("10 MMM yyyy") },
                new() { ReceiptId = 105, ReceiptNo = "RCP-2026-0718", LedgerId = 6, CourseTitle = "Computer Communication & Networking", PaymentMethod = "Easypaisa", AmountPaid = 2500, PaymentDateDisplay = m0.ToString("04 MMM yyyy") }
            };

            AvailableCatalogCourses = new List<CatalogCourseOption>
            {
                new() { CourseId = "CRS-DB-201", CourseTitle = "Database Systems & SQL Server", AdmissionFee = 6000, MonthlyFee = 2500 },
                new() { CourseId = "CRS-WEB-202", CourseTitle = "Full-Stack .NET & Blazor Development", AdmissionFee = 8000, MonthlyFee = 3500 },
                new() { CourseId = "CRS-SEC-203", CourseTitle = "Cyber Security Fundamentals", AdmissionFee = 7000, MonthlyFee = 3000 }
            };
        }
    }

    public sealed class StudentProfileVm
    {
        public string StudentName { get; set; } = string.Empty;
        public string FatherName { get; set; } = string.Empty;
        public string Gender { get; set; } = string.Empty;
        public string Caste { get; set; } = string.Empty;
        public string DobDisplay { get; set; } = string.Empty;
        public string FormB { get; set; } = string.Empty;
        public string FatherCNIC { get; set; } = string.Empty;
        public string Contact { get; set; } = string.Empty;
        public string FatherContact { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Religion { get; set; } = string.Empty;
        public string Profession { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string Status { get; set; } = "Active";
        public List<EnrolledCourseCardVm> Enrollments { get; set; } = new();
    }

    public sealed class EnrolledCourseCardVm
    {
        public string CourseId { get; set; } = string.Empty;
        public string CourseTitle { get; set; } = string.Empty;
        public decimal MonthlyFee { get; set; }
        public string StartDateDisplay { get; set; } = string.Empty;
        public string SessionStatus { get; set; } = "Active";
        public string StatusRemarks { get; set; } = string.Empty;
        public decimal TotalBilled { get; set; }
        public decimal TotalDiscount { get; set; }
        public decimal TotalPaid { get; set; }
        public decimal NetPayable => Math.Max(0, TotalBilled);
        public decimal RemainingBalance => Math.Max(0, NetPayable - TotalPaid);
    }

    public sealed class LedgerItemVm
    {
        public int LedgerId { get; set; }
        public string CourseId { get; set; } = string.Empty;
        public string CourseTitle { get; set; } = string.Empty;
        public string Head { get; set; } = string.Empty;
        public int FeeYear { get; set; }
        public int FeeMonth { get; set; }
        public string MonthLabel { get; set; } = string.Empty;
        public decimal NetAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal AmountPaid { get; set; }
        public decimal RemainingDue => Math.Max(0, NetAmount - AmountPaid);
    }

    public sealed class ReceiptItemVm
    {
        public int ReceiptId { get; set; }
        public string ReceiptNo { get; set; } = string.Empty;
        public int LedgerId { get; set; }
        public string CourseTitle { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = string.Empty;
        public decimal AmountPaid { get; set; }
        public string PaymentDateDisplay { get; set; } = string.Empty;
    }

    public sealed class CatalogCourseOption
    {
        public string CourseId { get; set; } = string.Empty;
        public string CourseTitle { get; set; } = string.Empty;
        public decimal AdmissionFee { get; set; }
        public decimal MonthlyFee { get; set; }
    }
}
namespace CoatchingManagement.Models
{
    public class EnrollmentSession
    {
        public int SessionId { get; set; }

        public int KeyYear { get; set; }
        public int KeyMon { get; set; }
        public int KeyNo { get; set; }
        public string CourseId { get; set; } = string.Empty;

        public DateOnly StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public string? Status { get; set; } = "Active";
        public string? LeavingReason { get; set; }
        public string? Notes { get; set; }

        public Enrollment Enrollment { get; set; } = null!;
        public List<StudentFeeLedger> StudentFeeLedger { get; set; } = new();
    }
}

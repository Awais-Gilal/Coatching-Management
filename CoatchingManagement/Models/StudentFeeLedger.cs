namespace CoatchingManagement.Models
{
    public class StudentFeeLedger
    {
        public int FeeLedgerId { get; set; }
        public int? SessionId { get; set; }
        public int FeeMonth { get; set; }
        public int FeeYear { get; set; }
        public decimal TotalAmount { get; set; }

        public string StudentFullName { get; set; } = string.Empty;
        public string CourseFullName { get; set; } = string.Empty;
        public string Head { get; set; } = string.Empty;

        public DateOnly CreatedAt { get; set; } = DateOnly.FromDateTime(DateTime.Now);

        public EnrollmentSession EnrollmentSession { get; set; } = null!;
        public List<FeeTransaction> FeeTransactions = new();
    }
}

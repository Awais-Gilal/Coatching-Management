namespace CoatchingManagement.Models
{
    public class StudentFeeLedger
    {
        public int FeeLedgerId { get; set; } //PK
        public int? SessionId { get; set; } //Fk
        public int FeeMonth { get; set; } 
        public int FeeYear { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal DiscountAmount { get; set; } = 0;

        public string StudentFullName { get; set; } = string.Empty;
        public string CourseFullName { get; set; } = string.Empty;
        public string Head { get; set; } = string.Empty;

        public DateOnly CreatedAt { get; set; } = DateOnly.FromDateTime(DateTime.Now);
        public string? CreatedByUserId { get; set; } = null;
        public string? CreatedByName { get; set; } = null;


        public EnrollmentSession EnrollmentSession { get; set; } = null!;
        public List<FeeTransaction> FeeTransactions { get; set; } = new();
    }
}

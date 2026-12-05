namespace CoatchingManagement.Models
{
    public class StudentFeeLedger
    {
        public int SessionId { get; set; }
        public int FeeMonth { get; set; }
        public int FeeYear { get; set; }
        public decimal TotalAmount { get; set; }
        public DateOnly CreatedAt { get; set; } = DateOnly.FromDateTime(DateTime.Now);

        public EnrollmentSession EnrollmentSession { get; set; } = null!;
    }
}

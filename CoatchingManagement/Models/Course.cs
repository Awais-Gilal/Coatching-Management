namespace CoatchingManagement.Models
{
    public class Course
    {
        public string CourseId { get; set; } = String.Empty;
        public string? CourseName { get; set; }
        public double? MonthlyFee { get; set; }
        public double? AdmissionFee { get; set; }
        public string Status { get; set; } = "Active";
        public DateOnly AddedAt { get; set; } = DateOnly.FromDateTime(DateTime.Now);
    }
}

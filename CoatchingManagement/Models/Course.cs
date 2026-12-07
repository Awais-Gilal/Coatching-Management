namespace CoatchingManagement.Models
{
    public class Course
    {
        public string CourseId { get; set; } = String.Empty;
        public string CourseName { get; set; } = String.Empty;
        public decimal MonthlyFee { get; set; }
        public decimal AdmissionFee { get; set; }
        public string Status { get; set; } = "Active";
        public DateOnly AddedAt { get; set; } = DateOnly.FromDateTime(DateTime.Now);

        public List<Enrollment> Enrollments { get; set; } = new();
    }
}

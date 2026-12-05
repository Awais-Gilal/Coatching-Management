namespace CoatchingManagement.Models
{
    public class Course
    {
        public string CourseId { get; set; } = String.Empty;
        public string CourseName { get; set; } = String.Empty;
        public double MonthlyFee { get; set; }
        public double AdmissionFee { get; set; }
        public string Status { get; set; } = "Active";
        public DateOnly AddedAt { get; set; } = DateOnly.FromDateTime(DateTime.Now);

        public List<Enrollment> Enrollments { get; set; } = new();
    }
}

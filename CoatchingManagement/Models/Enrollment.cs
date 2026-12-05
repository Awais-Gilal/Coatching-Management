namespace CoatchingManagement.Models
{
    public class Enrollment
    {
        // primary Keys
        public int KeyYear { get; set; }
        public int KeyMon { get; set; }
        public int KeyNo { get; set; }
        public string CourseId { get; set; } = string.Empty;

        //Additional Info
        public string? CompCode { get; set; } //This will be id of the student.
        public DateOnly EntryDate { get; set; } = DateOnly.FromDateTime(DateTime.Now);
        
        //Leaving Information
        public string? CertNo { get; set; } // Often alphanumeric (e.g., "ADM-2026-001") // This will go to enrollment field.
        
        //Relation Information
        public Student Student { get; set; } = null!;
        public Course Course { get; set; } = null!;

        public List<EnrollmentSession> EnrollmentSessions { get; set; } = new List<EnrollmentSession>();
    }
}

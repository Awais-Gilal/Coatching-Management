namespace CoatchingManagement.Models
{
    public class Enrollment
    {
        public int Id { get; set; }
        public string? CertNo { get; set; } // Often alphanumeric (e.g., "ADM-2026-001") // This will go to enrollment field.
        public string? CompCode { get; set; } //This will be id of the student.
        public DateOnly EntryDate { get; set; } = DateOnly.FromDateTime(DateTime.Now);
        public DateOnly? StartDate { get; set; }

        //Relation Information
        public int StudentId { get; set; }
        public Student Student { get; set; } = null!;

        public string CourseId { get; set; } = string.Empty;
        public Course Course { get; set; } = null!;

        //Leaving Information
        public string Status { get; set; } = "Active"; //After leaving status will be Cancled, or Completing course status will be Certified 
        public DateOnly? LeavingDate { get; set; }
        public string? LeavingReason { get; set; }
        public string? Notes { get; set; }
    }
}

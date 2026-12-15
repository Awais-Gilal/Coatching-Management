using CoatchingManagement.Identity;

namespace CoatchingManagement.Models
{
    public class Enrollment
    {
        // Primary Keys
        public int KeyYear { get; set; }
        public int KeyMon { get; set; }
        public int KeyNo { get; set; }
        public string CourseId { get; set; } = string.Empty;

        // Additional Info
        public string? CompCode { get; set; }
        public DateOnly EntryDate { get; set; } = DateOnly.FromDateTime(DateTime.Now);

        // Leaving Information
        public string? CertNo { get; set; }

        public string? CreatedByUserId { get; set; } = null;
        public ApplicationUser? CreatedByUser { get; set; } = null;
        public string? UpdatedByUserId { get; set; } = null;
        public ApplicationUser? UpdatedByUser { get; set; } = null;
        public string? CreatedByName { get; set; }

        // Relation Information
        public Student Student { get; set; } = null!;
        public Course Course { get; set; } = null!;

        public List<EnrollmentSession> EnrollmentSessions { get; set; } = new List<EnrollmentSession>();
    }
}
using CoatchingManagement.Identity;
using CoatchingManagement.Services.Helpers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CoatchingManagement.Models
{
    public class Student
    {
        public int KeyYear { get; set; } 
        public int KeyMon { get; set; }
        public int KeyNo { get; set; }
        
        [NotMapped]
        public string StudentId { get => StudentIdHelper.FormatStudentId(KeyYear,KeyMon,KeyNo); } 

        public string StudentName { get; set; } = string.Empty;
        public string Gender { get; set; } = string.Empty;
        public string Caste { get; set; } = string.Empty;
        public string? FormB { get; set; }
        public DateOnly? DOB { get; set; }
        public string? Religion { get; set; }
        public string? Email { get; set; }
        public string? Contact { get; set; }

        public string? ProfilePicture { get; set; }

        //Guardians Details
        public string? FatherName { get; set; }
        public string? FatherCNIC { get; set; } // String to hold dashes/formatting (e.g., "42101-XXXXXXX-X")
        
        public string? FatherContact { get; set; }
        public string? Address { get; set; }
        public string? Profession { get; set; }

        //Metadata
        public string? CreatedByUserId { get; set; } = null;
        public ApplicationUser? CreatedByUser { get; set; } = null;
        public string? CreatedByName { get; set; } = null;
        public string? UpdatedByUserId { get; set; } = null;
        public ApplicationUser? UpdatedByUser { get; set; } = null;
        public string? UpdatedByName { get; set; } = null;
        
        public DateOnly? UpdatedDate { get; set; } = DateOnly.FromDateTime(DateTime.Now);
        public string Status { get; set; } = "Active";
        public DateTime? EntryDate { get; set; } = DateTime.Now;
        public List<Enrollment> Enrollments { get; set; } = new List<Enrollment>();
    }
}

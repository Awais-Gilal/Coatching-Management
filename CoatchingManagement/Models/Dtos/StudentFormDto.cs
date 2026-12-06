using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components.Forms;
namespace CoatchingManagement.Models.Dtos
{
    public class StudentFormDto
    {
        // Formatted String ID for UI: "DwRdh-2026-10-04"
        public string FormattedStdId { get; set; } = string.Empty;

        [Required(ErrorMessage = "Student Name is required.")]
        [StringLength(50, ErrorMessage = "Student Name can not exceed 50 characters.")]
        public string StudentName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please select a gender.")]
        [StringLength(50, ErrorMessage = "Gender value is invalid.")]
        public string Gender { get; set; } = string.Empty;

        [StringLength(50)]
        public string Caste { get; set; } = string.Empty;

        [StringLength(50)]
        public string? FormB { get; set; }

        public DateOnly? DOB { get; set; }

        [StringLength(50)]
        public string? Religion { get; set; }

        [EmailAddress(ErrorMessage = "Invalid email address format.")]
        [StringLength(50)]
        public string? Email { get; set; }

        [StringLength(50)]
        public string? Contact { get; set; }

        [StringLength(50)]
        public string Status { get; set; } = "Active";

        public DateTime? EntryDate { get; set; } = DateTime.Now;

        public IBrowserFile? ProfilePicture { get; set; }

        // Guardian Details
        [StringLength(50)]
        public string? FatherName { get; set; }

        [StringLength(50)]
        public string? FatherCNIC { get; set; }

        [StringLength(20)]
        public string? FatherContact { get; set; }

        [StringLength(250)]
        public string? Address { get; set; }

        [StringLength(50)]
        public string? Profession { get; set; }

        public DateOnly UpdatedDate { get; set; }
        
        
        // Other Enollment Data 
        public string? CourseId { get; set; }
        public decimal? AdmissionFee { get; set; }
        public decimal? Discount { get; set; }
        public decimal? TotalAmount { get; set; }
        public decimal? PaidAmount { get; set; }
    }
}

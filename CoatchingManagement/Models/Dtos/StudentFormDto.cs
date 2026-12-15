using CoatchingManagement.Data;
using Microsoft.AspNetCore.Components.Forms;

namespace CoatchingManagement.Models.Dtos
{
    public class AddStudentFormDto
    {
        public string StudentName { get; set; } = string.Empty;
        public string Gender { get; set; } = string.Empty;
        public string Caste { get; set; } = string.Empty;
        public string? FormB { get; set; }
        public DateOnly? DOB { get; set; }
        public string? Religion { get; set; } = MaxLengths.Religions[0];
        public string? Email { get; set; }
        public string Contact { get; set; } = string.Empty;
        public string FatherName { get; set; } = string.Empty;
        public string? FatherCNIC { get; set; }
        public string? FatherContact { get; set; }
        public string? Address { get; set; }
        public string? Profession { get; set; }
        public string Status { get; set; } = MaxLengths.StudentStatuses[0];

        // Enrollment & Admission Fee
        public string CourseId { get; set; } = string.Empty;
        public decimal AdmissionFeePaid { get; set; } = 0;
        public decimal AdmissionDiscount { get; set; } = 0;
        public string PaymentMethod { get; set; } = MaxLengths.PaymentMethods[0];
        public string? PaymentRemarks { get; set; }

        // Blazor Browser File
        public IBrowserFile? ProfilePicture { get; set; }
    }

    public class UpdateStudentFormDto
    {
        public int KeyYear { get; set; }
        public int KeyMon { get; set; }
        public int KeyNo { get; set; }
        public string FormattedStudentId { get; set; } = string.Empty;

        public string StudentName { get; set; } = string.Empty;
        public string Gender { get; set; } = string.Empty;
        public string Caste { get; set; } = string.Empty;
        public string? FormB { get; set; }
        public DateOnly? DOB { get; set; }
        public string? Religion { get; set; } = MaxLengths.Religions[0];
        public string? Email { get; set; }
        public string Contact { get; set; } = string.Empty;
        public string FatherName { get; set; } = string.Empty;
        public string? FatherCNIC { get; set; }
        public string? FatherContact { get; set; }
        public string? Address { get; set; }
        public string? Profession { get; set; }
        public string Status { get; set; } = MaxLengths.StudentStatuses[0];

        public string? ExistingProfilePicture { get; set; }
        public bool RemoveExistingImage { get; set; } = false;
        public IBrowserFile? NewProfilePicture { get; set; }
    }
}
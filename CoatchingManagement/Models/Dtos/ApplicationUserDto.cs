using Microsoft.AspNetCore.Components.Forms;

namespace CoatchingManagement.Models.Dtos
{
    public class ApplicationUserDto
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string SecurityQuestion { get; set; } = string.Empty;
        public string SecurityAnswer { get; set; } = string.Empty;
        public IBrowserFile? ProfilePicture { get; set; }
        public string? AppPassword { get; set; }
        public bool IsProfileCompleted { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
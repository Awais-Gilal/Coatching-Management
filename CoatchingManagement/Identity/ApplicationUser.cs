using Microsoft.AspNetCore.Identity;

namespace CoatchingManagement.Identity;

public sealed class ApplicationUser : IdentityUser
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string SecurityQuestion { get; set; } = string.Empty;
    public string SecurityAnswer { get; set; } = string.Empty;
    public string ProfilePicture { get; set; } = string.Empty;
    public string? AppPassword { get; set; }
    public bool IsProfileCompleted { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
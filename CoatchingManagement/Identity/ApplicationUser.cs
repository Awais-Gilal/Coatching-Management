using Microsoft.AspNetCore.Identity;

namespace CoatchingManagement.Identity;

public sealed class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string SecurityQuestion { get; set; } = string.Empty;

    public string SecurityAnswerHash { get; set; } = string.Empty;

    public string SecurityAnswer { get; set; } = string.Empty;

    public byte[]? ProfilePicture { get; set; }

    public string ProfilePictureContentType { get; set; } = "image/jpeg";

    public string? ProfilePicturePath { get; set; }

    public string? AppPassword { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
using System.ComponentModel.DataAnnotations;
using CoatchingManagement.Identity;
using CoatchingManagement.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CoatchingManagement.Pages.Account;

[Authorize]
public sealed class CompleteProfileModel(
    UserManager<ApplicationUser> userManager,
    IFileService fileService) : PageModel
{
    [BindProperty]
    public CompleteProfileInput Input { get; set; } = new();

    [BindProperty]
    public IFormFile? ProfileImage { get; set; }

    public IReadOnlyList<string> Questions => SecurityQuestions.All;

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return LocalRedirect(Url.Content("~/account/login"));
        }

        if (user.IsProfileCompleted)
        {
            return LocalRedirect(Url.Content("~/dashboard"));
        }

        Input = new CompleteProfileInput
        {
            FirstName = user.FirstName,
            LastName = user.LastName,
            SecurityQuestion = user.SecurityQuestion,
            SecurityAnswer = user.SecurityAnswer
        };

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return LocalRedirect(Url.Content("~/account/login"));
        }

        if (ProfileImage is null || ProfileImage.Length == 0)
        {
            ModelState.AddModelError(nameof(ProfileImage), "Profile picture is required.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        await using var stream = ProfileImage!.OpenReadStream();
        var uploadResult = await fileService.SaveImageAsync(stream, ProfileImage.FileName, "users");
        if (!uploadResult.Success || string.IsNullOrWhiteSpace(uploadResult.Data))
        {
            ModelState.AddModelError(nameof(ProfileImage), uploadResult.Message);
            return Page();
        }

        // Agar pehle koi picture thi to delete karein
        if (!string.IsNullOrWhiteSpace(user.ProfilePicture))
        {
            fileService.DeleteFile(user.ProfilePicture);
        }

        user.FirstName = Input.FirstName.Trim();
        user.LastName = Input.LastName.Trim();
        user.SecurityQuestion = Input.SecurityQuestion.Trim();
        user.SecurityAnswer = Input.SecurityAnswer.Trim();
        user.ProfilePicture = uploadResult.Data;
        user.IsProfileCompleted = true;

        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            foreach (var error in updateResult.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return Page();
        }

        TempData["AlertMessage"] = "Profile completed successfully!";
        TempData["AlertTheme"] = "theme-success";

        return LocalRedirect(Url.Content("~/dashboard"));
    }

    public sealed class CompleteProfileInput
    {
        [Required(ErrorMessage = "First name is required."), StringLength(50)]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Last name is required."), StringLength(50)]
        public string LastName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please select a security question.")]
        public string SecurityQuestion { get; set; } = string.Empty;

        [Required(ErrorMessage = "Security answer is required."), StringLength(200)]
        public string SecurityAnswer { get; set; } = string.Empty;
    }
}
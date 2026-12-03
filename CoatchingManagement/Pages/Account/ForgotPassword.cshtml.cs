using System.ComponentModel.DataAnnotations;
using CoatchingManagement.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CoatchingManagement.Pages.Account;

[AllowAnonymous]
public sealed class ForgotPasswordModel(UserManager<ApplicationUser> userManager) : PageModel
{
    [BindProperty]
    public ForgotPasswordInput Input { get; set; } = new();

    public bool IsEmailVerified { get; private set; }

    public string LoadedSecurityQuestion { get; private set; } = string.Empty;

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect(Url.Content("~/dashboard"));
        }

        return Page();
    }

    public async Task<IActionResult> OnPostFindEmailAsync()
    {
        ModelState.Clear();

        var email = Input.Email?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(email) || !new EmailAddressAttribute().IsValid(email))
        {
            ModelState.AddModelError("Input.Email", "Please enter a valid email address.");
            return Page();
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            ModelState.AddModelError("Input.Email", "No account found with this email address.");
            return Page();
        }

        if (string.IsNullOrWhiteSpace(user.SecurityQuestion) ||
            (string.IsNullOrWhiteSpace(user.SecurityAnswerHash) && string.IsNullOrWhiteSpace(user.SecurityAnswer)))
        {
            ModelState.AddModelError(string.Empty, "Security question is not configured for this account. Please contact your administrator.");
            return Page();
        }

        Input.Email = user.Email ?? email;
        LoadedSecurityQuestion = user.SecurityQuestion;
        IsEmailVerified = true;

        return Page();
    }

    public async Task<IActionResult> OnPostResetPasswordAsync()
    {
        var email = Input.Email?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(email))
        {
            ModelState.AddModelError("Input.Email", "Email address is required.");
            return Page();
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            ModelState.AddModelError("Input.Email", "No account found with this email address.");
            return Page();
        }

        if (string.IsNullOrWhiteSpace(user.SecurityQuestion) ||
            (string.IsNullOrWhiteSpace(user.SecurityAnswerHash) && string.IsNullOrWhiteSpace(user.SecurityAnswer)))
        {
            ModelState.AddModelError(string.Empty, "Security question is not configured for this account. Please contact your administrator.");
            return Page();
        }

        IsEmailVerified = true;
        LoadedSecurityQuestion = user.SecurityQuestion;

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var normalizedInputAnswer = NormalizeAnswer(Input.SecurityAnswer);
        var isAnswerValid = false;

        if (!string.IsNullOrWhiteSpace(user.SecurityAnswerHash))
        {
            var verifyResult = userManager.PasswordHasher.VerifyHashedPassword(user, user.SecurityAnswerHash, normalizedInputAnswer);
            isAnswerValid = verifyResult is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
        }
        else if (!string.IsNullOrWhiteSpace(user.SecurityAnswer))
        {
            isAnswerValid = string.Equals(NormalizeAnswer(user.SecurityAnswer), normalizedInputAnswer, StringComparison.Ordinal);
        }

        if (!isAnswerValid)
        {
            ModelState.AddModelError("Input.SecurityAnswer", "Incorrect security answer.");
            return Page();
        }

        var resetToken = await userManager.GeneratePasswordResetTokenAsync(user);
        var resetResult = await userManager.ResetPasswordAsync(user, resetToken, Input.NewPassword);
        if (!resetResult.Succeeded)
        {
            foreach (var error in resetResult.Errors)
            {
                ModelState.AddModelError("Input.NewPassword", error.Description);
            }
            return Page();
        }

        return LocalRedirect(Url.Content("~/account/login?reset=1"));
    }

    private static string NormalizeAnswer(string answer) => answer.Trim().ToUpperInvariant();

    public sealed class ForgotPasswordInput
    {
        [Required, EmailAddress, StringLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required, StringLength(200, MinimumLength = 1)]
        public string SecurityAnswer { get; set; } = string.Empty;

        [Required, MinLength(10), DataType(DataType.Password)]
        public string NewPassword { get; set; } = string.Empty;

        [Required, Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match."), DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
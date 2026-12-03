using System.ComponentModel.DataAnnotations;
using CoatchingManagement.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CoatchingManagement.Pages.Account;

[AllowAnonymous]
public sealed class RegisterModel(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager) : PageModel
{
    [BindProperty]
    public RegisterInput Input { get; set; } = new();

    public bool IsFirstRun { get; private set; }

    public IReadOnlyList<string> Questions => SecurityQuestions.All;

    public async Task<IActionResult> OnGetAsync()
    {
        IsFirstRun = !await userManager.Users.AnyAsync();

        if (!IsFirstRun && !User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect(Url.Content("~/account/login"));
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var userCount = await userManager.Users.CountAsync();
        if (userCount > 0 && !User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect(Url.Content("~/account/login"));
        }

        IsFirstRun = userCount == 0;

        if (!SecurityQuestions.All.Contains(Input.SecurityQuestion))
        {
            ModelState.AddModelError("Input.SecurityQuestion", "Select a valid security question.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var existingUser = await userManager.FindByEmailAsync(Input.Email);
        if (existingUser is not null)
        {
            ModelState.AddModelError("Input.Email", "This email address is already registered.");
            return Page();
        }

        var user = new ApplicationUser
        {
            UserName = Input.Email,
            Email = Input.Email,
            DisplayName = Input.DisplayName.Trim(),
            SecurityQuestion = Input.SecurityQuestion,
            SecurityAnswer = Input.SecurityAnswer.Trim()
        };
        user.SecurityAnswerHash = userManager.PasswordHasher.HashPassword(user, NormalizeAnswer(Input.SecurityAnswer));

        var createResult = await userManager.CreateAsync(user, Input.Password);
        if (!createResult.Succeeded)
        {
            AddErrors(createResult);
            return Page();
        }

        var role = IsFirstRun ? IdentityRoles.Admin : IdentityRoles.Employee;
        var roleResult = await userManager.AddToRoleAsync(user, role);
        if (!roleResult.Succeeded)
        {
            await userManager.DeleteAsync(user);
            AddErrors(roleResult);
            return Page();
        }

        await signInManager.SignInAsync(user, isPersistent: false);

        return LocalRedirect(Url.Content(IsFirstRun ? "~/dashboard" : "~/"));
    }

    private void AddErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            if (error.Code.Contains("Email", StringComparison.OrdinalIgnoreCase) ||
                error.Code.Contains("UserName", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("Input.Email", error.Description);
            }
            else if (error.Code.Contains("Password", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("Input.Password", error.Description);
            }
            else
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }
    }

    private static string NormalizeAnswer(string answer) => answer.Trim().ToUpperInvariant();

    public sealed class RegisterInput
    {
        [Required, StringLength(100)]
        public string DisplayName { get; set; } = string.Empty;

        [Required, EmailAddress, StringLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required, MinLength(10), DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required, Compare(nameof(Password)), DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Required]
        public string SecurityQuestion { get; set; } = string.Empty;

        [Required, StringLength(200, MinimumLength = 2), DataType(DataType.Password)]
        public string SecurityAnswer { get; set; } = string.Empty;
    }
}
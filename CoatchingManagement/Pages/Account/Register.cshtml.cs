using System.ComponentModel.DataAnnotations;
using CoatchingManagement.Data;
using CoatchingManagement.Identity;
using CoatchingManagement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CoatchingManagement.Pages.Account;

[AllowAnonymous]
public sealed class RegisterModel(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IDbContextFactory<AppDbContext> dbFactory) : PageModel
{
    [BindProperty]
    public RegisterInput Input { get; set; } = new();

    public bool IsFirstRun { get; private set; }
    public IReadOnlyList<string> Questions => SecurityQuestions.All;

    public async Task<IActionResult> OnGetAsync()
    {
        var hasAnyUser = await userManager.Users.AnyAsync();
        if (hasAnyUser)
        {
            return LocalRedirect(Url.Content("~/account/login"));
        }

        IsFirstRun = true;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var hasAnyUser = await userManager.Users.AnyAsync();
        if (hasAnyUser)
        {
            return LocalRedirect(Url.Content("~/account/login"));
        }

        IsFirstRun = true;

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var fullName = $"{Input.FirstName.Trim()} {Input.LastName.Trim()}".Trim();
        var email = Input.Email.Trim();

        var user = new ApplicationUser
        {
            FirstName = Input.FirstName.Trim(),
            LastName = Input.LastName.Trim(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            SecurityQuestion = Input.SecurityQuestion.Trim(),
            SecurityAnswer = Input.SecurityAnswer.Trim(),
            IsProfileCompleted = false,
            CreatedAt = DateTime.Now
        };

        var createResult = await userManager.CreateAsync(user, Input.Password);
        if (!createResult.Succeeded)
        {
            foreach (var error in createResult.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return Page();
        }

        await userManager.AddToRoleAsync(user, IdentityRoles.Admin);

        // Save registration history
        await using (var db = await dbFactory.CreateDbContextAsync())
        {
            db.UserAuditLogs.Add(new UserAuditLog
            {
                ActionType = "UserRegistered",
                Description = $"First-time Admin account registered for {fullName} ({email}).",
                TargetUserId = user.Id,
                TargetUserName = fullName,
                TargetUserEmail = email,
                PerformedByUserId = user.Id,
                PerformedByName = $"{fullName} (Self)",
                NewValue = IdentityRoles.Admin,
                CreatedAt = DateTime.Now
            });
            await db.SaveChangesAsync();
        }

        await signInManager.SignInAsync(user, isPersistent: false);

        TempData["AlertMessage"] = "Admin account created successfully!";
        TempData["AlertTheme"] = "alert-success";

        return LocalRedirect(Url.Content("~/dashboard"));
    }

    public sealed class RegisterInput
    {
        [Required(ErrorMessage = "First name is required."), StringLength(50)]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Last name is required."), StringLength(50)]
        public string LastName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email address is required."), EmailAddress, StringLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required."), MinLength(5), DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required, Compare(nameof(Password), ErrorMessage = "Passwords do not match."), DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please select a security question.")]
        public string SecurityQuestion { get; set; } = string.Empty;

        [Required(ErrorMessage = "Security answer is required."), StringLength(200)]
        public string SecurityAnswer { get; set; } = string.Empty;
    }
}
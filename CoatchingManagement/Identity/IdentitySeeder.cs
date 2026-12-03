using CoatchingManagement.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CoatchingManagement.Identity;

public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await database.Database.MigrateAsync();

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { IdentityRoles.Admin, IdentityRoles.Employee })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(role));
                EnsureSuccess(result, $"Could not create the {role} role");
            }
        }

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        // Check if any users exist
        var userCount = await userManager.Users.CountAsync();

        // Only seed admin if no users exist in the database
        if (userCount > 0)
        {
            return;
        }

        var adminEmail = configuration["InitialAdmin:Email"];
        var adminPassword = configuration["InitialAdmin:Password"];

        // If configuration is missing, skip seeding and allow first-run registration
        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            return;
        }

        var admin = new ApplicationUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            FirstName = configuration["InitialAdmin:DisplayName"] ?? "Administrator",
            EmailConfirmed = true
        };
        var createResult = await userManager.CreateAsync(admin, adminPassword);
        EnsureSuccess(createResult, "Could not create the configured initial administrator");

        if (!await userManager.IsInRoleAsync(admin, IdentityRoles.Admin))
        {
            var roleResult = await userManager.AddToRoleAsync(admin, IdentityRoles.Admin);
            EnsureSuccess(roleResult, "Could not assign the configured initial administrator role");
        }
    }

    private static void EnsureSuccess(IdentityResult result, string message)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(error => error.Description));
            throw new InvalidOperationException($"{message}: {errors}");
        }
    }
}


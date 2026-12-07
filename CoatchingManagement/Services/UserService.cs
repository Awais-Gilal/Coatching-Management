using CoatchingManagement.Data;
using CoatchingManagement.Identity;
using CoatchingManagement.Services.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CoatchingManagement.Services;

public class UserService : IUserService
{
    private readonly IDbContextFactory<AppDbContext> _contextFactory;
    private readonly UserManager<ApplicationUser> _userManager;

    public UserService(
        IDbContextFactory<AppDbContext> contextFactory,
        UserManager<ApplicationUser> userManager)
    {
        _contextFactory = contextFactory;
        _userManager = userManager;
    }

    public async Task<ApplicationUser?> GetUserByIdAsync(string userId)
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        return await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
    }

    public async Task<ApplicationUser?> GetUserByEmailAsync(string email)
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        var normalized = email.Trim().ToUpperInvariant();
        return await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.NormalizedEmail == normalized);
    }

    public async Task<List<ApplicationUser>> GetAllUsersAsync()
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        return await db.Users.AsNoTracking().OrderByDescending(u => u.CreatedAt).ToListAsync();
    }

    public async Task<List<ApplicationUser>> GetUsersByRoleAsync(string role)
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        var roleEntity = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Name == role);
        if (roleEntity is null) return new List<ApplicationUser>();

        var userIds = await db.UserRoles
            .Where(ur => ur.RoleId == roleEntity.Id)
            .Select(ur => ur.UserId)
            .ToListAsync();

        return await db.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToListAsync();
    }

    public async Task<int> GetTotalUsersAsync()
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        return await db.Users.CountAsync();
    }

    public async Task<int> GetTotalAdminsAsync()
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        var roleEntity = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Name == IdentityRoles.Admin);
        if (roleEntity is null) return 0;

        return await db.UserRoles.CountAsync(ur => ur.RoleId == roleEntity.Id);
    }

    public async Task<int> GetTotalEmployeesAsync()
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        var roleEntity = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Name == IdentityRoles.Employee);
        if (roleEntity is null) return 0;

        return await db.UserRoles.CountAsync(ur => ur.RoleId == roleEntity.Id);
    }

    public async Task<ServiceResult<ApplicationUser>> CreateBasicUserAsync(
        string firstName,
        string lastName,
        string email,
        string password,
        string role)
    {
        var user = new ApplicationUser
        {
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            UserName = email.Trim(),
            Email = email.Trim(),
            EmailConfirmed = true,
            IsProfileCompleted = false,
            CreatedAt = DateTime.Now
        };

        var createResult = await _userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
            return ServiceResult<ApplicationUser>.Fail(errors);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, role);
        if (!roleResult.Succeeded)
        {
            var errors = string.Join("; ", roleResult.Errors.Select(e => e.Description));
            return ServiceResult<ApplicationUser>.Fail(errors);
        }

        return ServiceResult<ApplicationUser>.Ok(user, "User account created successfully.");
    }

    public async Task<bool> UpdateUserAsync(ApplicationUser user)
    {
        var existing = await _userManager.FindByIdAsync(user.Id);
        if (existing is null) return false;

        existing.FirstName = user.FirstName;
        existing.LastName = user.LastName;
        existing.Email = user.Email;
        existing.UserName = user.Email;
        existing.PhoneNumber = user.PhoneNumber;
        existing.ProfilePicture = user.ProfilePicture;
        existing.IsProfileCompleted = user.IsProfileCompleted;

        var result = await _userManager.UpdateAsync(existing);
        return result.Succeeded;
    }

    public async Task<bool> DeleteUserAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null) return false;

        var result = await _userManager.DeleteAsync(user);
        return result.Succeeded;
    }

    public async Task<bool> UpdateUserRoleAsync(string userId, string role)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null) return false;

        var currentRoles = await _userManager.GetRolesAsync(user);
        var removeResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
        if (!removeResult.Succeeded) return false;

        var addResult = await _userManager.AddToRoleAsync(user, role);
        return addResult.Succeeded;
    }
}
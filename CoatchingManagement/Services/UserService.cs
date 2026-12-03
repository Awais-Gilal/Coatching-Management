using CoatchingManagement.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CoatchingManagement.Services;

public class UserService : IUserService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public UserService(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager)
    {
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task<ApplicationUser?> GetUserByIdAsync(string userId)
    {
        return await _userManager.FindByIdAsync(userId);
    }

    public async Task<ApplicationUser?> GetUserByEmailAsync(string email)
    {
        return await _userManager.FindByEmailAsync(email);
    }

    public async Task<List<ApplicationUser>> GetAllUsersAsync()
    {
        return await _userManager.Users.ToListAsync();
    }

    public async Task<List<ApplicationUser>> GetUsersByRoleAsync(string role)
    {
        return await _userManager.GetUsersInRoleAsync(role) as List<ApplicationUser> ?? 
               new List<ApplicationUser>();
    }

    public async Task<int> GetTotalUsersAsync()
    {
        return await _userManager.Users.CountAsync();
    }

    public async Task<int> GetTotalAdminsAsync()
    {
        return (await _userManager.GetUsersInRoleAsync(IdentityRoles.Admin)).Count;
    }

    public async Task<int> GetTotalEmployeesAsync()
    {
        return (await _userManager.GetUsersInRoleAsync(IdentityRoles.Employee)).Count;
    }

    public async Task<bool> UpdateUserAsync(ApplicationUser user)
    {
        var result = await _userManager.UpdateAsync(user);
        return result.Succeeded;
    }

    public async Task<bool> DeleteUserAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return false;

        var result = await _userManager.DeleteAsync(user);
        return result.Succeeded;
    }

    public async Task<bool> UpdateUserRoleAsync(string userId, string role)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return false;

        // Remove from all roles
        var currentRoles = await _userManager.GetRolesAsync(user);
        var removeResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
        if (!removeResult.Succeeded)
            return false;

        // Add to new role
        var addResult = await _userManager.AddToRoleAsync(user, role);
        return addResult.Succeeded;
    }
}

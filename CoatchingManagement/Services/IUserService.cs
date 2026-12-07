using CoatchingManagement.Identity;
using CoatchingManagement.Services.Results;

namespace CoatchingManagement.Services;

public interface IUserService
{
    Task<ApplicationUser?> GetUserByIdAsync(string userId);
    Task<ApplicationUser?> GetUserByEmailAsync(string email);
    Task<List<ApplicationUser>> GetAllUsersAsync();
    Task<List<ApplicationUser>> GetUsersByRoleAsync(string role);
    Task<int> GetTotalUsersAsync();
    Task<int> GetTotalAdminsAsync();
    Task<int> GetTotalEmployeesAsync();
    Task<ServiceResult<ApplicationUser>> CreateBasicUserAsync(string firstName, string lastName, string email, string password, string role);
    Task<bool> UpdateUserAsync(ApplicationUser user);
    Task<bool> DeleteUserAsync(string userId);
    Task<bool> UpdateUserRoleAsync(string userId, string role);
}
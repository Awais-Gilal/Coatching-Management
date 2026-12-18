namespace CoatchingManagement.Services
{
    public interface ISettingsService
    {
        Task<int> GetSessionReopenWindowDaysAsync();
        Task<(bool Success, string Message)> UpdateSessionReopenWindowDaysAsync(int days);
        Task<int> GetSessionDeleteWindowDaysAsync();
        Task<(bool Success, string Message)> UpdateSessionDeleteWindowDaysAsync(int days);
    }
}
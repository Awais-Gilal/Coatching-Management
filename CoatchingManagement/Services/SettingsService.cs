using CoatchingManagement.Data;
using CoatchingManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace CoatchingManagement.Services
{
    public class SettingsService : ISettingsService
    {
        public const string SessionReopenWindowDaysKey = "SessionReopenWindowDays";
        public const int DefaultSessionReopenWindowDays = 15;

        private readonly IDbContextFactory<AppDbContext> _dbFactory;

        public SettingsService(IDbContextFactory<AppDbContext> dbFactory)
        {
            _dbFactory = dbFactory;
        }

        public async Task<int> GetSessionReopenWindowDaysAsync()
        {
            await using var db = await _dbFactory.CreateDbContextAsync();

            var setting = await db.SystemSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SettingKey == SessionReopenWindowDaysKey);

            if (setting is not null && int.TryParse(setting.SettingValue, out int days) && days >= 0)
                return days;

            return DefaultSessionReopenWindowDays;
        }

        public async Task<(bool Success, string Message)> UpdateSessionReopenWindowDaysAsync(int days)
        {
            if (days < 0)
                return (false, "Reopen window days cannot be negative.");

            await using var db = await _dbFactory.CreateDbContextAsync();

            var setting = await db.SystemSettings
                .FirstOrDefaultAsync(s => s.SettingKey == SessionReopenWindowDaysKey);

            if (setting is null)
            {
                setting = new SystemSetting
                {
                    SettingKey = SessionReopenWindowDaysKey,
                    SettingValue = days.ToString(),
                    Description = "Maximum days after closing a session during which it can be re-opened or edited.",
                    UpdatedAt = DateTime.Now
                };
                db.SystemSettings.Add(setting);
            }
            else
            {
                setting.SettingValue = days.ToString();
                setting.UpdatedAt = DateTime.Now;
            }

            await db.SaveChangesAsync();
            return (true, $"Session reopen window updated to {days} day(s).");
        }
    }
}
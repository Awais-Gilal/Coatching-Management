using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoatchingManagement.Models
{
    public class SystemSetting
    {
        public int Id { get; set; }
        public string SettingKey { get; set; } = string.Empty;
        public string SettingValue { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }

}
namespace CoatchingManagement.Models.Configuration
{
    public class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
    {
        public void Configure(EntityTypeBuilder<SystemSetting> builder)
        {
            builder.HasKey(x => x.Id);

            builder.Property(x => x.SettingKey)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.SettingValue)
                .IsRequired()
                .HasMaxLength(200);

            builder.Property(x => x.Description)
                .HasMaxLength(300);

            builder.HasIndex(x => x.SettingKey)
                .IsUnique();

            builder.HasData(new SystemSetting
            {
                Id = 1,
                SettingKey = "SessionReopenWindowDays",
                SettingValue = "15",
                Description = "Maximum days after closing a session during which it can be re-opened or edited.",
                UpdatedAt = new DateTime(2026, 12, 18)
            });
        }
    }
}
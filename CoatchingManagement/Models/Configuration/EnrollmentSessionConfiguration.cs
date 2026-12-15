using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoatchingManagement.Models.Configuration
{
    public class EnrollmentSessionConfiguration : IEntityTypeConfiguration<EnrollmentSession>
    {
        public void Configure(EntityTypeBuilder<EnrollmentSession> builder)
        {
            builder.HasKey(x => x.SessionId);
            builder.Property(x => x.SessionId)
                .ValueGeneratedOnAdd();

            builder.Property(x => x.CourseId)
                .IsRequired()
                .HasMaxLength(15);
            
            builder.Property(x => x.StartDate)
                .IsRequired();

            builder.Property(x => x.Status)
                .HasDefaultValue("Active")
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(x => x.CreatedByUserId).IsRequired(false).HasMaxLength(450);
            builder.Property(x => x.CreatedByName).IsRequired(false).HasMaxLength(100);
            builder.Property(x => x.ClosedByUserId).IsRequired(false).HasMaxLength(450);
            builder.Property(x => x.ClosedByName).IsRequired(false).HasMaxLength(100);

            builder.HasOne(s => s.CreatedByUser)
                .WithMany()
                .HasForeignKey(s => s.CreatedByUserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(s => s.UpdatedByUser)
                .WithMany()
                .HasForeignKey(s => s.UpdatedByUserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(s => s.ClosedByUser)
                .WithMany()
                .HasForeignKey(s => s.ClosedByUserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(e => e.Enrollment)
                .WithMany(e => e.EnrollmentSessions)
                .HasForeignKey(e => new { e.KeyYear, e.KeyMon, e.KeyNo, e.CourseId })
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}

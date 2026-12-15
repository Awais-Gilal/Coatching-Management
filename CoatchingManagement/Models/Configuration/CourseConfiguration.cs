using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoatchingManagement.Models.Configuration
{
    public class CourseConfiguration : IEntityTypeConfiguration<Course>
    {
        public void Configure(EntityTypeBuilder<Course> builder)
        {
            builder.HasKey(x => x.CourseId);

            builder.Property(x => x.CourseId)
                .IsRequired()
                .HasMaxLength(15);

            builder.Property(x => x.CourseName)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.Status)
                .HasDefaultValue("Active")
                .IsRequired();

            builder.Property(x => x.MonthlyFee)
                .HasPrecision(18, 2)
                .IsRequired();

            builder.Property(x => x.AdmissionFee)
                .HasPrecision(18, 2)
                .IsRequired();

            builder.Property(x => x.AddedAt)
                .IsRequired();

            builder.Property(x => x.CreatedByUserId).IsRequired(false).HasMaxLength(450);
            builder.Property(x => x.UpdatedByUserId).IsRequired(false).HasMaxLength(450);
            builder.Property(x => x.CreatedByName).IsRequired(false).HasMaxLength(100);

            builder.HasOne(s => s.CreatedByUser)
                .WithMany()
                .HasForeignKey(s => s.CreatedByUserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(s => s.UpdatedByUser)
                .WithMany()
                .HasForeignKey(s => s.UpdatedByUserId)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
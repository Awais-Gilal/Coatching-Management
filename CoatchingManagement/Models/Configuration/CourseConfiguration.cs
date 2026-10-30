using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoatchingManagement.Models.Configuration
{
    public class CourseConfiguration :IEntityTypeConfiguration<Course>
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
                .IsRequired();
            
            builder.Property(x => x.AdmissionFee)
                .IsRequired();

            builder.Property(x => x.AddedAt)
                .HasDefaultValueSql("CAST(GETDATE() AS DATE)");
        }
    }
}

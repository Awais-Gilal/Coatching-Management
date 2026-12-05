using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace CoatchingManagement.Models.Configuration
{
    public class EnrollmentConfiguration : IEntityTypeConfiguration<Enrollment>
    {
        public void Configure(EntityTypeBuilder<Enrollment> builder)
        {
            builder.HasKey(x => new { x.KeyYear, x.KeyMon, x.KeyNo, x.CourseId });
            
            builder.Property(x => x.CompCode)
                .IsRequired(false)
                .HasMaxLength(100);

            builder.Property(x => x.EntryDate)
                .HasDefaultValueSql("CAST(GETDATE() AS DATE)");
            
            
            builder.HasOne(e => e.Student)
                .WithMany(s => s.Enrollments)
                .HasForeignKey(e => new { e.KeyYear, e.KeyMon, e.KeyNo })
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(e => e.Course)
                .WithMany(s => s.Enrollments)
                .HasForeignKey(e => e.CourseId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}

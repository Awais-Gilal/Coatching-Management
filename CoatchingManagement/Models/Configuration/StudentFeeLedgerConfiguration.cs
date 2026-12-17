using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace CoatchingManagement.Models.Configuration
{
    public class StudentFeeLedgerConfiguration : IEntityTypeConfiguration<StudentFeeLedger>
    {
        public void Configure(EntityTypeBuilder<StudentFeeLedger> builder)
        {
            builder.HasKey(x => x.FeeLedgerId);
            builder.Property(x => x.FeeLedgerId).ValueGeneratedOnAdd();
            builder.HasIndex(x => new { x.SessionId, x.FeeMonth, x.FeeYear, x.Head }).IsUnique().HasFilter("[SessionId] IS NOT NULL");
            builder.Property(x => x.StudentFullName).IsRequired().HasMaxLength(100);
            builder.Property(x => x.CourseFullName).IsRequired().HasMaxLength(100);
            builder.Property(x => x.Head).IsRequired().HasMaxLength(50);
            builder.Property(x => x.TotalAmount).HasColumnType("decimal(18,2)").IsRequired();
            builder.Property(x => x.CreatedAt).IsRequired();
            builder.Property(x => x.DiscountAmount).HasColumnType("decimal(18,2)").HasDefaultValue(0m);
            builder.Property(x => x.CreatedByUserId).IsRequired(false).HasMaxLength(450);
            builder.Property(x => x.CreatedByName).IsRequired(false).HasMaxLength(100);
            
            builder.HasOne(x => x.EnrollmentSession)
                .WithMany(x => x.StudentFeeLedger)
                .HasForeignKey(x => x.SessionId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);
        }
    
    }
}

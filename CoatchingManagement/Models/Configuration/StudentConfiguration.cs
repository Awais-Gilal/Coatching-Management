using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoatchingManagement.Models.Configuration
{
    public class StudentConfiguration : IEntityTypeConfiguration<Student>
    {
        public void Configure(EntityTypeBuilder<Student> builder)
        {
            builder.HasKey(s => new
            {
                s.KeyYear,
                s.KeyMon,
                s.KeyNo
            });

            builder.Property(s => s.StudentName)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(s => s.Gender)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(s => s.Caste)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(s => s.FormB)
                .HasMaxLength(100)
                .IsRequired(false);

            builder.Property(s => s.DOB)
                .IsRequired(false);

            builder.Property(s => s.ProfilePicture)
                .IsRequired(false)
                .HasMaxLength(500);

            builder.Property(s => s.Contact)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(s => s.Email)
                .IsRequired(false)
                .HasMaxLength(100);

            builder.Property(s => s.EntryDate)
                .IsRequired(false);

            builder.Property(s => s.Status)
                .HasDefaultValue("Active");

            builder.Property(s => s.FatherName)
               .IsRequired()
               .HasMaxLength(100);

            builder.Property(s => s.FatherCNIC)
                .IsRequired(false)
                .HasMaxLength(100);

            builder.Property(s => s.FatherContact)
                .IsRequired(false)
                .HasMaxLength(100);

            builder.Property(x => x.Religion)
                .IsRequired(false)
                .HasMaxLength(100)
                .HasDefaultValue("Islam");

            builder.Property(s => s.Profession)
                .IsRequired(false)
                .HasMaxLength(100);

            builder.Property(s => s.Address)
                .IsRequired(false);

            builder.HasOne(s => s.CreatedByUser)
                .WithMany()
                .HasForeignKey(s => s.CreatedByUserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(s => s.UpdatedByUser)
                .WithMany()
                .HasForeignKey(s => s.UpdatedByUserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Property(s => s.CreatedByUserId).IsRequired(false).HasMaxLength(450);
            builder.Property(s => s.CreatedByName).IsRequired(false).HasMaxLength(100);
            builder.Property(s => s.UpdatedByUserId).IsRequired(false).HasMaxLength(450);
        }
    }
}
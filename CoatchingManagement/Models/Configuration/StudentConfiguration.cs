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
                .HasMaxLength(50);


            builder.Property(s => s.Gender)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(s => s.Caste)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(s => s.FormB)
                .HasMaxLength(15)
                .IsRequired(false);


            builder.Property(s => s.DOB)
                .IsRequired(false);

            builder.Property(s => s.ProfilePicture)
                .IsRequired(false)
                .HasMaxLength(500);


            builder.Property(s => s.Contact)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(s => s.Email)
                .IsRequired(false)
                .HasMaxLength(100);

            builder.Property(s => s.EntryDate)
                .IsRequired(false)
                .HasDefaultValueSql("GETDATE()");

            builder.Property(s => s.Status)
                .HasDefaultValue("Active");

            builder.Property(s => s.FatherName)
               .IsRequired()
               .HasMaxLength(50);

            builder.Property(s => s.FatherCNIC)
                .IsRequired(false)
                .HasMaxLength(15);

            builder.Property(s => s.FatherContact)
                .IsRequired(false)
                .HasMaxLength(50);


            builder.Property(x => x.Religion)
                .IsRequired(false)
                .HasMaxLength(50)
                .HasDefaultValue("Islam");

            builder.Property(s => s.Profession)
                .IsRequired(false)
                .HasMaxLength(100);

            builder.Property(s => s.Address)
                .IsRequired(false);

        }
    }
}

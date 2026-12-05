using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace CoatchingManagement.Models.Configuration
{
    public class StudentFeeLedgerConfiguration : IEntityTypeConfiguration<StudentFeeLedger>
    {
        public void Configure(EntityTypeBuilder<StudentFeeLedger> builder)
        {
            builder.HasKey(x => new { x.SessionId, x.FeeMonth, x.FeeYear });

            builder.Property(x => x.TotalAmount)
                .HasColumnType("decimal(18,2)")
                .IsRequired();
            builder.Property(x => x.CreatedAt)
                .IsRequired();
        }
    
    }
}

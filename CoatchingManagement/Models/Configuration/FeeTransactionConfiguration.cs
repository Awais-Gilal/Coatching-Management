using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoatchingManagement.Models.Configuration
{
    public class FeeTRansactionConfiguration : IEntityTypeConfiguration<FeeTransaction>
    {
        public void Configure(EntityTypeBuilder<FeeTransaction> builder)
        {
            builder.HasKey(x => x.TransactionId);
            builder.Property(x => x.TransactionId)
                .ValueGeneratedOnAdd();
            
            builder.Property(x => x.AmountPaid)
                .HasColumnType("decimal(18,2)")
                .IsRequired();

            builder.Property(x => x.PaymentDate)
                .IsRequired();

            builder.Property(x => x.PaymentMethod)
                .HasMaxLength(50)
                .IsRequired();

            builder.Property(x => x.Remarks).HasMaxLength(200);
            builder.Property(x => x.ReceivedByUserId).IsRequired(false).HasMaxLength(450);
            builder.Property(x => x.ReceivedByName).IsRequired(false).HasMaxLength(100);

            builder.HasOne(x => x.StudentFeeLedger)
                .WithMany(x => x.FeeTransactions)
                .HasForeignKey(x => x.LedgerId)
                .OnDelete(DeleteBehavior.Cascade);

        }
    }
}

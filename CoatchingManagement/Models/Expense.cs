using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CoatchingManagement.Models
{
    public class Expense
    {
        [Key]
        public int ExpenseId { get; set; }

        [Required(ErrorMessage = "Title is required.")]
        [MaxLength(150)]
        public string Title { get; set; } = string.Empty;        // e.g. "Electricity Bill - Dec"

        [Required]
        [MaxLength(50)]
        public string Category { get; set; } = "Other";          // Rent, Electricity, Internet, Stationery, Salary, Maintenance, Other

        [Column(TypeName = "decimal(18,2)")]
        [Range(1, 100000000, ErrorMessage = "Amount must be greater than zero.")]
        public decimal Amount { get; set; }

        public DateTime ExpenseDate { get; set; } = DateTime.Now;

        [Required]
        [MaxLength(30)]
        public string PaymentMethod { get; set; } = "Cash";      // Cash, Bank / Online

        [MaxLength(500)]
        public string? Remarks { get; set; }

        [MaxLength(300)]
        public string? ReceiptPath { get; set; }

        // Audit fields
        [MaxLength(450)]
        public string RecordedByUserId { get; set; } = string.Empty;

        [MaxLength(120)]
        public string RecordedByName { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
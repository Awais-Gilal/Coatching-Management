namespace CoatchingManagement.Models
{
    public class FeeTransaction
    {
        public int TransactionId { get; set; }
        public int LedgerId { get; set; }
        public decimal AmountPaid { get; set; }
        public DateTime PaymentDate { get; set; } = DateTime.Now;
        public string PaymentMethod { get; set; } = string.Empty;
        public string Remarks { get; set; } = string.Empty;
        public StudentFeeLedger StudentFeeLedger = null!;
    }
}

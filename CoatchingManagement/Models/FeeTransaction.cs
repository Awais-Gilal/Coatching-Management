namespace CoatchingManagement.Models
{
    public class FeeTransaction
    {
        public int TransactionId { get; set; } //pk
        public int LedgerId { get; set; }  //fk
        public decimal AmountPaid { get; set; }
        public DateTime PaymentDate { get; set; } = DateTime.Now;
        public string PaymentMethod { get; set; } = string.Empty;
        public string Remarks { get; set; } = string.Empty;
        public string? ReceivedByUserId { get; set; } = null;
        public string? ReceivedByName { get; set; } = null;

        public StudentFeeLedger StudentFeeLedger { get; set; } = null!;
    }
}

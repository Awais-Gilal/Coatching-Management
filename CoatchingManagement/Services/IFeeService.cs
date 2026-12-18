using CoatchingManagement.Models;
using CoatchingManagement.Services.Results;

namespace CoatchingManagement.Services
{
    public interface IFeeService
    {
        Task<ServiceResult<StudentFeeLedger>> GenerateMonthlyFeeLedgerAsync(
            int sessionId,
            int feeMonth,
            int feeYear,
            decimal discountAmount = 0,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<int>> GenerateBulkMonthlyLedgersAsync(
            int feeMonth,
            int feeYear,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<FeeTransaction>> RecordPaymentAsync(
            int ledgerId,
            decimal amountPaid,
            string paymentMethod = "Cash",
            string? remarks = null,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<StudentFeeLedger>> UpdateLedgerDiscountAsync(
            int ledgerId,
            decimal newDiscountAmount,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<FeeTransaction>> RefundLedgerAsync(
            int ledgerId,
            decimal refundAmount,
            string paymentMethod = "Cash",
            string? remarks = null,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<FeeTransaction>> RefundTransactionAsync(
            int transactionId,
            decimal refundAmount,
            string paymentMethod = "Cash",
            string? remarks = null,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<bool>> DeleteLedgerAsync(
            int ledgerId,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<List<StudentFeeLedger>>> GetLedgersByStudentAsync(
            int keyYear,
            int keyMon,
            int keyNo,
            bool onlyUnpaid = false,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<List<StudentFeeLedger>>> GetAllLedgersAsync(
            int? feeMonth = null,
            int? feeYear = null,
            string? statusFilter = null, // "All", "Paid", "Partial", "Unpaid", "RefundDue"
            string? searchTerm = null,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<StudentFeeLedger>> GetLedgerByIdAsync(
            int ledgerId,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<List<FeeTransaction>>> GetTransactionsAsync(
            DateOnly? fromDate = null,
            DateOnly? toDate = null,
            string? receivedByUserId = null,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<bool>> DeleteTransactionAsync(
            int transactionId,
            CancellationToken cancellationToken = default);
    }
}
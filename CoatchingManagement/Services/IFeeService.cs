using CoatchingManagement.Models;
using CoatchingManagement.Services.Results;

namespace CoatchingManagement.Services
{
    public record MonthlySummaryRow(
        int Year,
        int Month,
        string MonthName,
        string MonthShort,
        decimal Billed,
        decimal Discount,
        decimal Collected,                  // Cash Flow: Actual money received in this month (by PaymentDate)
        decimal Due,                        // Remaining unpaid balance on this month's ledgers
        int PendingCount,
        decimal SettledOnLedgers = 0m,      // Total paid against this month's ledgers (regardless of payment date)
        decimal AdvanceOrCrossMonth = 0m);  // Positive = Advance/Prev dues received in this month; Negative = Paid in another month

    public record DailySummaryRow(
        int Day,
        string DateLabel,
        string DayName,
        int ReceiptsCount,
        decimal CashAmount,
        decimal OnlineAmount,
        decimal TotalAmount);

    public record CollectorSummaryRow(
        string UserId,
        string Name,
        int ReceiptsCount,
        decimal TotalCollected,
        int SharePercent,
        string? ProfilePicture);

    public record RecentReceiptRow(
        int TransactionId,
        string TxnCode,
        DateTime PaymentDate,
        string StudentName,
        string FatherName,
        string StudentId,
        string CourseName,
        string Head,
        string PaymentMethod,
        string ReceivedByUserId,
        string ReceivedByName,
        decimal AmountPaid);

    public record FeeAnalyticsSnapshot(
        int Year,
        int Month,
        MonthlySummaryRow CurrentMonth,
        MonthlySummaryRow ComparisonMonth,
        string ComparisonLabel,
        decimal GrowthPercent,
        decimal DailyAverage,
        int PeakDay,
        List<MonthlySummaryRow> YearSeries,
        List<MonthlySummaryRow> PreviousYearSeries,
        List<DailySummaryRow> DailySeries,
        List<CollectorSummaryRow> Collectors,
        List<RecentReceiptRow> RecentReceipts,
        string AnalysisMode = "monthly",
        DateTime? RangeStart = null,
        DateTime? RangeEnd = null);

    public record DefaulterStudentItem(
        string StudentId,
        int KeyYear,
        int KeyMon,
        int KeyNo,
        string StudentName,
        string Contact,
        int UnpaidMonthsCount,
        decimal TotalDueAmount,
        string OldestUnpaidMonth);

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

        Task<ServiceResult<int>> DeleteMultipleLedgersAsync(
            List<int> ledgerIds,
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
            string? statusFilter = null,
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

        Task<ServiceResult<FeeAnalyticsSnapshot>> GetFeeAnalyticsSnapshotAsync(
            int year,
            int month,
            string compareMode = "prev",
            CancellationToken cancellationToken = default);

        Task<ServiceResult<FeeAnalyticsSnapshot>> GetFeeAnalyticsSnapshotAsync(
            string analysisMode,
            int year,
            int month,
            DateTime? startTime = null,
            DateTime? endTime = null,
            string compareMode = "prev",
            CancellationToken cancellationToken = default);

        Task<ServiceResult<(int Count, decimal EstimatedTotal)>> PreviewBulkMonthlyLedgersAsync(
            int feeMonth,
            int feeYear,
            string? courseId = null,
            string feeHead = "Monthly Fee",
            CancellationToken cancellationToken = default);

        Task<ServiceResult<int>> GenerateBulkMonthlyLedgersFilteredAsync(
            int feeMonth,
            int feeYear,
            string? courseId = null,
            string feeHead = "Monthly Fee",
            CancellationToken cancellationToken = default);

        Task<ServiceResult<List<DefaulterStudentItem>>> GetDefaulterStudentsAsync(
            int unpaidMonthsThreshold,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<int>> DeactivateDefaultersAsync(
            List<string> studentIds,
            bool closeActiveSessions = true,
            string? reason = null,
            CancellationToken cancellationToken = default);
    }
}
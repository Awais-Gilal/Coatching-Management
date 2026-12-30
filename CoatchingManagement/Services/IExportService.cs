using CoatchingManagement.Components.Pages.Students;
using CoatchingManagement.Models;

namespace CoatchingManagement.Services
{
    public interface IExportService
    {
        byte[] ExportExpensesToExcel(
            int year,
            int month,
            decimal feeCollected,
            MonthlyExpenseSummary summary,
            List<Expense> expenses);

        byte[] ExportExpensesToWordA4(
            int year,
            int month,
            decimal feeCollected,
            MonthlyExpenseSummary summary,
            List<Expense> expenses);
        Task<byte[]> ExportStudentsExcelAsync(List<StudentDirectoryRow> students, string reportTitle, string filterSummary);
        Task<byte[]> ExportStudentsWordAsync(List<StudentDirectoryRow> students, string reportTitle, string filterSummary);
        Task<byte[]> ExportFeeReceiptsExcelAsync(List<RecentReceiptRow> receipts, string reportTitle, string filterSummary, decimal totalCash, decimal totalOnline);
        Task<byte[]> ExportFeeReceiptsWordAsync(List<RecentReceiptRow> receipts, string reportTitle, string filterSummary, decimal totalCash, decimal totalOnline);

        Task<byte[]> ExportCollectorSummaryExcelAsync(List<CollectorSummaryRow> collectors, string reportTitle, string filterSummary);
        Task<byte[]> ExportCollectorSummaryWordAsync(List<CollectorSummaryRow> collectors, string reportTitle, string filterSummary);

        Task<byte[]> ExportDailyBreakdownExcelAsync(List<DailySummaryRow> dailyRows, string reportTitle, string filterSummary);
        Task<byte[]> ExportYearlySummaryExcelAsync(List<MonthlySummaryRow> yearRows, int year, string reportTitle);
    }
}
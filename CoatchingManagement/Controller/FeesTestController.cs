using CoatchingManagement.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CoatchingManagement.Controller
{
    [ApiController]
    [AllowAnonymous]
    [Route("api/test/fees")]
    public class FeesTestController : ControllerBase
    {
        private readonly IFeeService _feeService;

        public FeesTestController(IFeeService feeService)
        {
            _feeService = feeService;
        }

        // 1. GET ALL LEDGERS: GET /api/test/fees/ledgers?month=1&year=2027&status=Unpaid&search=ali
        [HttpGet("ledgers")]
        public async Task<IActionResult> GetAllLedgers(
            [FromQuery] int? month = null,
            [FromQuery] int? year = null,
            [FromQuery] string? status = null,
            [FromQuery] string? search = null,
            CancellationToken cancellationToken = default)
        {
            var result = await _feeService.GetAllLedgersAsync(month, year, status, search, cancellationToken);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        // 2. GET LEDGER BY ID: GET /api/test/fees/ledgers/1
        [HttpGet("ledgers/{ledgerId:int}")]
        public async Task<IActionResult> GetLedgerById(
            int ledgerId,
            CancellationToken cancellationToken = default)
        {
            var result = await _feeService.GetLedgerByIdAsync(ledgerId, cancellationToken);
            return result.Success ? Ok(result) : NotFound(result);
        }

        // 3. GENERATE SINGLE MONTHLY LEDGER: POST /api/test/fees/ledgers/generate
        [HttpPost("ledgers/generate")]
        public async Task<IActionResult> GenerateMonthlyLedger(
            [FromBody] GenerateSingleLedgerRequest request,
            CancellationToken cancellationToken = default)
        {
            var result = await _feeService.GenerateMonthlyFeeLedgerAsync(
                sessionId: request.SessionId,
                feeMonth: request.FeeMonth,
                feeYear: request.FeeYear,
                discountAmount: request.DiscountAmount,
                cancellationToken: cancellationToken);

            return result.Success ? Ok(result) : BadRequest(result);
        }

        // 4. BULK GENERATE MONTHLY LEDGERS: POST /api/test/fees/ledgers/generate-bulk?month=1&year=2027
        [HttpPost("ledgers/generate-bulk")]
        public async Task<IActionResult> GenerateBulkLedgers(
            [FromQuery] int month,
            [FromQuery] int year,
            CancellationToken cancellationToken = default)
        {
            var result = await _feeService.GenerateBulkMonthlyLedgersAsync(month, year, cancellationToken);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        // 5. RECORD FEE PAYMENT: POST /api/test/fees/ledgers/1/pay
        [HttpPost("ledgers/{ledgerId:int}/pay")]
        public async Task<IActionResult> RecordPayment(
            int ledgerId,
            [FromBody] RecordPaymentTestRequest request,
            CancellationToken cancellationToken = default)
        {
            var result = await _feeService.RecordPaymentAsync(
                ledgerId: ledgerId,
                amountPaid: request.AmountPaid,
                paymentMethod: request.PaymentMethod,
                remarks: request.Remarks,
                cancellationToken: cancellationToken);

            return result.Success ? Ok(result) : BadRequest(result);
        }

        // 6. GET TRANSACTIONS HISTORY: GET /api/test/fees/transactions
        [HttpGet("transactions")]
        public async Task<IActionResult> GetTransactions(
            [FromQuery] DateOnly? fromDate = null,
            [FromQuery] DateOnly? toDate = null,
            [FromQuery] string? receivedByUserId = null,
            CancellationToken cancellationToken = default)
        {
            var result = await _feeService.GetTransactionsAsync(fromDate, toDate, receivedByUserId, cancellationToken);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        public sealed class GenerateSingleLedgerRequest
        {
            public int SessionId { get; set; }
            public int FeeMonth { get; set; }
            public int FeeYear { get; set; }
            public decimal DiscountAmount { get; set; } = 0;
        }

        public sealed class RecordPaymentTestRequest
        {
            public decimal AmountPaid { get; set; }
            public string PaymentMethod { get; set; } = "Cash";
            public string? Remarks { get; set; }
        }
    }
}
using CoatchingManagement.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CoatchingManagement.Controller
{
    [ApiController]
    [AllowAnonymous]
    [Route("api/test/enrollments")]
    public class EnrollmentsTestController : ControllerBase
    {
        private readonly IEnrollmentService _enrollmentService;

        public EnrollmentsTestController(IEnrollmentService enrollmentService)
        {
            _enrollmentService = enrollmentService;
        }
        
        // 1. ENROLL EXISTING STUDENT IN NEW COURSE: POST /api/test/enrollments
        [HttpPost]
        //[Consumes("multipart/form-data")]
        public async Task<IActionResult> EnrollStudent(
            [FromBody] EnrollStudentTestRequest request,
            CancellationToken cancellationToken = default)
        {
            var result = await _enrollmentService.EnrollStudentByFormattedIdAsync(
                formattedStudentId: request.FormattedStudentId,
                courseId: request.CourseId,
                admissionFeePaid: request.AdmissionFeePaid,
                admissionDiscount: request.AdmissionDiscount,
                paymentMethod: request.PaymentMethod,
                paymentRemarks: request.PaymentRemarks,
                sessionNotes: request.SessionNotes,
                cancellationToken: cancellationToken);

            return result.Success ? Ok(result) : BadRequest(result);
        }

        // 2. CLOSE / LEAVE / COMPLETE SESSION: POST /api/test/enrollments/sessions/1/close
        [HttpPost("sessions/{sessionId:int}/close")]
        public async Task<IActionResult> CloseSession(
            int sessionId,
            [FromBody] CloseSessionTestRequest request,
            CancellationToken cancellationToken = default)
        {
            var result = await _enrollmentService.CloseSessionAsync(
                sessionId: sessionId,
                closingStatus: request.ClosingStatus,
                leavingReason: request.LeavingReason,
                certNo: request.CertNo,
                notes: request.Notes,
                cancellationToken: cancellationToken);

            return result.Success ? Ok(result) : BadRequest(result);
        }

        // 3. GET SESSION DETAILS: GET /api/test/enrollments/sessions/1
        [HttpGet("sessions/{sessionId:int}")]
        public async Task<IActionResult> GetSession(
            int sessionId,
            CancellationToken cancellationToken = default)
        {
            var result = await _enrollmentService.GetSessionByIdAsync(sessionId, cancellationToken);
            return result.Success ? Ok(result) : NotFound(result);
        }

        public sealed class EnrollStudentTestRequest
        {
            public string FormattedStudentId { get; set; } = string.Empty; // e.g. "STU-2026-1201"
            public string CourseId { get; set; } = string.Empty;
            public decimal AdmissionFeePaid { get; set; } = 0;
            public decimal AdmissionDiscount { get; set; } = 0;
            public string PaymentMethod { get; set; } = "Cash";
            public string? PaymentRemarks { get; set; }
            public string? SessionNotes { get; set; }
        }

        public sealed class CloseSessionTestRequest
        {
            public string ClosingStatus { get; set; } = "Left"; // "Left" or "Completed"
            public string? LeavingReason { get; set; }
            public string? CertNo { get; set; }
            public string? Notes { get; set; }
        }
    }
}
using CoatchingManagement.Models;
using CoatchingManagement.Services.Results;

namespace CoatchingManagement.Services
{
    public interface IEnrollmentService
    {
        Task<ServiceResult<EnrollmentSession>> EnrollStudentInCourseAsync(
            int keyYear,
            int keyMon,
            int keyNo,
            string courseId,
            decimal admissionFeePaid = 0,
            decimal admissionDiscount = 0,
            string paymentMethod = "Cash",
            string? paymentRemarks = null,
            string? sessionNotes = null,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<EnrollmentSession>> EnrollStudentByFormattedIdAsync(
            string formattedStudentId,
            string courseId,
            decimal admissionFeePaid = 0,
            decimal admissionDiscount = 0,
            string paymentMethod = "Cash",
            string? paymentRemarks = null,
            string? sessionNotes = null,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<EnrollmentSession>> CloseSessionAsync(
            int sessionId,
            string closingStatus = "Left",
            string? leavingReason = null,
            string? certNo = null,
            string? notes = null,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<EnrollmentSession>> ReopenSessionAsync(
            int sessionId,
            string? reason = null,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<EnrollmentSession>> UpdateSessionStatusAsync(
            int sessionId,
            string newStatus,
            string? reason = null,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<Enrollment>> UpdateEnrollmentMetaAsync(
            int keyYear,
            int keyMon,
            int keyNo,
            string courseId,
            string? certNo,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<Enrollment>> UpdateEnrollmentMetaCourseAsync(
            int keyYear,
            int keyMon,
            int keyNo,
            string courseId,
            string updatedCourseId,
            bool updateLedgerCourseNames = true,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<List<Enrollment>>> GetEnrollmentsByStudentAsync(
            int keyYear,
            int keyMon,
            int keyNo,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<EnrollmentSession>> GetSessionByIdAsync(
            int sessionId,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<bool>> DeleteSessionAsync(int sessionId);
    }
}
//// CoatchingManagement/Services/Interfaces/IStudentService.cs
//using CoatchingManagement.Models;
//using CoatchingManagement.Services.Results;

//namespace CoatchingManagement.Services
//{
//    public interface IStudentService
//    {
//        Task<ServiceResult<Student>> AddStudentAsync(
//            Student student,
//            string courseId,
//            decimal admissionFeePaid = 0,
//            decimal monthlyFeePaid = 0,
//            string paymentMethod = "Cash",
//            string? paymentRemarks = null,
//            Stream? imageStream = null,
//            string? imageFileName = null,
//            CancellationToken cancellationToken = default);

//        Task<ServiceResult<Student>> UpdateStudentAsync(
//            Student student,
//            Stream? newImageStream = null,
//            string? newImageFileName = null,
//            bool removeExistingImage = false,
//            CancellationToken cancellationToken = default);

//        Task<ServiceResult<bool>> DeleteStudentAsync(
//            int keyYear,
//            int keyMon,
//            int keyNo,
//            CancellationToken cancellationToken = default);

//        Task<ServiceResult<bool>> DeleteStudentByFormattedIdAsync(
//            string formattedStudentId,
//            CancellationToken cancellationToken = default);

//        Task<ServiceResult<List<Student>>> GetAllStudentsAsync(
//            string? statusFilter = null,
//            string? searchTerm = null,
//            CancellationToken cancellationToken = default);

//        Task<ServiceResult<Student>> GetStudentByIdAsync(
//            int keyYear,
//            int keyMon,
//            int keyNo,
//            CancellationToken cancellationToken = default);

//        Task<ServiceResult<Student>> GetStudentByFormattedIdAsync(
//            string formattedStudentId,
//            CancellationToken cancellationToken = default);
//    }
//}
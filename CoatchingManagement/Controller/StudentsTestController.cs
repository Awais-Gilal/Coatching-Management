using CoatchingManagement.Models;
using CoatchingManagement.Services;
using CoatchingManagement.Services.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CoatchingManagement.Controller
{
    [ApiController]
    [AllowAnonymous] // Temporary: bina authentication ke test karne ke liye
    [Route("api/test/students")]
    public class StudentsTestController : ControllerBase
    {
        private readonly IStudentService _studentService;

        public StudentsTestController(IStudentService studentService)
        {
            _studentService = studentService;
        }

        // 1. GET ALL: GET /api/test/students?status=Active&search=ali
        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] string? status = null,
            [FromQuery] string? search = null,
            CancellationToken cancellationToken = default)
        {
            var result = await _studentService.GetAllStudentsAsync(status, search, cancellationToken);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        // 2. GET BY FORMATTED ID: GET /api/test/students/STU-2026-1201
        [HttpGet("{formattedId}")]
        public async Task<IActionResult> GetByFormattedId(
            string formattedId,
            CancellationToken cancellationToken = default)
        {
            var result = await _studentService.GetStudentByFormattedIdAsync(formattedId, cancellationToken);
            return result.Success ? Ok(result) : NotFound(result);
        }

        // 3. ADD STUDENT (Form-Data with optional Image): POST /api/test/students
        [HttpPost]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> AddStudent(
            [FromForm] AddStudentTestRequest request,
            CancellationToken cancellationToken = default)
        {
            var student = new Student
            {
                StudentName = request.StudentName,
                Gender = request.Gender,
                Caste = request.Caste,
                FormB = request.FormB,
                DOB = request.DOB,
                Religion = request.Religion,
                Email = request.Email,
                Contact = request.Contact,
                FatherName = request.FatherName,
                FatherCNIC = request.FatherCNIC,
                FatherContact = request.FatherContact,
                Address = request.Address,
                Profession = request.Profession,
                Status = string.IsNullOrWhiteSpace(request.Status) ? "Active" : request.Status
            };

            await using var imageStream = request.ProfilePicture?.OpenReadStream();

            var result = await _studentService.AddStudentAsync(
                student: student,
                courseId: request.CourseId,
                admissionFeePaid: request.AdmissionFeePaid,
                admissionDiscount: request.AdmissionDiscount,
                paymentMethod: request.PaymentMethod,
                paymentRemarks: request.PaymentRemarks,
                imageStream: imageStream,
                imageFileName: request.ProfilePicture?.FileName,
                cancellationToken: cancellationToken);

            return result.Success ? Ok(result) : BadRequest(result);
        }

        // 4. UPDATE STUDENT (Form-Data with optional new Image / Remove flag): PUT /api/test/students/STU-2026-1201
        [HttpPut("{formattedId}")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UpdateStudent(
            string formattedId,
            [FromForm] UpdateStudentTestRequest request,
            CancellationToken cancellationToken = default)
        {
            if (!StudentIdHelper.TryParseStudentId(formattedId, out int keyYear, out int keyMon, out int keyNo))
            {
                return BadRequest(new { Success = false, Message = "Invalid Student ID format. Expected: STU-YYYY-MMNN" });
            }

            var student = new Student
            {
                KeyYear = keyYear,
                KeyMon = keyMon,
                KeyNo = keyNo,
                StudentName = request.StudentName,
                Gender = request.Gender,
                Caste = request.Caste,
                FormB = request.FormB,
                DOB = request.DOB,
                Religion = request.Religion,
                Email = request.Email,
                Contact = request.Contact,
                FatherName = request.FatherName,
                FatherCNIC = request.FatherCNIC,
                FatherContact = request.FatherContact,
                Address = request.Address,
                Profession = request.Profession,
                Status = string.IsNullOrWhiteSpace(request.Status) ? "Active" : request.Status
            };

            await using var newImageStream = request.NewProfilePicture?.OpenReadStream();

            var result = await _studentService.UpdateStudentAsync(
                student: student,
                newImageStream: newImageStream,
                newImageFileName: request.NewProfilePicture?.FileName,
                removeExistingImage: request.RemoveExistingImage,
                cancellationToken: cancellationToken);

            return result.Success ? Ok(result) : BadRequest(result);
        }

        // 5. DELETE STUDENT: DELETE /api/test/students/STU-2026-1201
        [HttpDelete("{formattedId}")]
        public async Task<IActionResult> DeleteStudent(
            string formattedId,
            CancellationToken cancellationToken = default)
        {
            var result = await _studentService.DeleteStudentByFormattedIdAsync(formattedId, cancellationToken);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        // Request DTOs for Form-Data Testing
        public sealed class AddStudentTestRequest
        {
            public string StudentName { get; set; } = string.Empty;
            public string Gender { get; set; } = string.Empty;
            public string Caste { get; set; } = string.Empty;
            public string? FormB { get; set; }
            public DateOnly? DOB { get; set; }
            public string? Religion { get; set; } = "Islam";
            public string? Email { get; set; }
            public string Contact { get; set; } = string.Empty;
            public string FatherName { get; set; } = string.Empty;
            public string? FatherCNIC { get; set; }
            public string? FatherContact { get; set; }
            public string? Address { get; set; }
            public string? Profession { get; set; }
            public string Status { get; set; } = "Active";

            // Enrollment & Admission Fee
            public string CourseId { get; set; } = string.Empty;
            public decimal AdmissionFeePaid { get; set; } = 0;
            public decimal AdmissionDiscount { get; set; } = 0;
            public string PaymentMethod { get; set; } = "Cash";
            public string? PaymentRemarks { get; set; }

            // Optional Image File
            public IFormFile? ProfilePicture { get; set; }
        }

        public sealed class UpdateStudentTestRequest
        {
            public string StudentName { get; set; } = string.Empty;
            public string Gender { get; set; } = string.Empty;
            public string Caste { get; set; } = string.Empty;
            public string? FormB { get; set; }
            public DateOnly? DOB { get; set; }
            public string? Religion { get; set; }
            public string? Email { get; set; }
            public string Contact { get; set; } = string.Empty;
            public string FatherName { get; set; } = string.Empty;
            public string? FatherCNIC { get; set; }
            public string? FatherContact { get; set; }
            public string? Address { get; set; }
            public string? Profession { get; set; }
            public string Status { get; set; } = "Active";

            public bool RemoveExistingImage { get; set; } = false;
            public IFormFile? NewProfilePicture { get; set; }
        }
    }
}
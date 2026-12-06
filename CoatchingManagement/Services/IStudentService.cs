using CoatchingManagement.Models;
using CoatchingManagement.Models.Dtos;
using CoatchingManagement.Services.Results;

namespace CoatchingManagement.Services
{
    public interface IStudentService
    {
        Task<string> GenerateStudentIdAsync();
        Task<ServiceResult<Student>> AddNewStudentAsync(Student Std, string CourseId,double Discount, double PaidAmount);
        //Task<ServiceResult<StudentDto>> UpdateStudentAsync(StudentDto studentDto);
        //Task<ServiceResult<StudentDto>> PrepareNewStudentAsync();
        //Task<ServiceResult<StudentDto>> AddStudentAsync(StudentDto studentDto);
        //Task<ServiceResult<List<StudentDto>>> GetAllStudentsAsync();
        //Task<ServiceResult<StudentDto>> GetStudentByFormattedIdAsync(string formattedId);
        //Task<ServiceResult<bool>> DeleteStudentAsync(string formattedId);
    }
}

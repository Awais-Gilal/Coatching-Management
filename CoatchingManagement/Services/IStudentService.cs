using CoatchingManagement.Models;
using CoatchingManagement.Models.Dtos;
using CoatchingManagement.Services.Results;

namespace CoatchingManagement.Services
{
    public interface IStudentService
    {
        //Task<ServiceResult<StudentFormDto>> PrepareNewStudentAsync();
        Task<string> GenerateStudentIdAsync();
        //Task<ServiceResult<StudentDto>> PrepareNewStudentAsync();
        //Task<ServiceResult<StudentDto>> AddStudentAsync(StudentDto studentDto);
        //Task<ServiceResult<List<StudentDto>>> GetAllStudentsAsync();
        //Task<ServiceResult<StudentDto>> GetStudentByFormattedIdAsync(string formattedId);
        //Task<ServiceResult<StudentDto>> UpdateStudentAsync(StudentDto studentDto);
        //Task<ServiceResult<bool>> DeleteStudentAsync(string formattedId);
    }
}

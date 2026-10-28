using CoatchingManagement.Models;
using CoatchingManagement.Services.Results;

namespace CoatchingManagement.Services
{
    public interface ICourseService
    {
        Task<ServiceResult<List<Course>>> GetAllCoursesAsync();
        Task<ServiceResult<Course>> GetCourseByIdAsync(string courseId);
        Task<ServiceResult<Course>> AddCourseAsync(Course course);
        Task<ServiceResult<Course>> UpdateCourseAsync(Course course);
        Task<ServiceResult<bool>> DeleteCourseAsync(string courseId);
    }
}

using CoatchingManagement.Models;
using CoatchingManagement.Services.Results;

namespace CoatchingManagement.Services
{
    public interface ICourseService
    {
        Task<ServiceResult<List<Course>>> GetAllCoursesAsync();
        Task<ServiceResult<Course>> GetCourseByIdAsync(string courseId);
        Task<ServiceResult<Course>> AddCourseAsync(Course course, CancellationToken cancellationToken);
        Task<ServiceResult<Course>> UpdateCourseAsync(Course course, CancellationToken cancellationToken);
        Task<ServiceResult<bool>> DeleteCourseAsync(string courseId);
    }
}

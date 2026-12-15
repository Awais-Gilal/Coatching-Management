using CoatchingManagement.Data;
using CoatchingManagement.Models;
using CoatchingManagement.Services.Results;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace CoatchingManagement.Services
{
    public class CourseService : ICourseService
    {
        private readonly IDbContextFactory<AppDbContext> _factory;
        private readonly AuthenticationStateProvider _authStateProvider;

        public CourseService(IDbContextFactory<AppDbContext> factory, AuthenticationStateProvider authProvider)
        {
            _factory = factory;
            _authStateProvider = authProvider;
        }

        // Get All Courses
        public async Task<ServiceResult<List<Course>>> GetAllCoursesAsync()
        {
            var result = new ServiceResult<List<Course>>();
            using var context = await _factory.CreateDbContextAsync();

            try
            {
                var courses = await context.Courses
                    .AsNoTracking()
                    .OrderByDescending(c => c.AddedAt)
                    .ToListAsync();

                result.Data = courses;
                result.Success = true;
                result.Message = "Courses fetched successfully.";
            }
            catch (Exception ex)
            {
                result.AddError("System", $"Error loading courses");
                result.Message = "Failed to load courses.";
            }

            return result;
        }

        // 2. Get Course By ID
        public async Task<ServiceResult<Course>> GetCourseByIdAsync(string courseId)
        {
            var result = new ServiceResult<Course>();

            if (string.IsNullOrWhiteSpace(courseId))
            {
                result.AddError("CourseId", "Course ID is required.");
                result.Message = "Invalid request parameter.";
                return result;
            }

            using var context = await _factory.CreateDbContextAsync();

            try
            {
                var course = await context.Courses
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.CourseId == courseId);

                if (course == null)
                {
                    result.AddError("CourseId", "Course not found.");
                    result.Message = "The requested course does not exist.";
                    return result;
                }

                result.Data = course;
                result.Success = true;
            }
            catch (Exception ex)
            {
                result.AddError("System", $"Error fetching course: {ex.Message}");
                result.Message = "Failed to fetch course details.";
            }

            return result;
        }

        // Add New Course
        public async Task<ServiceResult<Course>> AddCourseAsync(Course course,CancellationToken cancellationToken)
        {
            var result = ValidateCourse(course);

            
            if (!result.Success)
            {
                result.Message = "Validation failed. Please fix the highlighted errors.";
                return result;
            }

            using var context = await _factory.CreateDbContextAsync();
            var (actorUserId, actorUserName) = await GetCurrentActorAsync(context, cancellationToken);

            try
            {
                bool exists = await context.Courses.AnyAsync(c => c.CourseId == course.CourseId);
                if (exists)
                {
                    result.AddError("CourseId", "A course with this ID already exists.");
                    result.Message = "Duplicate course record.";
                    return result;
                }
                course.CreatedByUserId = actorUserId;
                context.Courses.Add(course);
                await context.SaveChangesAsync();

                result.Data = course;
                result.Success = true;
                result.Message = "Course created successfully.";
            }
            catch (Exception ex)
            {
                result.AddError("System", $"Database Error: {ex.Message}");
                result.Message = "An error occurred while saving the course.";
            }

            return result;
        }

        // update Existing Course
        public async Task<ServiceResult<Course>> UpdateCourseAsync(Course course,CancellationToken cancellationToken)
        {
            var result = ValidateCourse(course);

            if (!result.Success)
            {
                result.Message = "Validation failed. Please fix the highlighted errors.";
                return result;
            }

            using var context = await _factory.CreateDbContextAsync();
            var (actorUserId, actorUserName) = await GetCurrentActorAsync(context, cancellationToken);
            try
            {
                var existingCourse = await context.Courses.FindAsync(course.CourseId);
                if (existingCourse == null)
                {
                    result.AddError("CourseId", "Course not found for update.");
                    result.Message = "Update failed because the target record was not found.";
                    return result;
                }

                // Updating fields
                existingCourse.CourseName = course.CourseName;
                existingCourse.MonthlyFee = course.MonthlyFee;
                existingCourse.AdmissionFee = course.AdmissionFee;
                existingCourse.Status = course.Status;
                existingCourse.UpdatedByUserId = actorUserId;

                context.Courses.Update(existingCourse);
                await context.SaveChangesAsync();

                result.Data = existingCourse;
                result.Success = true;
                result.Message = "Course updated successfully.";
            }
            catch (Exception ex)
            {
                result.AddError("System", $"Database Error: {ex.Message}");
                result.Message = "An error occurred while updating the course.";
            }

            return result;
        }

        //Delete Course
        public async Task<ServiceResult<bool>> DeleteCourseAsync(string courseId)
        {
            var result = new ServiceResult<bool>();

            if (string.IsNullOrWhiteSpace(courseId))
            {
                result.AddError("CourseId", "Course ID is required.");
                result.Message = "Invalid Course ID provided.";
                return result;
            }

            using var context = await _factory.CreateDbContextAsync();

            try
            {
                var course = await context.Courses.FindAsync(courseId);
                if (course == null)
                {
                    result.AddError("CourseId", "Course not found.");
                    result.Message = "Delete operation failed. Course does not exist.";
                    return result;
                }

                context.Courses.Remove(course);
                await context.SaveChangesAsync();

                result.Data = true;
                result.Success = true;
                result.Message = "Course deleted successfully.";
            }
            catch (Exception ex)
            {
                result.AddError("System", $"Database Error: {ex.Message}");
                result.Message = "Failed to delete course due to system or constraint dependency.";
                result.Data = false;
            }

            return result;
        }

        // Private Helper Method for Field Validations
        private ServiceResult<Course> ValidateCourse(Course course)
        {
            var result = new ServiceResult<Course>();

            if (string.IsNullOrWhiteSpace(course.CourseId))
            {
                result.AddError("CourseId", "Course ID is required.");
            }

            if (string.IsNullOrWhiteSpace(course.CourseName))
            {
                result.AddError("CourseName", "Course Name is required.");
            }
            else if (course.CourseName.Length > 100)
            {
                result.AddError("CourseName", "Course Name cannot exceed 100 characters.");
            }

            if (course.MonthlyFee == null || course.MonthlyFee <= 0)
            {
                result.AddError("MonthlyFee", "Please enter a valid monthly fee greater than 0.");
            }

            if (course.AdmissionFee == null || course.AdmissionFee < 0)
            {
                result.AddError("AdmissionFee", "Please enter a valid admission fee.");
            }

            return result;
        }
        private async Task<(string? UserId, string UserName)> GetCurrentActorAsync(AppDbContext db, CancellationToken cancellationToken)
        {
            try
            {
                var authState = await _authStateProvider.GetAuthenticationStateAsync();
                var principal = authState.User;

                if (principal.Identity?.IsAuthenticated != true)
                    return (null, "System");

                var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
                var email = principal.FindFirstValue(ClaimTypes.Email) ?? principal.Identity.Name;

                if (!string.IsNullOrWhiteSpace(userId))
                {
                    var user = await db.Users
                        .AsNoTracking()
                        .Where(u => u.Id == userId)
                        .Select(u => new { u.FirstName, u.LastName, u.Email })
                        .FirstOrDefaultAsync(cancellationToken);

                    if (user is not null)
                    {
                        var fullName = $"{user.FirstName} {user.LastName}".Trim();
                        return (userId, !string.IsNullOrWhiteSpace(fullName) ? fullName : (user.Email ?? email ?? "User"));
                    }
                }

                return (userId, email ?? "User");
            }
            catch
            {
                return (null, "System");
            }
        }

    }
}

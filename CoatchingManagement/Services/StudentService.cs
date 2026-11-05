using CoatchingManagement.Data;
using CoatchingManagement.Models;
using CoatchingManagement.Models.Dtos;
using CoatchingManagement.Services.Helpers;
using CoatchingManagement.Services.Results;
using Microsoft.EntityFrameworkCore;

namespace CoatchingManagement.Services
{
    public class StudentService : IStudentService
    {
        private readonly IDbContextFactory<AppDbContext> _factory;

        public StudentService(IDbContextFactory<AppDbContext> factory)
        {
            _factory = factory;
        }
        // Prepare New Student Form (Auto ID Generation: "STU-2026-0000")
        public async Task<string> GenerateStudentIdAsync()
        {
            using var context = await _factory.CreateDbContextAsync();

            int currentYear = DateTime.Now.Year;
            int currentMonth = DateTime.Now.Month;

            int maxSeq = await context.Students
                .Where(s => s.KeyYear == currentYear && s.KeyMon == currentMonth)
                .MaxAsync(s => (int?)s.KeyNo) ?? 0;

            int nextSeq = maxSeq + 1;

            return StudentIdHelper.FormatStudentId(currentYear, currentMonth, nextSeq);
        }
        public Task<ServiceResult<StudentFormDto>> AddNewStudentAsync()
        {
            throw new NotImplementedException();
        }
    }
}

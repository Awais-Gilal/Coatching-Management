using CoatchingManagement.Models;
using Microsoft.EntityFrameworkCore;
namespace CoatchingManagement.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions opts) :base(opts)
        { }

        public DbSet<Course> Courses { get; set; }
        public DbSet<Student> Students { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        }
    }
}

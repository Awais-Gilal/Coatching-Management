using CoatchingManagement.Components;
using CoatchingManagement.Data;
using CoatchingManagement.Models;
using CoatchingManagement.Services;
using Microsoft.EntityFrameworkCore;

namespace CoatchingManagement
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            builder.Services.AddRazorComponents()
                .AddInteractiveServerComponents();
            
            builder.Services.AddDbContextFactory<AppDbContext>(opt =>
                opt.UseSqlServer(builder.Configuration.GetConnectionString("ConStr")));
            
            builder.Services.AddScoped<ICourseService, CourseService>();
            builder.Services.AddScoped<IStudentService, StudentService>();

            var app = builder.Build();
            var InstituteDetails = builder.Configuration.GetSection("InstituteDetails").Get<InstituteDetails>();
            
            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseHttpsRedirection();

            app.UseStaticFiles();
            app.UseAntiforgery();

            app.MapRazorComponents<App>()
                .AddInteractiveServerRenderMode();

            app.Run();
        }
    }
}

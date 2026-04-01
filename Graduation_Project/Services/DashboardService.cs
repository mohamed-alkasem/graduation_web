using GraduationProject.Data;
using GraduationProject.Services.Interfaces;
using GraduationProject.ViewModels.Dashboard;
using Microsoft.EntityFrameworkCore;

namespace GraduationProject.Services
{
    public class DashboardService(ApplicationDbContext context) : IDashboardService
    {
        private readonly ApplicationDbContext _context = context;

        public async Task<StudentDashboardViewModel?> GetStudentDashboardAsync(string userId)
        {
            var student = await _context.StudentProfiles
                .Include(x => x.User)
                .Include(x => x.Projects)
                .Include(x => x.Applications)
                .FirstOrDefaultAsync(x => x.UserId == userId);

            if (student is null)
                return null;

            var notificationsCount = await _context.Notifications
                .CountAsync(x => x.UserId == userId && !x.IsRead);

            return new StudentDashboardViewModel
            {
                FullName = student.User.FullName,
                University = student.University,
                Major = student.Major,
                ProjectsCount = student.Projects.Count,
                ApplicationsCount = student.Applications.Count,
                NotificationsCount = notificationsCount
            };
        }

        public async Task<CompanyDashboardViewModel?> GetCompanyDashboardAsync(string userId)
        {
            var company = await _context.CompanyProfiles
                .Include(x => x.Opportunities)
                    .ThenInclude(o => o.Applications)
                .FirstOrDefaultAsync(x => x.UserId == userId);

            if (company is null)
                return null;

            return new CompanyDashboardViewModel
            {
                CompanyName = company.CompanyName,
                IsApproved = company.IsApproved,
                OpportunitiesCount = company.Opportunities.Count,
                ApplicantsCount = company.Opportunities.SelectMany(x => x.Applications).Count()
            };
        }

        public async Task<AdminDashboardViewModel> GetAdminDashboardAsync()
        {
            return new AdminDashboardViewModel
            {
                StudentsCount = await _context.StudentProfiles.CountAsync(),
                CompaniesCount = await _context.CompanyProfiles.CountAsync(),
                PendingCompaniesCount = await _context.CompanyProfiles.CountAsync(x => !x.IsApproved),
                ProjectsCount = await _context.Projects.CountAsync(),
                OpportunitiesCount = await _context.Opportunities.CountAsync(),
                ApplicationsCount = await _context.Applications.CountAsync()
            };
        }
    }
}
using GraduationProject.ViewModels.Dashboard;

namespace GraduationProject.Services.Interfaces
{
    public interface IDashboardService
    {
        Task<StudentDashboardViewModel?> GetStudentDashboardAsync(string userId);
        Task<CompanyDashboardViewModel?> GetCompanyDashboardAsync(string userId);
        Task<AdminDashboardViewModel> GetAdminDashboardAsync();
    }
}
using Graduation_Project.DTOs.Company;
using GraduationProject.Models;

namespace GraduationProject.Repositories.Interfaces
{
    public interface IApplicationRepository : IRepository<Application>
    {
        Task<Application?> GetByStudentAndOpportunityAsync(int studentId, int opportunityId);
        Task<IEnumerable<Application>> GetApplicationsForOpportunityAsync(int opportunityId);
        Task<IEnumerable<Application>> FilterApplicantsAsync(int opportunityId, ApplicantFilterDto filter);
        Task<Application?> GetByIdWithDetailsAsync(int applicationId);
        Task<Application?> GetLatestApplicationForCompanyAndStudentAsync(int studentId, string companyUserId);
    }
}
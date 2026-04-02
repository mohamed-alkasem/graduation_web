using GraduationProject.DTOs.Application;
using Graduation_Project.DTOs.Company;
using Graduation_Project.Models;
using GraduationProject.Models;

namespace Graduation_Project.Services.Interfaces
{
    public interface IApplicationService
    {
        Task<bool> ApplyToOpportunityAsync(int studentId, CreateApplicationDto dto, string cvFilePath, string cvText);
        Task<IEnumerable<Application>> GetApplicationsForOpportunityAsync(int opportunityId);
        Task<IEnumerable<Application>> FilterApplicantsAsync(int opportunityId, ApplicantFilterDto filter);
        Task UpdateApplicationStatusAsync(int applicationId, ApplicationStatus status);
        Task<Application?> GetByIdAsync(int applicationId);
        Task<Application?> GetByIdWithDetailsAsync(int applicationId);
        Task<int?> GetConversationApplicationIdAsync(int studentId, string companyUserId);
        Task RevealIdentityAsync(int applicationId, string studentUserId);
    }
}
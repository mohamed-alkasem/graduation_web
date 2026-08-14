using GraduationProject.DTOs.Application;
using Graduation_Project.DTOs.Company;
using Graduation_Project.Models;
using GraduationProject.Models;

namespace Graduation_Project.Services.Interfaces
{
    public interface IApplicationService
    {
        /// <summary>
        /// Creates the application and computes its match score.
        /// The CV text is deliberately not a parameter: the CV never reaches the model.
        /// Matching runs on the student's projects and skill tags only.
        /// </summary>
        Task<bool> ApplyToOpportunityAsync(int studentId, CreateApplicationDto dto, string cvFilePath);
        Task<IEnumerable<Application>> GetApplicationsForOpportunityAsync(int opportunityId);
        Task<IEnumerable<Application>> FilterApplicantsAsync(int opportunityId, ApplicantFilterDto filter);
        Task UpdateApplicationStatusAsync(int applicationId, ApplicationStatus status);
        Task<Application?> GetByIdAsync(int applicationId);
        Task<Application?> GetByIdWithDetailsAsync(int applicationId);
        Task<int?> GetConversationApplicationIdAsync(int studentId, string companyUserId);
        Task RevealIdentityAsync(int applicationId, string studentUserId);

        /// <summary>
        /// True when this company holds a still-anonymous application from this student.
        /// Screening surfaces outside the application context use this to decide whether
        /// to mask.
        /// </summary>
        Task<bool> HasBlindStageApplicationAsync(int studentId, string companyUserId);
    }
}
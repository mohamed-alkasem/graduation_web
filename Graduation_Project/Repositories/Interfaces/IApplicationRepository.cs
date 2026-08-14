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

        /// <summary>
        /// True when this company holds at least one application from this student that
        /// is still anonymous. Used to keep the student-search screens from revealing an
        /// identity the applicant has deliberately withheld.
        /// </summary>
        Task<bool> HasBlindStageApplicationAsync(int studentId, string companyUserId);
    }
}
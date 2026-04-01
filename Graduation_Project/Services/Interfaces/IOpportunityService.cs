using Graduation_Project.Models;
using GraduationProject.Models;

namespace Graduation_Project.Services.Interfaces
{
    public interface IOpportunityService
    {
        Task<IEnumerable<Opportunity>> GetActiveOpportunitiesAsync();
        Task<IEnumerable<Opportunity>> GetCompanyOpportunitiesAsync(int companyId);
        Task<Opportunity?> GetByIdAsync(int id);
        Task AddOpportunityAsync(Opportunity opportunity);
        Task UpdateAsync(Opportunity opportunity);
        Task DeleteAsync(int id);

    }
}
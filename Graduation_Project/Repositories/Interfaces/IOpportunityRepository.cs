using GraduationProject.Models;

namespace GraduationProject.Repositories.Interfaces
{
    public interface IOpportunityRepository : IRepository<Opportunity>
    {
        Task<IEnumerable<Opportunity>> GetActiveOpportunitiesAsync();
        Task<IEnumerable<Opportunity>> GetCompanyOpportunitiesAsync(int companyId);
    }
}
using Graduation_Project.Models;
using Graduation_Project.Repositories.Interfaces;
using Graduation_Project.Services.Interfaces;
using GraduationProject.Models;
using GraduationProject.Repositories.Interfaces;

namespace Graduation_Project.Services
{
    public class OpportunityService : IOpportunityService
    {
        private readonly IOpportunityRepository _opportunityRepository;

        public OpportunityService(IOpportunityRepository opportunityRepository)
        {
            _opportunityRepository = opportunityRepository;
        }

        public async Task<IEnumerable<Opportunity>> GetActiveOpportunitiesAsync()
        {
            return await _opportunityRepository.GetActiveOpportunitiesAsync();
        }

        public async Task<IEnumerable<Opportunity>> GetCompanyOpportunitiesAsync(int companyId)
        {
            return await _opportunityRepository.GetCompanyOpportunitiesAsync(companyId);
        }

        public async Task<Opportunity?> GetByIdAsync(int id)
        {
            return await _opportunityRepository.GetByIdAsync(id);
        }

        public async Task AddOpportunityAsync(Opportunity opportunity)
        {
            await _opportunityRepository.AddAsync(opportunity);
            await _opportunityRepository.SaveChangesAsync();
        }

        public async Task UpdateAsync(Opportunity opportunity)
        {
            var existing = await _opportunityRepository.GetByIdAsync(opportunity.Id);
            if (existing is null) return;

            existing.Title = opportunity.Title;
            existing.Description = opportunity.Description;
            existing.Type = opportunity.Type;
            existing.RequiredSkills = opportunity.RequiredSkills;
            existing.Requirements = opportunity.Requirements;
            existing.Deadline = opportunity.Deadline;
            existing.IsActive = opportunity.IsActive;
            existing.UpdatedAt = DateTime.UtcNow;

            _opportunityRepository.Update(existing);
            await _opportunityRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var existing = await _opportunityRepository.GetByIdAsync(id);
            if (existing is null) return;

            _opportunityRepository.Delete(existing);
            await _opportunityRepository.SaveChangesAsync();
        }
    }

}
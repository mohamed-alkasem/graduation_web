using GraduationProject.Data;
using GraduationProject.Models;
using GraduationProject.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GraduationProject.Repositories
{
    public class OpportunityRepository(ApplicationDbContext context)
        : Repository<Opportunity>(context), IOpportunityRepository
    {
        public async Task<IEnumerable<Opportunity>> GetActiveOpportunitiesAsync()
        {
            var today = DateTime.UtcNow.Date;

            return await _context.Opportunities
                .Where(o => o.IsActive)
                .Include(o => o.CompanyProfile)
                .ToListAsync();
        }

        public async Task<IEnumerable<Opportunity>> GetCompanyOpportunitiesAsync(int companyId)
        {
            return await _context.Opportunities
                .Where(o => o.CompanyProfileId == companyId)
                .ToListAsync();
        }
    }
}
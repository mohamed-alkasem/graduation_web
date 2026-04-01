using GraduationProject.Data;
using Graduation_Project.Models;
using Graduation_Project.Repositories.Interfaces;
using GraduationProject.Data;
using GraduationProject.Models;
using GraduationProject.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Graduation_Project.Repositories
{
    public class CompanyRepository : Repository<CompanyProfile>, ICompanyRepository
    {
        public CompanyRepository(ApplicationDbContext context) : base(context)
        {
        }

        public async Task<CompanyProfile?> GetByUserIdAsync(string userId)
        {
            return await _context.CompanyProfiles
                .Include(c => c.User)
                .FirstOrDefaultAsync(c => c.UserId == userId);
        }

        public async Task<IEnumerable<CompanyProfile>> GetPendingCompaniesAsync()
        {
            return await _context.CompanyProfiles
                .Include(c => c.User)
                .Where(c => !c.IsApproved)
                .ToListAsync();
        }

        public async Task<CompanyProfile?> GetFullCompanyProfileByUserIdAsync(string userId)
        {
            return await _context.CompanyProfiles
                .Include(c => c.User)
                .Include(c => c.Opportunities)
                .FirstOrDefaultAsync(c => c.UserId == userId);
        }
    }
}
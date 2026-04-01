using Graduation_Project.Models;
using GraduationProject.Models;
using GraduationProject.Repositories.Interfaces;

namespace Graduation_Project.Repositories.Interfaces
{
    public interface ICompanyRepository : IRepository<CompanyProfile>
    {
        Task<CompanyProfile?> GetByUserIdAsync(string userId);
        Task<IEnumerable<CompanyProfile>> GetPendingCompaniesAsync();
        Task<CompanyProfile?> GetFullCompanyProfileByUserIdAsync(string userId);
    }
}
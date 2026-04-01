using Graduation_Project.DTOs.Company;
using Graduation_Project.Models;
using GraduationProject.Models;

namespace Graduation_Project.Services.Interfaces
{
    public interface ICompanyService
    {
        Task<CompanyProfile?> GetByUserIdAsync(string userId);
        Task<IEnumerable<CompanyProfile>> GetPendingCompaniesAsync();
        Task ApproveCompanyAsync(int companyId);
        Task<CompanyProfile?> GetFullCompanyProfileByUserIdAsync(string userId);
        Task<bool> UpdateProfileAsync(string userId, UpdateCompanyProfileDto dto);
    }
}
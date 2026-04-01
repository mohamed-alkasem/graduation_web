using Graduation_Project.DTOs.Company;
using Graduation_Project.Models;
using Graduation_Project.Repositories.Interfaces;
using Graduation_Project.Services.Interfaces;
using GraduationProject.Models;

namespace Graduation_Project.Services
{
    public class CompanyService : ICompanyService
    {
        private readonly ICompanyRepository _companyRepository;

        public CompanyService(ICompanyRepository companyRepository)
        {
            _companyRepository = companyRepository;
        }

        public async Task<CompanyProfile?> GetByUserIdAsync(string userId)
        {
            return await _companyRepository.GetByUserIdAsync(userId);
        }

        public async Task<IEnumerable<CompanyProfile>> GetPendingCompaniesAsync()
        {
            return await _companyRepository.GetPendingCompaniesAsync();
        }

        public async Task ApproveCompanyAsync(int companyId)
        {
            var company = await _companyRepository.GetByIdAsync(companyId);
            if (company is null) return;

            company.IsApproved = true;
            company.UpdatedAt = DateTime.UtcNow;

            _companyRepository.Update(company);
            await _companyRepository.SaveChangesAsync();
        }

        public async Task<CompanyProfile?> GetFullCompanyProfileByUserIdAsync(string userId)
        {
            return await _companyRepository.GetFullCompanyProfileByUserIdAsync(userId);
        }

        public async Task<bool> UpdateProfileAsync(string userId, UpdateCompanyProfileDto dto)
        {
            var company = await _companyRepository.GetByUserIdAsync(userId);
            if (company is null || company.User is null)
                return false;

            company.User.FullName = dto.FullName;
            company.User.PhoneNumber = dto.PhoneNumber;

            company.CompanyName = dto.CompanyName;
            company.Industry = dto.Industry;
            company.Description = dto.Description;
            company.WebsiteUrl = dto.WebsiteUrl;
            company.UpdatedAt = DateTime.UtcNow;

            _companyRepository.Update(company);
            await _companyRepository.SaveChangesAsync();
            return true;
        }
    }
}
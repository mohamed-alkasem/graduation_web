using Graduation_Project.DTOs.Company;
using Graduation_Project.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Graduation_Project.Controllers
{
    [Authorize(Roles = "Company")]
    public class CompanyProfileController : Controller
    {
        private readonly ICompanyService _companyService;

        public CompanyProfileController(ICompanyService companyService)
        {
            _companyService = companyService;
        }

        public async Task<IActionResult> Edit()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var company = await _companyService.GetFullCompanyProfileByUserIdAsync(userId);
            if (company is null || company.User is null) return NotFound();

            var dto = new UpdateCompanyProfileDto
            {
                FullName = company.User.FullName,
                PhoneNumber = company.User.PhoneNumber,
                CompanyName = company.CompanyName,
                Industry = company.Industry,
                Description = company.Description,
                WebsiteUrl = company.WebsiteUrl
            };

            return View(dto);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(UpdateCompanyProfileDto dto)
        {
            if (!ModelState.IsValid)
                return View(dto);

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var updated = await _companyService.UpdateProfileAsync(userId, dto);
            if (!updated)
                return NotFound();

            TempData["SuccessMessage"] = "Şirket profili başarıyla güncellendi.";
            return RedirectToAction(nameof(Edit));
        }
    }
}
using System.Security.Claims;
using Graduation_Project.Models;
using Graduation_Project.Services.Interfaces;
using GraduationProject.DTOs.Opportunity;
using GraduationProject.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Graduation_Project.Controllers
{
    [Authorize(Roles = "Company")]
    public class CompanyOpportunitiesController : Controller
    {
        private readonly IOpportunityService _opportunityService;
        private readonly ICompanyService _companyService;

        public CompanyOpportunitiesController(
            IOpportunityService opportunityService,
            ICompanyService companyService)
        {
            _opportunityService = opportunityService;
            _companyService = companyService;
        }

        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var company = await _companyService.GetByUserIdAsync(userId);
            if (company is null) return NotFound();

            var items = await _opportunityService.GetCompanyOpportunitiesAsync(company.Id);
            return View(items);
        }

        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateOpportunityDto dto)
        {
            if (!ModelState.IsValid)
                return View(dto);

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var company = await _companyService.GetByUserIdAsync(userId);
            if (company is null) return NotFound();

            if (!company.IsApproved)
            {
                ModelState.AddModelError(string.Empty, "Yönetim şirket hesabını onaylamadan önce fırsat ekleyemezsiniz.");
                return View(dto);
            }

            var opportunity = new Opportunity
            {
                CompanyProfileId = company.Id,
                Title = dto.Title,
                Description = dto.Description,
                Type = dto.Type,
                RequiredSkills = dto.RequiredSkills,
                Requirements = dto.Requirements,
                Deadline = dto.Deadline,
                IsActive = true
            };

            await _opportunityService.AddOpportunityAsync(opportunity);
            TempData["SuccessMessage"] = "Fırsat başarıyla eklendi.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var company = await _companyService.GetByUserIdAsync(userId);
            if (company is null) return NotFound();

            var opportunity = await _opportunityService.GetByIdAsync(id);
            if (opportunity is null) return NotFound();

            if (opportunity.CompanyProfileId != company.Id)
                return Forbid();

            var dto = new UpdateOpportunityDto
            {
                Id = opportunity.Id,
                CompanyProfileId = opportunity.CompanyProfileId,
                Title = opportunity.Title,
                Description = opportunity.Description,
                Type = opportunity.Type,
                RequiredSkills = opportunity.RequiredSkills,
                Requirements = opportunity.Requirements,
                Deadline = opportunity.Deadline,
                IsActive = opportunity.IsActive
            };

            return View(dto);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(UpdateOpportunityDto model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var company = await _companyService.GetByUserIdAsync(userId);
            if (company is null) return NotFound();

            var existingOpportunity = await _opportunityService.GetByIdAsync(model.Id);
            if (existingOpportunity is null) return NotFound();

            if (existingOpportunity.CompanyProfileId != company.Id)
                return Forbid();

            existingOpportunity.Title = model.Title;
            existingOpportunity.Description = model.Description;
            existingOpportunity.Type = model.Type;
            existingOpportunity.RequiredSkills = model.RequiredSkills;
            existingOpportunity.Requirements = model.Requirements;
            existingOpportunity.Deadline = model.Deadline;
            existingOpportunity.IsActive = model.IsActive;

            await _opportunityService.UpdateAsync(existingOpportunity);

            TempData["SuccessMessage"] = "Fırsat başarıyla güncellendi.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var company = await _companyService.GetByUserIdAsync(userId);
            if (company is null) return NotFound();

            var opportunity = await _opportunityService.GetByIdAsync(id);
            if (opportunity is null) return NotFound();

            if (opportunity.CompanyProfileId != company.Id)
                return Forbid();

            await _opportunityService.DeleteAsync(id);

            TempData["SuccessMessage"] = "Fırsat başarıyla silindi.";
            return RedirectToAction(nameof(Index));
        }
    }
}
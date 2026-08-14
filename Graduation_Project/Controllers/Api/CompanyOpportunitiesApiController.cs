using System.Security.Claims;
using Graduation_Project.DTOs.Api;
using Graduation_Project.Services.Interfaces;
using GraduationProject.DTOs.Opportunity;
using GraduationProject.Models;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Graduation_Project.Controllers.Api
{
    [ApiController]
    [Route("api/company/opportunities")]
    [Authorize(AuthenticationSchemes = "Bearer", Roles = "Company")]
    public class CompanyOpportunitiesApiController : ControllerBase
    {
        private readonly IOpportunityService _opportunityService;
        private readonly ICompanyService _companyService;

        public CompanyOpportunitiesApiController(
            IOpportunityService opportunityService,
            ICompanyService companyService)
        {
            _opportunityService = opportunityService;
            _companyService = companyService;
        }

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        [HttpGet]
        public async Task<IActionResult> GetMyOpportunities()
        {
            var company = await _companyService.GetByUserIdAsync(UserId);
            if (company is null) return NotFound();

            var items = await _opportunityService.GetCompanyOpportunitiesAsync(company.Id);

            var result = items.Select(o => new
            {
                o.Id,
                o.Title,
                o.Description,
                o.RequiredSkills,
                o.Requirements,
                type = o.Type.ToString(),
                deadline = o.Deadline,
                o.IsActive
            });

            return Ok(ApiResponse<object>.Ok(result));
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateOpportunityDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ApiResponse.Fail("Geçersiz veri."));

            var company = await _companyService.GetByUserIdAsync(UserId);
            if (company is null) return NotFound();

            var opp = new Opportunity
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

            await _opportunityService.AddOpportunityAsync(opp);
            return Ok(ApiResponse<object>.Ok(new { id = opp.Id }, "Fırsat oluşturuldu."));
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateOpportunityDtoApi dto)
        {
            var company = await _companyService.GetByUserIdAsync(UserId);
            if (company is null) return NotFound();

            var opp = await _opportunityService.GetByIdAsync(id);
            if (opp is null || opp.CompanyProfileId != company.Id)
                return NotFound(ApiResponse.Fail("Fırsat bulunamadı."));

            opp.Title = dto.Title;
            opp.Description = dto.Description;
            opp.Type = dto.Type;
            opp.RequiredSkills = dto.RequiredSkills;
            opp.Requirements = dto.Requirements;
            opp.Deadline = dto.Deadline;
            opp.IsActive = dto.IsActive;
            opp.UpdatedAt = DateTime.UtcNow;

            await _opportunityService.UpdateAsync(opp);
            return Ok(ApiResponse.Ok("Fırsat güncellendi."));
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var company = await _companyService.GetByUserIdAsync(UserId);
            if (company is null) return NotFound();

            var opp = await _opportunityService.GetByIdAsync(id);
            if (opp is null || opp.CompanyProfileId != company.Id)
                return NotFound(ApiResponse.Fail("Fırsat bulunamadı."));

            await _opportunityService.DeleteAsync(id);
            return Ok(ApiResponse.Ok("Fırsat silindi."));
        }

        [HttpPatch("{id}/toggle")]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var company = await _companyService.GetByUserIdAsync(UserId);
            if (company is null) return NotFound();

            var opp = await _opportunityService.GetByIdAsync(id);
            if (opp is null || opp.CompanyProfileId != company.Id)
                return NotFound(ApiResponse.Fail("Fırsat bulunamadı."));

            opp.IsActive = !opp.IsActive;
            opp.UpdatedAt = DateTime.UtcNow;
            await _opportunityService.UpdateAsync(opp);

            return Ok(ApiResponse<object>.Ok(new { isActive = opp.IsActive }));
        }
    }

    public class UpdateOpportunityDtoApi
    {
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public OpportunityType Type { get; set; }
        public string RequiredSkills { get; set; } = string.Empty;
        public string? Requirements { get; set; }
        public DateTime Deadline { get; set; }
        public bool IsActive { get; set; } = true;
    }
}

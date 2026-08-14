using System.Security.Claims;
using Graduation_Project.DTOs.Api;
using Graduation_Project.Services.Interfaces;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Graduation_Project.Controllers.Api
{
    [ApiController]
    [Route("api/opportunities")]
    public class OpportunitiesApiController : ControllerBase
    {
        private readonly IOpportunityService _opportunityService;

        public OpportunitiesApiController(IOpportunityService opportunityService)
        {
            _opportunityService = opportunityService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var items = await _opportunityService.GetActiveOpportunitiesAsync();

            var result = items.Select(o => new
            {
                o.Id,
                o.Title,
                o.Description,
                o.RequiredSkills,
                o.Requirements,
                type = o.Type.ToString(),
                deadline = o.Deadline,
                o.IsActive,
                company = o.CompanyProfile?.CompanyName
            });

            return Ok(ApiResponse<object>.Ok(result));
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var item = await _opportunityService.GetByIdAsync(id);
            if (item is null)
                return NotFound(ApiResponse.Fail("Fırsat bulunamadı."));

            return Ok(ApiResponse<object>.Ok(new
            {
                item.Id,
                item.Title,
                item.Description,
                item.RequiredSkills,
                item.Requirements,
                type = item.Type.ToString(),
                deadline = item.Deadline,
                item.IsActive,
                company = new
                {
                    item.CompanyProfile?.CompanyName,
                    item.CompanyProfile?.Industry,
                    item.CompanyProfile?.WebsiteUrl
                }
            }));
        }
    }
}

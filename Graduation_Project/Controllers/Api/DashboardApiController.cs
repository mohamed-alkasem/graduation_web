using System.Security.Claims;
using Graduation_Project.DTOs.Api;
using Graduation_Project.Services.Interfaces;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Graduation_Project.Controllers.Api
{
    [ApiController]
    [Route("api/dashboard")]
    [Authorize(AuthenticationSchemes = "Bearer")]
    public class DashboardApiController : ControllerBase
    {
        private readonly IDashboardService _dashboardService;

        public DashboardApiController(IDashboardService dashboardService)
        {
            _dashboardService = dashboardService;
        }

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        [HttpGet("student")]
        [Authorize(Roles = "Student")]
        public async Task<IActionResult> StudentDashboard()
        {
            var vm = await _dashboardService.GetStudentDashboardAsync(UserId);
            if (vm is null) return NotFound();

            return Ok(ApiResponse<object>.Ok(new
            {
                vm.FullName,
                vm.University,
                vm.Major,
                vm.ProjectsCount,
                vm.ApplicationsCount,
                vm.NotificationsCount
            }));
        }

        [HttpGet("company")]
        [Authorize(Roles = "Company")]
        public async Task<IActionResult> CompanyDashboard()
        {
            var vm = await _dashboardService.GetCompanyDashboardAsync(UserId);
            if (vm is null) return NotFound();

            return Ok(ApiResponse<object>.Ok(new
            {
                vm.CompanyName,
                vm.IsApproved,
                vm.OpportunitiesCount,
                vm.ApplicantsCount
            }));
        }
    }
}

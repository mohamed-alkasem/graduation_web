using System.Security.Claims;
using Graduation_Project.DTOs.Api;
using Graduation_Project.DTOs.Student;
using Graduation_Project.Services.Interfaces;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Graduation_Project.Controllers.Api
{
    [ApiController]
    [Route("api/profile")]
    [Authorize(AuthenticationSchemes = "Bearer")]
    public class ProfileApiController : ControllerBase
    {
        private readonly IStudentService _studentService;
        private readonly ICompanyService _companyService;
        private readonly IAccountDeletionService _accountDeletionService;

        public ProfileApiController(
            IStudentService studentService,
            ICompanyService companyService,
            IAccountDeletionService accountDeletionService)
        {
            _studentService = studentService;
            _companyService = companyService;
            _accountDeletionService = accountDeletionService;
        }

        /// <summary>
        /// Withdrawal. Deletes the caller's account and every record derived from it.
        /// The user id comes from the token, never from the request body.
        /// </summary>
        [HttpDelete("student/account")]
        [Authorize(Roles = "Student")]
        public async Task<IActionResult> DeleteStudentAccount()
        {
            var deleted = await _accountDeletionService.DeleteStudentAccountAsync(UserId);

            if (!deleted)
                return NotFound(ApiResponse<object>.Fail("Hesap bulunamadı."));

            return Ok(ApiResponse<object>.Ok(new { deleted = true }));
        }

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        [HttpGet("student")]
        [Authorize(Roles = "Student")]
        public async Task<IActionResult> GetStudentProfile()
        {
            var student = await _studentService.GetFullStudentProfileByUserIdAsync(UserId);
            if (student is null) return NotFound();

            return Ok(ApiResponse<object>.Ok(new
            {
                student.Id,
                fullName = student.User?.FullName,
                email = student.User?.Email,
                phone = student.User?.PhoneNumber,
                student.University,
                student.Faculty,
                student.Major,
                student.AcademicYear,
                student.Bio,
                student.LinkedInUrl,
                student.GitHubUrl,
                student.PortfolioUrl,
                skills = student.StudentSkills?.Select(s => s.Skill.Name).ToList(),
                projectsCount = student.Projects?.Count ?? 0,
                applicationsCount = student.Applications?.Count ?? 0
            }));
        }

        [HttpPut("student")]
        [Authorize(Roles = "Student")]
        public async Task<IActionResult> UpdateStudentProfile([FromBody] UpdateStudentProfileDto dto)
        {
            await _studentService.UpdateProfileAsync(UserId, dto);
            return Ok(ApiResponse.Ok("Profil güncellendi."));
        }

        [HttpGet("company")]
        [Authorize(Roles = "Company")]
        public async Task<IActionResult> GetCompanyProfile()
        {
            var company = await _companyService.GetByUserIdAsync(UserId);
            if (company is null) return NotFound();

            return Ok(ApiResponse<object>.Ok(new
            {
                company.Id,
                company.CompanyName,
                company.Industry,
                company.Description,
                company.WebsiteUrl,
                company.IsApproved,
                fullName = company.User?.FullName,
                email = company.User?.Email,
                phone = company.User?.PhoneNumber
            }));
        }

        [HttpPut("company")]
        [Authorize(Roles = "Company")]
        public async Task<IActionResult> UpdateCompanyProfile([FromBody] Graduation_Project.DTOs.Company.UpdateCompanyProfileDto dto)
        {
            await _companyService.UpdateProfileAsync(UserId, dto);
            return Ok(ApiResponse.Ok("Profil güncellendi."));
        }
    }
}

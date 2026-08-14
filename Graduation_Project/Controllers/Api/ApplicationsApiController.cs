using System.Security.Claims;
using Graduation_Project.DTOs.Api;
using Graduation_Project.Services.Interfaces;
using GraduationProject.DTOs.Application;
using GraduationProject.Models;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Graduation_Project.Controllers.Api
{
    [ApiController]
    [Route("api/applications")]
    [Authorize(AuthenticationSchemes = "Bearer")]
    public class ApplicationsApiController : ControllerBase
    {
        private readonly IApplicationService _applicationService;
        private readonly IStudentService _studentService;
        private readonly IFileService _fileService;
        private readonly ICvTextExtractorService _cvTextExtractorService;

        public ApplicationsApiController(
            IApplicationService applicationService,
            IStudentService studentService,
            IFileService fileService,
            ICvTextExtractorService cvTextExtractorService)
        {
            _applicationService = applicationService;
            _studentService = studentService;
            _fileService = fileService;
            _cvTextExtractorService = cvTextExtractorService;
        }

        // Student: apply to opportunity
        [HttpPost("apply")]
        [Authorize(Roles = "Student")]
        public async Task<IActionResult> Apply([FromForm] CreateApplicationDto dto, IFormFile cvFile)
        {
            if (cvFile is null || cvFile.Length == 0)
                return BadRequest(ApiResponse.Fail("CV dosyası gerekli."));

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var student = await _studentService.GetByUserIdAsync(userId!);
            if (student is null) return NotFound();

            var relativePath = await _fileService.UploadFileAsync(cvFile, "cvs");
            if (relativePath is null)
                return BadRequest(ApiResponse.Fail("CV yüklenemedi."));

            var cvText = await _cvTextExtractorService.ExtractTextAsync(cvFile);

            var success = await _applicationService.ApplyToOpportunityAsync(
                student.Id, dto, relativePath, cvText);

            if (!success)
                return Conflict(ApiResponse.Fail("Bu pozisyona zaten başvurdunuz."));

            return Ok(ApiResponse.Ok("Başvurunuz alındı. AI eşleşme analizi tamamlandı."));
        }

        // Company: list applicants for an opportunity
        [HttpGet("opportunity/{opportunityId}")]
        [Authorize(Roles = "Company")]
        public async Task<IActionResult> GetApplicants(int opportunityId)
        {
            var items = await _applicationService.GetApplicationsForOpportunityAsync(opportunityId);

            var result = items.Select(a =>
            {
                var topScore = a.StudentProfile?.Projects?
                    .Where(p => p.ProjectEvaluation != null)
                    .Select(p => p.ProjectEvaluation!.Score)
                    .DefaultIfEmpty(0).Max();

                return new
                {
                    a.Id,
                    studentName = a.IsBlindApplication ? "Anonim Aday" : a.StudentProfile?.User?.FullName,
                    a.IsBlindApplication,
                    status = a.Status.ToString(),
                    matchPercentage = a.MatchPercentage,
                    matchSummary = a.MatchSummary,
                    topProjectScore = topScore,
                    cvFilePath = a.CvFilePath
                };
            });

            return Ok(ApiResponse<object>.Ok(result));
        }

        // Company: get full applicant profile
        [HttpGet("{applicationId}/profile")]
        [Authorize(Roles = "Company")]
        public async Task<IActionResult> GetApplicantProfile(int applicationId)
        {
            var application = await _applicationService.GetByIdWithDetailsAsync(applicationId);
            if (application is null) return NotFound();

            var hideIdentity = application.IsBlindApplication && !application.IsIdentityRevealed;
            var student = application.StudentProfile;

            return Ok(ApiResponse<object>.Ok(new
            {
                applicationId = application.Id,
                opportunityId = application.OpportunityId,
                isBlindApplication = application.IsBlindApplication,
                isIdentityRevealed = application.IsIdentityRevealed,
                matchPercentage = application.MatchPercentage,
                matchSummary = application.MatchSummary,
                cvFilePath = application.CvFilePath,
                student = new
                {
                    fullName = hideIdentity ? null : student.User?.FullName,
                    email = hideIdentity ? null : student.User?.Email,
                    phone = hideIdentity ? null : student.User?.PhoneNumber,
                    university = student.University,
                    faculty = student.Faculty,
                    major = student.Major,
                    academicYear = student.AcademicYear,
                    bio = student.Bio,
                    linkedInUrl = student.LinkedInUrl,
                    gitHubUrl = student.GitHubUrl,
                    portfolioUrl = student.PortfolioUrl,
                    skills = student.StudentSkills?.Select(s => s.Skill.Name).ToList(),
                    projects = student.Projects?.OrderByDescending(p => p.CreatedAt).Select(p => new
                    {
                        p.Id,
                        p.Title,
                        p.Description,
                        p.RepositoryUrl,
                        p.DemoUrl,
                        evaluation = p.ProjectEvaluation is null ? null : new
                        {
                            p.ProjectEvaluation.Score,
                            p.ProjectEvaluation.StrengthPoints,
                            p.ProjectEvaluation.WeaknessPoints,
                            p.ProjectEvaluation.ImprovementSuggestions
                        }
                    }).ToList()
                }
            }));
        }

        // Company: update application status
        [HttpPut("{applicationId}/status")]
        [Authorize(Roles = "Company")]
        public async Task<IActionResult> UpdateStatus(int applicationId, [FromBody] UpdateApplicationStatusDto dto)
        {
            dto.ApplicationId = applicationId;
            await _applicationService.UpdateApplicationStatusAsync(applicationId, dto.Status);
            return Ok(ApiResponse.Ok("Durum güncellendi."));
        }

        // Student: reveal identity in blind application
        [HttpPost("{applicationId}/reveal")]
        [Authorize(Roles = "Student")]
        public async Task<IActionResult> RevealIdentity(int applicationId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            await _applicationService.RevealIdentityAsync(applicationId, userId!);
            return Ok(ApiResponse.Ok("Kimlik bilgileriniz paylaşıldı."));
        }
    }
}

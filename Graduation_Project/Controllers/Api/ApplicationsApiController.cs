using System.Security.Claims;
using Graduation_Project.DTOs.Api;
using Graduation_Project.Services;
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

        public ApplicationsApiController(
            IApplicationService applicationService,
            IStudentService studentService,
            IFileService fileService)
        {
            _applicationService = applicationService;
            _studentService = studentService;
            _fileService = fileService;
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

            // The CV file is stored for the company to read (subject to blind-mode
            // gating); its text is deliberately not extracted here, because it is not an
            // input to matching and must not reach the model.
            var success = await _applicationService.ApplyToOpportunityAsync(
                student.Id, dto, relativePath);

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
                // Same projection as every other screening surface. This endpoint used
                // to test IsBlindApplication alone, ignoring IsIdentityRevealed, so it
                // disagreed with the profile endpoint about the same application; and it
                // returned cvFilePath for blind applications, which defeated the feature.
                var candidate = a.StudentProfile is null
                    ? null
                    : CandidateScreeningProjection.FromApplication(a, a.StudentProfile);

                var topScore = a.StudentProfile?.Projects?
                    .Where(p => p.EvaluationStatus == ProjectEvaluationStatus.Evaluated
                                && p.ProjectEvaluation != null)
                    .Select(p => (decimal?)p.ProjectEvaluation!.Score)
                    .DefaultIfEmpty(null)
                    .Max();

                return new
                {
                    a.Id,
                    studentName = candidate?.DisplayName,
                    a.IsBlindApplication,
                    isIdentityRevealed = a.IsIdentityRevealed,
                    isIdentityHidden = candidate?.IsIdentityHidden ?? true,
                    status = a.Status.ToString(),
                    isMatchEvaluated = a.IsMatchEvaluated,
                    matchStatus = a.MatchStatus.ToString(),
                    matchPercentage = a.MatchPercentage,
                    technicalSkillFitScore = a.TechnicalSkillFitScore,
                    projectQualityScore = a.ProjectQualityScore,
                    domainRelevanceScore = a.DomainRelevanceScore,
                    matchSummary = a.MatchSummary,
                    unmeasurableComponents = candidate?.UnmeasurableComponents ?? Array.Empty<string>(),
                    topProjectScore = topScore,
                    isCvAccessible = candidate?.IsCvAccessible ?? false,
                    cvUrl = (candidate?.IsCvAccessible ?? false)
                        ? Url.Action("DownloadCv", "Applications", new { applicationId = a.Id })
                        : null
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

            var candidate = CandidateScreeningProjection.FromApplication(
                application, application.StudentProfile);

            return Ok(ApiResponse<object>.Ok(new
            {
                applicationId = application.Id,
                opportunityId = application.OpportunityId,
                isBlindApplication = candidate.IsBlindApplication,
                isIdentityRevealed = candidate.IsIdentityRevealed,
                isIdentityHidden = candidate.IsIdentityHidden,

                isMatchEvaluated = candidate.IsMatchEvaluated,
                matchStatus = candidate.MatchStatus?.ToString(),
                matchPercentage = candidate.MatchPercentage,
                technicalSkillFitScore = candidate.TechnicalSkillFitScore,
                projectQualityScore = candidate.ProjectQualityScore,
                domainRelevanceScore = candidate.DomainRelevanceScore,
                matchSummary = candidate.MatchSummary,
                unmeasurableComponents = candidate.UnmeasurableComponents,

                // The stored path is never exposed; the CV is fetched through an
                // authorised action, and only when identity is not hidden.
                isCvAccessible = candidate.IsCvAccessible,
                cvUrl = candidate.IsCvAccessible
                    ? Url.Action("DownloadCv", "Applications", new { applicationId = application.Id })
                    : null,

                student = new
                {
                    displayName = candidate.DisplayName,
                    fullName = candidate.FullName,
                    email = candidate.Email,
                    phone = candidate.PhoneNumber,
                    university = candidate.University,
                    faculty = candidate.Faculty,
                    major = candidate.Major,
                    academicYear = candidate.AcademicYear,
                    bio = candidate.Bio,
                    linkedInUrl = candidate.LinkedInUrl,
                    gitHubUrl = candidate.GitHubUrl,
                    portfolioUrl = candidate.PortfolioUrl,
                    skills = candidate.Skills,
                    projects = candidate.Projects.Select(p => new
                    {
                        p.Id,
                        p.Title,
                        p.Description,
                        repositoryUrl = p.RepositoryUrl,
                        demoUrl = p.DemoUrl,
                        evaluation = p.EvaluationScore is null ? null : new
                        {
                            Score = p.EvaluationScore,
                            p.StrengthPoints,
                            p.WeaknessPoints,
                            p.ImprovementSuggestions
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

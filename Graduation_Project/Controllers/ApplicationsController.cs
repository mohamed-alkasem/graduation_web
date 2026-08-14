using System.Security.Claims;
using Graduation_Project.DTOs.Company;
using Graduation_Project.Services.Interfaces;
using GraduationProject.DTOs.Application;
using GraduationProject.DTOs.Application;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Graduation_Project.ViewModels.Applications;
using GraduationProject.Options;

namespace Graduation_Project.Controllers
{
    [Authorize]
    public class ApplicationsController : Controller
    {
        private readonly IApplicationService _applicationService;
        private readonly IStudentService _studentService;
        private readonly IFileService _fileService;
        private readonly MatchWeightsOptions _matchWeights;

        public ApplicationsController(
            IApplicationService applicationService,
            IStudentService studentService,
            IFileService fileService,
            IOptions<MatchWeightsOptions> matchWeights)
        {
            _applicationService = applicationService;
            _studentService = studentService;
            _fileService = fileService;
            _matchWeights = matchWeights.Value;
        }

        [Authorize(Roles = "Student")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Apply(CreateApplicationDto dto, IFormFile cvFile)
        {
            if (!ModelState.IsValid || cvFile is null || cvFile.Length == 0)
            {
                TempData["ErrorMessage"] = "Lütfen özgeçmiş dosyanızı doğru şekilde yükleyin.";
                return RedirectToAction("Details", "Opportunities", new { id = dto.OpportunityId });
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var student = await _studentService.GetByUserIdAsync(userId);
            if (student is null) return NotFound();

            var relativePath = await _fileService.UploadFileAsync(cvFile, "cvs");
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                TempData["ErrorMessage"] = "Özgeçmiş dosyasının yüklenmesi başarısız oldu.";
                return RedirectToAction("Details", "Opportunities", new { id = dto.OpportunityId });
            }

            // The CV file is stored for the company to read (subject to blind-mode
            // gating); its text is deliberately not extracted here, because it is not an
            // input to matching and must not reach the model.
            var success = await _applicationService.ApplyToOpportunityAsync(
                student.Id,
                dto,
                relativePath);

            if (!success)
            {
                TempData["ErrorMessage"] = "Başvuru zaten yapılmış veya fırsat mevcut değil.";
                return RedirectToAction("Details", "Opportunities", new { id = dto.OpportunityId });
            }

            TempData["SuccessMessage"] = "Talep başarıyla gönderildi.";
            return RedirectToAction("Index", "Opportunities");
        }

        [Authorize(Roles = "Company")]
        public async Task<IActionResult> OpportunityApplicants(int opportunityId)
        {
            var items = await _applicationService.GetApplicationsForOpportunityAsync(opportunityId);
            return View(items);
        }

        [Authorize(Roles = "Company")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(UpdateApplicationStatusDto dto, int opportunityId)
        {
            await _applicationService.UpdateApplicationStatusAsync(dto.ApplicationId, dto.Status);
            TempData["SuccessMessage"] = "istek durumu güncellendi.";
            return RedirectToAction(nameof(OpportunityApplicants), new { opportunityId });
        }

        [Authorize(Roles = "Company")]
        [HttpGet]
        public async Task<IActionResult> Filter(int opportunityId, ApplicantFilterDto filter)
        {
            var result = await _applicationService.FilterApplicantsAsync(opportunityId, filter);
            return View("OpportunityApplicants", result);
        }

        [Authorize(Roles = "Company")]
        public async Task<IActionResult> ApplicantProfile(int applicationId)
        {
            var application = await _applicationService.GetByIdAsync(applicationId);
            if (application is null)
                return NotFound();

            var student = await _studentService.GetFullStudentProfileByIdAsync(application.StudentProfileId);
            if (student is null)
                return NotFound();
            var hideIdentity = application.IsBlindApplication && !application.IsIdentityRevealed;

            var vm = new ApplicantProfileViewModel
            {
                ApplicationId = application.Id,
                OpportunityId = application.OpportunityId,
                IsBlindApplication = application.IsBlindApplication,


                FullName = hideIdentity ? null : student.User?.FullName,
                Email = hideIdentity ? null : student.User?.Email,
                PhoneNumber = hideIdentity ? null : student.User?.PhoneNumber,

                University = student.University,
                Faculty = student.Faculty,
                Major = student.Major,
                AcademicYear = student.AcademicYear,

                Bio = student.Bio,
                LinkedInUrl = student.LinkedInUrl,
                GitHubUrl = student.GitHubUrl,
                PortfolioUrl = student.PortfolioUrl,

                MatchPercentage = application.MatchPercentage,
                TechnicalSkillFitScore = application.TechnicalSkillFitScore,
                ProjectQualityScore = application.ProjectQualityScore,
                DomainRelevanceScore = application.DomainRelevanceScore,
                TechnicalSkillFitWeight = (decimal)_matchWeights.TechnicalSkillFit,
                ProjectQualityWeight = (decimal)_matchWeights.ProjectQuality,
                DomainRelevanceWeight = (decimal)_matchWeights.DomainRelevance,
                IsMatchEvaluated = application.IsMatchEvaluated,
                MatchSummary = application.MatchSummary,
                CvFilePath = application.CvFilePath,

                Skills = student.StudentSkills.Select(x => x.Skill.Name).ToList(),
                Projects = student.Projects
                    .OrderByDescending(p => p.CreatedAt)
                    .ToList()
            };

            return View(vm);
        }
    }
}
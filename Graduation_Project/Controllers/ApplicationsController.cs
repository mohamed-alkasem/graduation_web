using System.Security.Claims;
using Graduation_Project.DTOs.Company;
using Graduation_Project.Services;
using Graduation_Project.Services.Interfaces;
using GraduationProject.DTOs.Application;
using GraduationProject.DTOs.Application;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Graduation_Project.ViewModels.Applications;
using GraduationProject.Options;
using GraduationProject.DTOs.Screening;
using GraduationProject.Models;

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
            return View(Screen(items));
        }

        /// <summary>
        /// Puts the applicants list through the same projection as every other screening
        /// surface. It previously handed raw Application entities to the view, which
        /// masked the name by hand on a condition that ignored IsIdentityRevealed, and
        /// rendered the stored CV path as a link for every application including blind
        /// ones.
        /// </summary>
        private static List<CandidateScreeningDto> Screen(IEnumerable<Application> applications) =>
            applications
                .Where(a => a.StudentProfile is not null)
                .Select(a => CandidateScreeningProjection.FromApplication(a, a.StudentProfile!))
                .ToList();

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
            return View("OpportunityApplicants", Screen(result));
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

            // Masking is applied by the projection, not here. There is no code path in
            // this action that could return an unmasked field.
            var vm = new ApplicantProfileViewModel
            {
                Candidate = CandidateScreeningProjection.FromApplication(application, student),
                OpportunityId = application.OpportunityId,
                TechnicalSkillFitWeight = (decimal)_matchWeights.TechnicalSkillFit,
                ProjectQualityWeight = (decimal)_matchWeights.ProjectQuality,
                DomainRelevanceWeight = (decimal)_matchWeights.DomainRelevance
            };

            return View(vm);
        }

        /// <summary>
        /// Serves an application's CV.
        ///
        /// CVs are no longer reachable as static files (see the /uploads/cvs guard in
        /// Program.cs). Every fetch comes through here, where three things are checked:
        /// the caller participates in this application, the application is not in the
        /// blind stage, and the file exists. Previously the company was handed the CV
        /// path for blind applications and could simply open the PDF, which contains
        /// the candidate's name in full and defeated Anonymous Mode entirely.
        /// </summary>
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> DownloadCv(int applicationId)
        {
            var application = await _applicationService.GetByIdWithDetailsAsync(applicationId);
            if (application is null)
                return NotFound();

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized();

            var isOwningStudent = application.StudentProfile?.UserId == userId;
            var isOwningCompany = application.Opportunity?.CompanyProfile?.UserId == userId;

            if (!isOwningStudent && !isOwningCompany)
                return Forbid();

            // The candidate may always fetch their own CV; the company may not while the
            // application is anonymous.
            if (isOwningCompany && CandidateScreeningProjection.IsInBlindStage(application))
                return Forbid();

            if (string.IsNullOrWhiteSpace(application.CvFilePath))
                return NotFound();

            var stream = _fileService.OpenReadIfExists(application.CvFilePath);
            if (stream is null)
                return NotFound();

            var downloadName = isOwningCompany
                ? $"cv-application-{application.Id}{Path.GetExtension(application.CvFilePath)}"
                : Path.GetFileName(application.CvFilePath);

            return File(stream, "application/octet-stream", downloadName);
        }
    }
}
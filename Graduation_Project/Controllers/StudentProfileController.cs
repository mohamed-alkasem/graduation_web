using Graduation_Project.DTOs.Student;
using Graduation_Project.Services.Interfaces;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Graduation_Project.Controllers
{
    [Authorize(Roles = "Student")]
    public class StudentProfileController : Controller
    {
        private readonly IStudentService _studentService;
        private readonly IPdfService _pdfService;
        private readonly IAccountDeletionService _accountDeletionService;
        private readonly IAuthService _authService;

        public StudentProfileController(
            IStudentService studentService,
            IPdfService pdfService,
            IAccountDeletionService accountDeletionService,
            IAuthService authService)
        {
            _studentService = studentService;
            _pdfService = pdfService;
            _accountDeletionService = accountDeletionService;
            _authService = authService;
        }

        /// <summary>
        /// Withdrawal. Removes the account and everything derived from it: projects, their
        /// AI evaluations, applications and match scores, messages and notifications.
        /// Irreversible, and scoped to the caller - the user id comes from the signed-in
        /// principal, never from the request, so one student cannot delete another.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAccount()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var deleted = await _accountDeletionService.DeleteStudentAccountAsync(userId);
            if (!deleted) return NotFound();

            // Sign out afterwards: the cookie would otherwise point at a user that no
            // longer exists.
            await _authService.LogoutAsync();

            return RedirectToAction("Index", "Home");
        }

        public async Task<IActionResult> Edit()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var student = await _studentService.GetFullStudentProfileByUserIdAsync(userId);
            if (student is null || student.User is null) return NotFound();

            var dto = new UpdateStudentProfileDto
            {
                FullName = student.User.FullName,
                PhoneNumber = student.User.PhoneNumber,
                University = student.University,
                Faculty = student.Faculty,
                Major = student.Major,
                AcademicYear = student.AcademicYear,
                Bio = student.Bio,
                LinkedInUrl = student.LinkedInUrl,
                GitHubUrl = student.GitHubUrl,
                PortfolioUrl = student.PortfolioUrl,
                SkillsText = string.Join(", ", student.StudentSkills.Select(x => x.Skill.Name))
            };

            return View(dto);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(UpdateStudentProfileDto dto)
        {
            if (!ModelState.IsValid)
                return View(dto);

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var updated = await _studentService.UpdateProfileAsync(userId, dto);
            if (!updated)
                return NotFound();

            TempData["SuccessMessage"] = "Profil başarıyla güncellendi.";
            return RedirectToAction(nameof(Edit));
        }

        public async Task<IActionResult> PreviewCv()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var cv = await _studentService.BuildCvAsync(userId);
            if (cv is null) return NotFound();

            return View(cv);
        }

        public async Task<IActionResult> DownloadCv()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var cv = await _studentService.BuildCvAsync(userId);
            if (cv is null) return NotFound();

            var bytes = _pdfService.GenerateCvPdf(cv);
            var fileName = $"{cv.FullName.Replace(" ", "_")}_CV.pdf";

            return File(bytes, "application/pdf", fileName);
        }
    }
}
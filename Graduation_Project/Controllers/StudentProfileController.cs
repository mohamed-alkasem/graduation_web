using Graduation_Project.DTOs.Student;
using Graduation_Project.Services.Interfaces;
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

        public StudentProfileController(IStudentService studentService, IPdfService pdfService)
        {
            _studentService = studentService;
            _pdfService = pdfService;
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
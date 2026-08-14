using System.Security.Claims;
using Graduation_Project.DTOs.Project;
using GraduationProject.DTOs.AI;
using Graduation_Project.Services.Interfaces;
using GraduationProject.DTOs.Project;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Graduation_Project.Controllers
{
    [Authorize(Roles = "Student")]
    public class StudentProjectsController : Controller
    {
        private readonly IProjectService _projectService;
        private readonly IStudentService _studentService;
        private readonly IFileService _fileService;
        private readonly ILogger<StudentProjectsController> _logger;

        public StudentProjectsController(
            IProjectService projectService,
            IStudentService studentService,
            IFileService fileService,
            ILogger<StudentProjectsController> logger)
        {
            _projectService = projectService;
            _studentService = studentService;
            _fileService = fileService;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var student = await _studentService.GetByUserIdAsync(userId);
            if (student is null) return NotFound();

            var projects = await _projectService.GetStudentProjectsAsync(student.Id);
            return View(projects);
        }

        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateProjectDto dto)
        {
            if (!ModelState.IsValid)
                return View(dto);

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var student = await _studentService.GetByUserIdAsync(userId);
            if (student is null) return NotFound();

            string? filePath = null;

            if (dto.ProjectFile is not null)
            {
                filePath = await _fileService.UploadFileAsync(dto.ProjectFile, "projects");
            }

            var projectId = await _projectService.AddProjectAsync(student.Id, dto, filePath);

            try
            {
                var status = await _projectService.EvaluateProjectAsync(projectId);

                if (status == AiEvaluationStatus.Success)
                {
                    TempData["SuccessMessage"] = "Proje başarıyla eklendi ve değerlendirildi.";
                }
                else
                {
                    TempData["WarningMessage"] =
                        "Proje eklendi ancak otomatik değerlendirme tamamlanamadı. " +
                        "Proje puanlanmamıştır; daha sonra tekrar deneyebilirsiniz.";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while evaluating project after creation. ProjectId: {ProjectId}", projectId);
                TempData["WarningMessage"] = "Proje eklendi ancak otomatik değerlendirme başarısız oldu.";
            }

            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Details(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var student = await _studentService.GetByUserIdAsync(userId);
            if (student is null) return NotFound();

            var project = await _projectService.GetProjectDetailsAsync(id);
            if (project is null) return NotFound();

            if (project.StudentProfileId != student.Id)
                return Forbid();

            return View(project);
        }

        public async Task<IActionResult> Edit(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var student = await _studentService.GetByUserIdAsync(userId);
            if (student is null) return NotFound();

            var project = await _projectService.GetProjectDetailsAsync(id);
            if (project is null) return NotFound();

            if (project.StudentProfileId != student.Id)
                return Forbid();

            var dto = new UpdateProjectDto
            {
                Id = project.Id,
                Title = project.Title,
                Description = project.Description,
                RepositoryUrl = project.RepositoryUrl,
                DemoUrl = project.DemoUrl
            };

            return View(dto);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(UpdateProjectDto dto)
        {
            if (!ModelState.IsValid)
                return View(dto);

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var student = await _studentService.GetByUserIdAsync(userId);
            if (student is null) return NotFound();

            var project = await _projectService.GetProjectDetailsAsync(dto.Id);
            if (project is null) return NotFound();

            if (project.StudentProfileId != student.Id)
                return Forbid();

            await _projectService.UpdateProjectAsync(dto);

            TempData["SuccessMessage"] = "Proje başarıyla güncellendi.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var student = await _studentService.GetByUserIdAsync(userId);
            if (student is null) return NotFound();

            var project = await _projectService.GetProjectDetailsAsync(id);
            if (project is null) return NotFound();

            if (project.StudentProfileId != student.Id)
                return Forbid();

            await _projectService.DeleteProjectAsync(id);

            TempData["SuccessMessage"] = "Proje başarıyla silindi.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Evaluate(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var student = await _studentService.GetByUserIdAsync(userId);
            if (student is null) return NotFound();

            var project = await _projectService.GetProjectDetailsAsync(id);
            if (project is null) return NotFound();

            if (project.StudentProfileId != student.Id)
                return Forbid();

            try
            {
                var status = await _projectService.EvaluateProjectAsync(id);

                if (status == AiEvaluationStatus.Success)
                {
                    TempData["SuccessMessage"] = "Proje başarıyla değerlendirildi.";
                }
                else
                {
                    TempData["WarningMessage"] =
                        "Değerlendirme tamamlanamadı. Proje puanlanmamıştır; " +
                        "bu sıfır puan anlamına gelmez.";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while evaluating project. ProjectId: {ProjectId}", id);
                TempData["ErrorMessage"] = ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
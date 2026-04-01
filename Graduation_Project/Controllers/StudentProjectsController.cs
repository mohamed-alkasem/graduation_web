using System.Security.Claims;
using Graduation_Project.DTOs.Project;
using Graduation_Project.Services.Interfaces;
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
                await _projectService.EvaluateProjectAsync(projectId);
                TempData["SuccessMessage"] = "تمت إضافة المشروع وتقييمه بنجاح.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while evaluating project after creation. ProjectId: {ProjectId}", projectId);
                TempData["WarningMessage"] = "تمت إضافة المشروع لكن فشل التقييم التلقائي.";
            }

            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Details(int id)
        {
            var project = await _projectService.GetProjectDetailsAsync(id);
            if (project is null) return NotFound();

            return View(project);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Evaluate(int id)
        {
            try
            {
                await _projectService.EvaluateProjectAsync(id);
                TempData["SuccessMessage"] = "تم التقييم بنجاح.";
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
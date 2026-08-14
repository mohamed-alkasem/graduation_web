using System.Security.Claims;
using Graduation_Project.DTOs.Api;
using GraduationProject.DTOs.AI;
using Graduation_Project.DTOs.Project;
using Graduation_Project.Services.Interfaces;
using GraduationProject.DTOs.Project;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Graduation_Project.Controllers.Api
{
    [ApiController]
    [Route("api/projects")]
    [Authorize(AuthenticationSchemes = "Bearer", Roles = "Student")]
    public class ProjectsApiController : ControllerBase
    {
        private readonly IProjectService _projectService;
        private readonly IStudentService _studentService;
        private readonly IFileService _fileService;

        public ProjectsApiController(
            IProjectService projectService,
            IStudentService studentService,
            IFileService fileService)
        {
            _projectService = projectService;
            _studentService = studentService;
            _fileService = fileService;
        }

        private async Task<int?> GetStudentIdAsync()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return null;
            var student = await _studentService.GetByUserIdAsync(userId);
            return student?.Id;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var studentId = await GetStudentIdAsync();
            if (studentId is null) return Unauthorized();

            var projects = await _projectService.GetStudentProjectsAsync(studentId.Value);

            var result = projects.Select(p => new
            {
                p.Id,
                p.Title,
                p.Description,
                p.RepositoryUrl,
                p.DemoUrl,
                evaluationStatus = p.EvaluationStatus.ToString(),
                createdAt = p.CreatedAt,
                evaluation = p.ProjectEvaluation is null ? null : new
                {
                    p.ProjectEvaluation.Score,
                    p.ProjectEvaluation.StrengthPoints,
                    p.ProjectEvaluation.WeaknessPoints,
                    p.ProjectEvaluation.ImprovementSuggestions
                }
            });

            return Ok(ApiResponse<object>.Ok(result));
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var studentId = await GetStudentIdAsync();
            if (studentId is null) return Unauthorized();

            var project = await _projectService.GetProjectDetailsAsync(id);
            if (project is null || project.StudentProfileId != studentId)
                return NotFound(ApiResponse.Fail("Proje bulunamadı."));

            return Ok(ApiResponse<object>.Ok(new
            {
                project.Id,
                project.Title,
                project.Description,
                project.RepositoryUrl,
                project.DemoUrl,
                evaluationStatus = project.EvaluationStatus.ToString(),
                createdAt = project.CreatedAt,
                evaluation = project.ProjectEvaluation is null ? null : new
                {
                    project.ProjectEvaluation.Score,
                    project.ProjectEvaluation.StrengthPoints,
                    project.ProjectEvaluation.WeaknessPoints,
                    project.ProjectEvaluation.ImprovementSuggestions
                }
            }));
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromForm] CreateProjectDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ApiResponse.Fail("Geçersiz veri."));

            var studentId = await GetStudentIdAsync();
            if (studentId is null) return Unauthorized();

            string? filePath = null;
            if (dto.ProjectFile is not null)
                filePath = await _fileService.UploadFileAsync(dto.ProjectFile, "projects");

            var projectId = await _projectService.AddProjectAsync(studentId.Value, dto, filePath);

            var evaluationStatus = AiEvaluationStatus.ServiceError;
            try { evaluationStatus = await _projectService.EvaluateProjectAsync(projectId); }
            catch { /* evaluation is best-effort; the project itself is already saved */ }

            return Ok(ApiResponse<object>.Ok(
                new
                {
                    id = projectId,
                    evaluationStatus = evaluationStatus.ToString(),
                    evaluated = evaluationStatus == AiEvaluationStatus.Success
                },
                evaluationStatus == AiEvaluationStatus.Success
                    ? "Proje başarıyla eklendi ve değerlendirildi."
                    : "Proje eklendi ancak değerlendirme tamamlanamadı. Proje puanlanmamıştır."));
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateProjectDto dto)
        {
            var studentId = await GetStudentIdAsync();
            if (studentId is null) return Unauthorized();

            var project = await _projectService.GetProjectDetailsAsync(id);
            if (project is null || project.StudentProfileId != studentId)
                return NotFound(ApiResponse.Fail("Proje bulunamadı."));

            dto.Id = id;
            await _projectService.UpdateProjectAsync(dto);
            return Ok(ApiResponse.Ok("Proje güncellendi."));
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var studentId = await GetStudentIdAsync();
            if (studentId is null) return Unauthorized();

            var project = await _projectService.GetProjectDetailsAsync(id);
            if (project is null || project.StudentProfileId != studentId)
                return NotFound(ApiResponse.Fail("Proje bulunamadı."));

            await _projectService.DeleteProjectAsync(id);
            return Ok(ApiResponse.Ok("Proje silindi."));
        }

        [HttpPost("{id}/evaluate")]
        public async Task<IActionResult> Evaluate(int id)
        {
            var studentId = await GetStudentIdAsync();
            if (studentId is null) return Unauthorized();

            var project = await _projectService.GetProjectDetailsAsync(id);
            if (project is null || project.StudentProfileId != studentId)
                return NotFound(ApiResponse.Fail("Proje bulunamadı."));

            var status = await _projectService.EvaluateProjectAsync(id);

            if (status != AiEvaluationStatus.Success)
            {
                // 200 with an explicit not-evaluated status: the request was valid, the
                // evaluation simply did not produce a score. Never report this as 0.
                return Ok(ApiResponse<object>.Ok(
                    new { evaluationStatus = status.ToString(), evaluated = false },
                    "Değerlendirme tamamlanamadı. Proje puanlanmamıştır."));
            }

            return Ok(ApiResponse<object>.Ok(
                new { evaluationStatus = status.ToString(), evaluated = true },
                "Proje değerlendirildi."));
        }
    }
}

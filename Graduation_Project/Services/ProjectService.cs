using Graduation_Project.DTOs.Project;
using Graduation_Project.Models;
using GraduationProject.DTOs.AI;
using GraduationProject.Repositories.Interfaces;
using Graduation_Project.Services.Interfaces;
using GraduationProject.DTOs.Project;
using GraduationProject.Models;
using GraduationProject.Repositories.Interfaces;
using GraduationProject.Services.Interfaces;

namespace Graduation_Project.Services
{
    public class ProjectService : IProjectService
    {
        private readonly IProjectRepository _projectRepository;
        private readonly IRepository<ProjectEvaluation> _projectEvaluationRepository;
        private readonly IAiEvaluationService _aiEvaluationService;

        public ProjectService(
            IProjectRepository projectRepository,
            IRepository<ProjectEvaluation> projectEvaluationRepository,
            IAiEvaluationService aiEvaluationService)
        {
            _projectRepository = projectRepository;
            _projectEvaluationRepository = projectEvaluationRepository;
            _aiEvaluationService = aiEvaluationService;
        }

        public async Task<IEnumerable<Project>> GetStudentProjectsAsync(int studentId)
        {
            return await _projectRepository.GetProjectsByStudentIdAsync(studentId);
        }

        public async Task<Project?> GetProjectDetailsAsync(int projectId)
        {
            return await _projectRepository.GetProjectWithEvaluationAsync(projectId);
        }

        public async Task<int> AddProjectAsync(int studentId, CreateProjectDto dto, string? filePath)
        {
            var project = new Project
            {
                StudentProfileId = studentId,
                Title = dto.Title,
                Description = dto.Description,
                RepositoryUrl = dto.RepositoryUrl,
                DemoUrl = dto.DemoUrl,
                FilePath = filePath,
                EvaluationStatus = ProjectEvaluationStatus.Pending
            };

            await _projectRepository.AddAsync(project);
            await _projectRepository.SaveChangesAsync();

            return project.Id;
        }

        public async Task UpdateProjectAsync(UpdateProjectDto dto)
        {
            var project = await _projectRepository.GetByIdAsync(dto.Id);
            if (project is null) return;

            project.Title = dto.Title;
            project.Description = dto.Description;
            project.RepositoryUrl = dto.RepositoryUrl;
            project.DemoUrl = dto.DemoUrl;
            project.UpdatedAt = DateTime.UtcNow;
            project.EvaluationStatus = ProjectEvaluationStatus.Pending;

            _projectRepository.Update(project);
            await _projectRepository.SaveChangesAsync();
        }

        public async Task DeleteProjectAsync(int projectId)
        {
            var project = await _projectRepository.GetByIdAsync(projectId);
            if (project is null) return;

            _projectRepository.Delete(project);
            await _projectRepository.SaveChangesAsync();
        }

        public async Task<AiEvaluationStatus> EvaluateProjectAsync(int projectId)
        {
            var project = await _projectRepository.GetProjectWithEvaluationAsync(projectId);
            if (project is null) return AiEvaluationStatus.ServiceError;

            project.EvaluationStatus = ProjectEvaluationStatus.InProgress;
            _projectRepository.Update(project);
            await _projectRepository.SaveChangesAsync();

            // Identity is stripped on this path too. Project titles and descriptions are
            // student-written and routinely contain the author's own name, an e-mail
            // address or a repository link; this call used to send them verbatim while the
            // matching path scrubbed them, so the same text was protected on one boundary
            // and not the other. The repository URL is never sent at all - it is not
            // passed here, and the scrubber redacts it if it appears in the prose.
            var identifiers = project.StudentProfile is null
                ? new List<string>()
                : IdentityTextScrubber.CollectModelBoundaryIdentifiers(project.StudentProfile);

            var scrubbedTitle = IdentityTextScrubber.Scrub(project.Title, identifiers);
            var scrubbedDescription = IdentityTextScrubber.Scrub(project.Description, identifiers);

            var result = await _aiEvaluationService.EvaluateProjectAsync(
                scrubbedTitle, scrubbedDescription);

            // A failed evaluation is not a score of zero. Mark the project Failed and leave
            // any previous evaluation untouched rather than overwriting it with a placeholder.
            if (!result.IsSuccess)
            {
                project.EvaluationStatus = ProjectEvaluationStatus.Failed;
                project.UpdatedAt = DateTime.UtcNow;
                _projectRepository.Update(project);
                await _projectRepository.SaveChangesAsync();
                return result.Status;
            }

            if (project.ProjectEvaluation is null)
            {
                var evaluation = new ProjectEvaluation
                {
                    ProjectId = project.Id,
                    Score = result.Score,
                    StrengthPoints = result.StrengthPoints,
                    WeaknessPoints = result.WeaknessPoints,
                    ImprovementSuggestions = result.ImprovementSuggestions
                };

                await _projectEvaluationRepository.AddAsync(evaluation);
            }
            else
            {
                project.ProjectEvaluation.Score = result.Score;
                project.ProjectEvaluation.StrengthPoints = result.StrengthPoints;
                project.ProjectEvaluation.WeaknessPoints = result.WeaknessPoints;
                project.ProjectEvaluation.ImprovementSuggestions = result.ImprovementSuggestions;
                project.ProjectEvaluation.UpdatedAt = DateTime.UtcNow;

                _projectEvaluationRepository.Update(project.ProjectEvaluation);
            }

            project.EvaluationStatus = ProjectEvaluationStatus.Evaluated;
            project.UpdatedAt = DateTime.UtcNow;
            _projectRepository.Update(project);

            await _projectEvaluationRepository.SaveChangesAsync();

            return AiEvaluationStatus.Success;
        }
    }
}
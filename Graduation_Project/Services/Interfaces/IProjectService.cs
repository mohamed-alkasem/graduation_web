using Graduation_Project.DTOs.Project;
using Graduation_Project.Models;
using GraduationProject.DTOs.AI;
using GraduationProject.DTOs.Project;
using GraduationProject.Models;

namespace Graduation_Project.Services.Interfaces
{
    public interface IProjectService
    {
        Task<IEnumerable<Project>> GetStudentProjectsAsync(int studentId);
        Task<Project?> GetProjectDetailsAsync(int projectId);
        Task<int> AddProjectAsync(int studentId, CreateProjectDto dto, string? filePath);
        Task UpdateProjectAsync(UpdateProjectDto dto);
        Task DeleteProjectAsync(int projectId);
        /// <summary>
        /// Runs the AI evaluation for a project.
        /// Returns the outcome so callers can distinguish a completed evaluation from a
        /// failed one. A failure never persists a score.
        /// </summary>
        Task<AiEvaluationStatus> EvaluateProjectAsync(int projectId);
    }
}
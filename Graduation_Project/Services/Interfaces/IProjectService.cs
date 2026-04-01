using Graduation_Project.DTOs.Project;
using Graduation_Project.Models;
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
        Task EvaluateProjectAsync(int projectId);
    }
}
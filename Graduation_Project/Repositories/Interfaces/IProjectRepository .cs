using GraduationProject.Models;

namespace GraduationProject.Repositories.Interfaces
{
    public interface IProjectRepository : IRepository<Project>
    {
        Task<Project?> GetProjectWithEvaluationAsync(int projectId);
        Task<IEnumerable<Project>> GetProjectsByStudentIdAsync(int studentId);
    }
}
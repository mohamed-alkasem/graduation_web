using GraduationProject.Data;
using GraduationProject.Models;
using GraduationProject.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GraduationProject.Repositories
{
    public class ProjectRepository(ApplicationDbContext context)
        : Repository<Project>(context), IProjectRepository
    {
        public async Task<Project?> GetProjectWithEvaluationAsync(int projectId)
        {
            return await _context.Projects
                .Include(p => p.ProjectEvaluation)
                .FirstOrDefaultAsync(p => p.Id == projectId);
        }

        public async Task<IEnumerable<Project>> GetProjectsByStudentIdAsync(int studentId)
        {
            return await _context.Projects
                .Where(p => p.StudentProfileId == studentId)
                .Include(p => p.ProjectEvaluation)
                .ToListAsync();
        }
    }
}
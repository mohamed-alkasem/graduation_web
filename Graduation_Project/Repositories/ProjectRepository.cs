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
            // StudentProfile, its User and its other projects are loaded because the
            // evaluation path scrubs identity out of the project text before the model
            // call, and the identifier list is built from exactly those fields (name,
            // e-mail, phone, profile links, institution, and every project's repository
            // and demo URL).
            return await _context.Projects
                .Include(p => p.ProjectEvaluation)
                .Include(p => p.StudentProfile)
                    .ThenInclude(sp => sp.User)
                .Include(p => p.StudentProfile)
                    .ThenInclude(sp => sp.Projects)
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
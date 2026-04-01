using GraduationProject.Data;
using Graduation_Project.Models;
using Graduation_Project.Repositories.Interfaces;
using GraduationProject.Data;
using GraduationProject.Models;
using GraduationProject.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Graduation_Project.Repositories
{
    public class StudentRepository : Repository<StudentProfile>, IStudentRepository
    {
        public StudentRepository(ApplicationDbContext context) : base(context)
        {
        }

        public async Task<StudentProfile?> GetByUserIdAsync(string userId)
        {
            return await _context.StudentProfiles
                .Include(x => x.User)
                .FirstOrDefaultAsync(x => x.UserId == userId);
        }

        public async Task<StudentProfile?> GetStudentWithProjectsAsync(int studentId)
        {
            return await _context.StudentProfiles
                .Include(s => s.User)
                .Include(s => s.Projects)
                    .ThenInclude(p => p.ProjectEvaluation)
                .FirstOrDefaultAsync(s => s.Id == studentId);
        }

        public async Task<StudentProfile?> GetStudentWithSkillsAsync(int studentId)
        {
            return await _context.StudentProfiles
                .Include(s => s.User)
                .Include(s => s.StudentSkills)
                    .ThenInclude(ss => ss.Skill)
                .FirstOrDefaultAsync(s => s.Id == studentId);
        }

        public async Task<StudentProfile?> GetFullStudentProfileByUserIdAsync(string userId)
        {
            return await _context.StudentProfiles
                .Include(s => s.User)
                .Include(s => s.Projects)
                    .ThenInclude(p => p.ProjectEvaluation)
                .Include(s => s.StudentSkills)
                    .ThenInclude(ss => ss.Skill)
                .FirstOrDefaultAsync(s => s.UserId == userId);
        }
        public IQueryable<StudentProfile> GetAllQueryable()
        {
            return _context.StudentProfiles.AsQueryable();
        }

        public async Task<StudentProfile?> GetFullStudentProfileByIdAsync(int studentId)
        {
            return await _context.StudentProfiles
                .Include(s => s.User)
                .Include(s => s.Projects)
                    .ThenInclude(p => p.ProjectEvaluation)
                .Include(s => s.StudentSkills)
                    .ThenInclude(ss => ss.Skill)
                .FirstOrDefaultAsync(s => s.Id == studentId);
        }

    }
}
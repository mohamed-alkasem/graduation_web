using Graduation_Project.Models;
using GraduationProject.Models;
using GraduationProject.Repositories.Interfaces;

namespace Graduation_Project.Repositories.Interfaces
{
    public interface IStudentRepository : IRepository<StudentProfile>
    {
        Task<StudentProfile?> GetByUserIdAsync(string userId);
        Task<StudentProfile?> GetStudentWithProjectsAsync(int studentId);
        Task<StudentProfile?> GetStudentWithSkillsAsync(int studentId);
        Task<StudentProfile?> GetFullStudentProfileByUserIdAsync(string userId);
        IQueryable<StudentProfile> GetAllQueryable();
        Task<StudentProfile?> GetFullStudentProfileByIdAsync(int studentId);

    }
}
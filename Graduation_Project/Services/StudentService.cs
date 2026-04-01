using Graduation_Project.DTOs.Student;
using Graduation_Project.Models;
using Graduation_Project.Repositories.Interfaces;
using Graduation_Project.Services.Interfaces;
using Graduation_Project.ViewModels.Cv;
using GraduationProject.Models;

namespace Graduation_Project.Services
{
    public class StudentService : IStudentService
    {
        private readonly IStudentRepository _studentRepository;

        public StudentService(IStudentRepository studentRepository)
        {
            _studentRepository = studentRepository;
        }

        public async Task<StudentProfile?> GetByUserIdAsync(string userId)
        {
            return await _studentRepository.GetByUserIdAsync(userId);
        }

        public async Task<StudentProfile?> GetStudentWithProjectsAsync(int studentId)
        {
            return await _studentRepository.GetStudentWithProjectsAsync(studentId);
        }

        public async Task<StudentProfile?> GetFullStudentProfileByUserIdAsync(string userId)
        {
            return await _studentRepository.GetFullStudentProfileByUserIdAsync(userId);
        }

        public async Task<bool> UpdateProfileAsync(string userId, UpdateStudentProfileDto dto)
        {
            var student = await _studentRepository.GetByUserIdAsync(userId);
            if (student is null || student.User is null)
                return false;

            student.User.FullName = dto.FullName;
            student.User.PhoneNumber = dto.PhoneNumber;

            student.University = dto.University;
            student.Faculty = dto.Faculty;
            student.Major = dto.Major;
            student.AcademicYear = dto.AcademicYear;
            student.Bio = dto.Bio;
            student.LinkedInUrl = dto.LinkedInUrl;
            student.GitHubUrl = dto.GitHubUrl;
            student.PortfolioUrl = dto.PortfolioUrl;
            student.UpdatedAt = DateTime.UtcNow;

            _studentRepository.Update(student);
            await _studentRepository.SaveChangesAsync();
            return true;
        }

        public async Task<CvViewModel?> BuildCvAsync(string userId)
        {
            var student = await _studentRepository.GetFullStudentProfileByUserIdAsync(userId);
            if (student is null || student.User is null)
                return null;

            return new CvViewModel
            {
                FullName = student.User.FullName,
                Email = student.User.Email ?? string.Empty,
                PhoneNumber = student.User.PhoneNumber,
                University = student.University,
                Faculty = student.Faculty,
                Major = student.Major,
                AcademicYear = student.AcademicYear,
                Bio = student.Bio,
                LinkedInUrl = student.LinkedInUrl,
                GitHubUrl = student.GitHubUrl,
                PortfolioUrl = student.PortfolioUrl,
                Skills = student.StudentSkills.Select(x => x.Skill.Name).ToList(),
                Projects = student.Projects.OrderByDescending(x => x.CreatedAt).ToList()
            };
        }
        public async Task<StudentProfile?> GetFullStudentProfileByIdAsync(int studentId)
        {
            return await _studentRepository.GetFullStudentProfileByIdAsync(studentId);
        }
    }
}
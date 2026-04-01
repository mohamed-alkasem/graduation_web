using Graduation_Project.DTOs.Student;
using Graduation_Project.Models;
using Graduation_Project.Repositories.Interfaces;
using Graduation_Project.Services.Interfaces;
using Graduation_Project.ViewModels.Cv;
using GraduationProject.Models;
using GraduationProject.Repositories.Interfaces;

namespace Graduation_Project.Services
{
    public class StudentService : IStudentService
    {
        private readonly IStudentRepository _studentRepository;
        private readonly ISkillRepository _skillRepository;

        public StudentService(
            IStudentRepository studentRepository,
            ISkillRepository skillRepository)
        {
            _studentRepository = studentRepository;
            _skillRepository = skillRepository;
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

        public async Task<StudentProfile?> GetFullStudentProfileByIdAsync(int studentId)
        {
            return await _studentRepository.GetFullStudentProfileByIdAsync(studentId);
        }

        public async Task<bool> UpdateProfileAsync(string userId, UpdateStudentProfileDto dto)
        {
            var student = await _studentRepository.GetFullStudentProfileByUserIdAsync(userId);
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

            var parsedSkillNames = (dto.SkillsText ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var allSkills = (await _skillRepository.GetAllAsync()).ToList();

            var finalSkills = new List<Skill>();

            foreach (var skillName in parsedSkillNames)
            {
                var existingSkill = allSkills.FirstOrDefault(s =>
                    s.Name.Equals(skillName, StringComparison.OrdinalIgnoreCase));

                if (existingSkill is not null)
                {
                    finalSkills.Add(existingSkill);
                    continue;
                }

                var newSkill = new Skill
                {
                    Name = skillName
                };

                await _skillRepository.AddAsync(newSkill);
                allSkills.Add(newSkill);
                finalSkills.Add(newSkill);
            }

            student.StudentSkills.Clear();

            foreach (var skill in finalSkills)
            {
                student.StudentSkills.Add(new StudentSkill
                {
                    StudentProfileId = student.Id,
                    Skill = skill
                });
            }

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
    }
}
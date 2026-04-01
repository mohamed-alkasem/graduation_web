using Graduation_Project.DTOs.Student;
using Graduation_Project.Models;
using Graduation_Project.ViewModels.Cv;
using GraduationProject.Models;

namespace Graduation_Project.Services.Interfaces
{
    public interface IStudentService
    {
        Task<StudentProfile?> GetByUserIdAsync(string userId);
        Task<StudentProfile?> GetStudentWithProjectsAsync(int studentId);
        Task<StudentProfile?> GetFullStudentProfileByUserIdAsync(string userId);

        Task<bool> UpdateProfileAsync(string userId, UpdateStudentProfileDto dto);
        Task<CvViewModel?> BuildCvAsync(string userId);
        Task<StudentProfile?> GetFullStudentProfileByIdAsync(int studentId);

    }
}
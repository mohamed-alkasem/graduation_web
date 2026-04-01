using GraduationProject.Models.Common;
using GraduationProject.Models.Identity;
using static System.Net.Mime.MediaTypeNames;

namespace GraduationProject.Models
{
    public class StudentProfile : BaseEntity
    {
        public string UserId { get; set; } = string.Empty;
        public ApplicationUser User { get; set; } = null!;

        public string University { get; set; } = string.Empty;
        public string Faculty { get; set; } = string.Empty;
        public string Major { get; set; } = string.Empty;
        public int AcademicYear { get; set; }

        public string? Bio { get; set; }
        public string? LinkedInUrl { get; set; }
        public string? GitHubUrl { get; set; }
        public string? PortfolioUrl { get; set; }

        public ICollection<Project> Projects { get; set; } = new List<Project>();
        public ICollection<StudentSkill> StudentSkills { get; set; } = new List<StudentSkill>();
        public ICollection<Application> Applications { get; set; } = new List<Application>();
    }
}
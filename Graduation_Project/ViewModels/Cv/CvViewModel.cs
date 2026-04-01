using Graduation_Project.Models;
using GraduationProject.Models;

namespace Graduation_Project.ViewModels.Cv
{
    public class CvViewModel
    {
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }

        public string University { get; set; } = string.Empty;
        public string Faculty { get; set; } = string.Empty;
        public string Major { get; set; } = string.Empty;
        public int AcademicYear { get; set; }

        public string? Bio { get; set; }
        public string? LinkedInUrl { get; set; }
        public string? GitHubUrl { get; set; }
        public string? PortfolioUrl { get; set; }

        public List<string> Skills { get; set; } = new();
        public List<Project> Projects { get; set; } = new();
    }
}
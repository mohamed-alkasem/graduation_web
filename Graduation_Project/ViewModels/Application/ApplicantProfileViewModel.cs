using GraduationProject.Models;

namespace Graduation_Project.ViewModels.Applications
{
    public class ApplicantProfileViewModel
    {
        public int ApplicationId { get; set; }
        public int OpportunityId { get; set; }
        public bool IsBlindApplication { get; set; }

        public string? FullName { get; set; }
        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }

        public string University { get; set; } = string.Empty;
        public string Faculty { get; set; } = string.Empty;
        public string Major { get; set; } = string.Empty;
        public int AcademicYear { get; set; }

        public string? Bio { get; set; }
        public string? LinkedInUrl { get; set; }
        public string? GitHubUrl { get; set; }
        public string? PortfolioUrl { get; set; }

        public decimal MatchPercentage { get; set; }
        public string? MatchSummary { get; set; }
        public string CvFilePath { get; set; } = string.Empty;

        public List<string> Skills { get; set; } = new();
        public List<Project> Projects { get; set; } = new();
    }
}
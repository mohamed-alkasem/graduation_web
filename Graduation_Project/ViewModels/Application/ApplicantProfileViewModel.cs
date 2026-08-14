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

        /// <summary>Weighted total. Null means not evaluated - never render it as 0.</summary>
        public decimal? MatchPercentage { get; set; }

        /// <summary>Component 1 of 3. Null when not evaluated.</summary>
        public decimal? TechnicalSkillFitScore { get; set; }

        /// <summary>Component 2 of 3. Null when not evaluated.</summary>
        public decimal? ProjectQualityScore { get; set; }

        /// <summary>Component 3 of 3. Null when not evaluated.</summary>
        public decimal? DomainRelevanceScore { get; set; }

        /// <summary>Configured weights, so the view can show how the total was formed.</summary>
        public decimal TechnicalSkillFitWeight { get; set; }
        public decimal ProjectQualityWeight { get; set; }
        public decimal DomainRelevanceWeight { get; set; }

        public bool IsMatchEvaluated { get; set; }

        public string? MatchSummary { get; set; }
        public string CvFilePath { get; set; } = string.Empty;

        public List<string> Skills { get; set; } = new();
        public List<Project> Projects { get; set; } = new();
    }
}
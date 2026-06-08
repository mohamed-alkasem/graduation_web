using GraduationProject.Models.Common;

namespace GraduationProject.Models
{
    public class Application : BaseEntity
    {
        public int StudentProfileId { get; set; }
        public StudentProfile StudentProfile { get; set; } = null!;

        public int OpportunityId { get; set; }
        public Opportunity Opportunity { get; set; } = null!;

        public string CvFilePath { get; set; } = string.Empty;
        public decimal MatchPercentage { get; set; }
        public string? MatchSummary { get; set; }

        public bool IsBlindApplication { get; set; } = false;

        public ApplicationStatus Status { get; set; } = ApplicationStatus.Pending;
        public bool IsIdentityRevealed { get; set; } = false;
    }
}
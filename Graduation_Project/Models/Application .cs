using GraduationProject.DTOs.AI;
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

        /// <summary>
        /// Weighted total of the three match components, 0-100.
        /// Null means "not evaluated" - which is NOT the same as a score of zero.
        /// Only populated when <see cref="MatchStatus"/> is Success.
        /// </summary>
        public decimal? MatchPercentage { get; set; }

        /// <summary>Component 1: overlap with the posting's required skills. Null if not evaluated.</summary>
        public decimal? TechnicalSkillFitScore { get; set; }

        /// <summary>Component 2: aggregated project evaluation scores. Null if not evaluated.</summary>
        public decimal? ProjectQualityScore { get; set; }

        /// <summary>Component 3: overlap between posting and project domains. Null if not evaluated.</summary>
        public decimal? DomainRelevanceScore { get; set; }

        /// <summary>Outcome of the match calculation, so failure is distinguishable from a low score.</summary>
        public AiEvaluationStatus MatchStatus { get; set; } = AiEvaluationStatus.ServiceError;

        public string? MatchSummary { get; set; }

        /// <summary>
        /// Comma-separated names of the match components that could not be measured for
        /// this application (for example "TechnicalSkillFit" for a posting without
        /// required skills). Null or empty when all three were measured. Stored so the
        /// employer's views can flag a score computed from fewer than three components.
        /// </summary>
        public string? UnmeasurableComponents { get; set; }

        /// <summary>True only when a real score was computed.</summary>
        public bool IsMatchEvaluated =>
            MatchStatus == AiEvaluationStatus.Success && MatchPercentage.HasValue;

        public bool IsBlindApplication { get; set; } = false;

        public ApplicationStatus Status { get; set; } = ApplicationStatus.Pending;
        public bool IsIdentityRevealed { get; set; } = false;
    }
}
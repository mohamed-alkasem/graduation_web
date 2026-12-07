using GraduationProject.DTOs.AI;

namespace GraduationProject.DTOs.Screening
{
    /// <summary>
    /// A project as shown on a screening surface. Repository and demo links are
    /// identity-bearing (a GitHub URL names its owner) and are therefore null while
    /// the application is in the blind stage.
    /// </summary>
    public sealed class ScreeningProjectDto
    {
        public int Id { get; init; }
        public string Title { get; init; } = string.Empty;

        /// <summary>
        /// Candidate-authored free text. Null while the application is in the blind
        /// stage: a project description is written in the first person and routinely
        /// identifies its author, and no amount of pattern-based scrubbing makes that
        /// reliable.
        /// </summary>
        public string? Description { get; init; }

        public string? RepositoryUrl { get; init; }
        public string? DemoUrl { get; init; }

        public decimal? EvaluationScore { get; init; }
        public string? StrengthPoints { get; init; }
        public string? WeaknessPoints { get; init; }
        public string? ImprovementSuggestions { get; init; }

        public DateTime CreatedAt { get; init; }
    }

    /// <summary>
    /// The single shape in which candidate data is exposed to a company for screening.
    ///
    /// Instances can only be produced by
    /// <see cref="Graduation_Project.Services.CandidateScreeningProjection"/>, which
    /// always applies the masking rule. There is no public constructor and every
    /// property is init-only, so a controller cannot assemble an unmasked instance —
    /// forgetting to mask is not an available mistake.
    ///
    /// Masked while the application is in the blind stage: full name, e-mail, phone,
    /// LinkedIn / GitHub / portfolio URLs, per-project repository and demo URLs, and
    /// the CV file. Free-text fields (bio, project descriptions) are additionally
    /// scrubbed of contact details and links, which routinely carry identity.
    /// </summary>
    public sealed class CandidateScreeningDto
    {
        internal CandidateScreeningDto() { }

        public int StudentProfileId { get; init; }

        /// <summary>True when identity is currently withheld from the viewer.</summary>
        public bool IsIdentityHidden { get; init; }

        public bool IsBlindApplication { get; init; }
        public bool IsIdentityRevealed { get; init; }

        /// <summary>Name to display: the real name, or "Anonim Aday" while hidden.</summary>
        public string DisplayName { get; init; } = string.Empty;

        // --- identity: null whenever IsIdentityHidden is true ---
        public string? FullName { get; init; }
        public string? Email { get; init; }
        public string? PhoneNumber { get; init; }
        public string? LinkedInUrl { get; init; }
        public string? GitHubUrl { get; init; }
        public string? PortfolioUrl { get; init; }

        // --- institution and degree: null whenever IsIdentityHidden is true ---
        // In a cohort of thirty these four fields together identify a candidate as
        // effectively as a name, so blind screening cannot expose them. Skills, project
        // titles and evaluation scores remain, which is what a company screens on.
        public string? University { get; init; }
        public string? Faculty { get; init; }
        public string? Major { get; init; }
        public int? AcademicYear { get; init; }

        /// <summary>Candidate-authored free text. Null while identity is hidden.</summary>
        public string? Bio { get; init; }

        public IReadOnlyList<string> Skills { get; init; } = Array.Empty<string>();
        public IReadOnlyList<ScreeningProjectDto> Projects { get; init; } = Array.Empty<ScreeningProjectDto>();

        // --- CV: never exposed while identity is hidden ---
        /// <summary>
        /// True only when the viewer may fetch the CV. The path itself is deliberately
        /// not exposed; the CV is served by an authorised action, never as a static file.
        /// </summary>
        public bool IsCvAccessible { get; init; }

        // --- application metadata (not candidate identity) ---
        public int? ApplicationId { get; init; }
        public int? OpportunityId { get; init; }
        public GraduationProject.Models.ApplicationStatus? Status { get; init; }

        // --- match score ---
        public decimal? MatchPercentage { get; init; }
        public decimal? TechnicalSkillFitScore { get; init; }
        public decimal? ProjectQualityScore { get; init; }
        public decimal? DomainRelevanceScore { get; init; }
        public AiEvaluationStatus? MatchStatus { get; init; }
        public string? MatchSummary { get; init; }

        /// <summary>
        /// Components that could not be measured for this application. Each scores 0 and
        /// the weights are not renormalised, so the views flag the score as computed from
        /// fewer than three components.
        /// </summary>
        public IReadOnlyList<string> UnmeasurableComponents { get; init; } = Array.Empty<string>();

        public bool HasUnmeasurableComponents => UnmeasurableComponents.Count > 0;

        public bool IsMatchEvaluated =>
            MatchStatus == AiEvaluationStatus.Success && MatchPercentage.HasValue;
    }
}

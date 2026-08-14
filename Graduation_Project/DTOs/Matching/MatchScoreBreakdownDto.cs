using GraduationProject.DTOs.AI;

namespace GraduationProject.DTOs.Matching
{
    /// <summary>
    /// One component of the match score: its raw 0-100 value, the weight applied to it,
    /// and the contribution that results. Exposed so the breakdown can be shown to the
    /// user rather than only a single opaque total.
    /// </summary>
    public sealed class MatchComponentDto
    {
        public string Name { get; init; } = string.Empty;

        /// <summary>Turkish label for display.</summary>
        public string DisplayName { get; init; } = string.Empty;

        /// <summary>Component value, clamped to 0-100 before weighting.</summary>
        public decimal Score { get; init; }

        public decimal Weight { get; init; }

        /// <summary>Score * Weight. The weighted total is the sum of these.</summary>
        public decimal Contribution { get; init; }

        /// <summary>
        /// Why the component has the value it has - matched and missing tags, project
        /// counts, or the reason it could not be measured.
        /// </summary>
        public string Explanation { get; init; } = string.Empty;

        /// <summary>
        /// False when the underlying data does not exist (no required skills on the
        /// posting, no evaluated projects). The component still scores 0 and is still
        /// weighted, but the UI can say why.
        /// </summary>
        public bool IsMeasurable { get; init; } = true;
    }

    /// <summary>
    /// The full result of a match calculation: every component and the weighted total.
    /// </summary>
    public sealed class MatchScoreBreakdownDto
    {
        public IReadOnlyList<MatchComponentDto> Components { get; init; } = Array.Empty<MatchComponentDto>();

        /// <summary>
        /// Weighted sum of the components, 0-100. Meaningful only when
        /// <see cref="Status"/> is Success.
        /// </summary>
        public decimal WeightedTotal { get; init; }

        public AiEvaluationStatus Status { get; init; } = AiEvaluationStatus.Success;

        public string? FailureReason { get; init; }

        public bool IsSuccess => Status == AiEvaluationStatus.Success;

        /// <summary>Turkish summary generated in C# from the component values.</summary>
        public string Summary { get; init; } = string.Empty;

        public IReadOnlyList<string> MatchedSkills { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> MissingSkills { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> MatchedDomains { get; init; } = Array.Empty<string>();

        public int ProjectsConsidered { get; init; }
        public int EvaluatedProjectsConsidered { get; init; }

        public MatchComponentDto? this[string name] =>
            Components.FirstOrDefault(c => c.Name == name);
    }
}

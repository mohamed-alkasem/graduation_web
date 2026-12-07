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

        /// <summary>
        /// Required skills the candidate declared on their profile but that the model did
        /// not find in any project text. They do not count towards skill fit; they are
        /// listed so the employer can see the claim and the absence of evidence together.
        /// </summary>
        public IReadOnlyList<string> DeclaredNotEvidencedSkills { get; init; } = Array.Empty<string>();

        /// <summary>
        /// Names of the components that could not be measured (for example a posting with
        /// no required skills). Such a component scores 0 and the weights are not
        /// renormalised, so the employer is told which components are missing.
        /// </summary>
        public IReadOnlyList<string> UnmeasurableComponents =>
            Components.Where(c => !c.IsMeasurable).Select(c => c.Name).ToList();

        /// <summary>
        /// True when this calculation extracted the posting's tags afresh (first
        /// application to this version of the posting) rather than reusing the stored
        /// ones. The caller persists the posting when this is set.
        /// </summary>
        public bool PostingTagsRefreshed { get; set; }

        public int ProjectsConsidered { get; init; }
        public int EvaluatedProjectsConsidered { get; init; }

        public MatchComponentDto? this[string name] =>
            Components.FirstOrDefault(c => c.Name == name);
    }
}

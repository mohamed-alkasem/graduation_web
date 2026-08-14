using System.Text.RegularExpressions;
using GraduationProject.DTOs.AI;
using GraduationProject.DTOs.Matching;
using GraduationProject.Models;
using GraduationProject.Options;
using GraduationProject.Services.Interfaces;
using Microsoft.Extensions.Options;

namespace Graduation_Project.Services
{
    /// <summary>
    /// Computes the candidate-posting match score as a weighted sum of three components:
    /// technical skill fit, project quality and domain relevance.
    ///
    /// The model is asked only to extract skill and domain tags from free text, and to
    /// score project quality (which it already did). Every arithmetic step - overlap
    /// ratios, aggregation, clamping and weighting - happens here in C# so the result is
    /// reproducible and unit-testable.
    ///
    /// Education and soft skills are not components: the schema has no verified education
    /// entity and no soft-skill data, so they cannot be scored honestly.
    /// </summary>
    public class MatchScoreCalculator : IMatchScoreCalculator
    {
        public const string TechnicalSkillFitComponent = "TechnicalSkillFit";
        public const string ProjectQualityComponent = "ProjectQuality";
        public const string DomainRelevanceComponent = "DomainRelevance";

        private readonly IAiEvaluationService _aiEvaluationService;
        private readonly MatchWeightsOptions _weights;
        private readonly ILogger<MatchScoreCalculator> _logger;

        public MatchScoreCalculator(
            IAiEvaluationService aiEvaluationService,
            IOptions<MatchWeightsOptions> weights,
            ILogger<MatchScoreCalculator> logger)
        {
            _aiEvaluationService = aiEvaluationService;
            _weights = weights.Value;
            _logger = logger;
        }

        public async Task<MatchScoreBreakdownDto> CalculateAsync(
            StudentProfile student,
            Opportunity opportunity)
        {
            ArgumentNullException.ThrowIfNull(student);
            ArgumentNullException.ThrowIfNull(opportunity);

            // Only the sanitised projection ever reaches the model.
            var payload = CandidatePayloadBuilder.Build(student);

            var candidateTags = await _aiEvaluationService.ExtractSkillsAndDomainsAsync(
                payload.ToPromptText());

            if (!candidateTags.IsSuccess)
            {
                _logger.LogWarning(
                    "Match calculation aborted: candidate tag extraction returned {Status} ({Reason}).",
                    candidateTags.Status, candidateTags.FailureReason);

                return Failed(candidateTags.Status,
                    $"Candidate tag extraction failed: {candidateTags.FailureReason}");
            }

            var postingText = $"""
                Title:
                {opportunity.Title}

                Description:
                {opportunity.Description}

                Required Skills:
                {opportunity.RequiredSkills}

                Requirements:
                {opportunity.Requirements}
                """;

            var postingTags = await _aiEvaluationService.ExtractSkillsAndDomainsAsync(postingText);

            if (!postingTags.IsSuccess)
            {
                _logger.LogWarning(
                    "Match calculation aborted: posting tag extraction returned {Status} ({Reason}).",
                    postingTags.Status, postingTags.FailureReason);

                return Failed(postingTags.Status,
                    $"Posting tag extraction failed: {postingTags.FailureReason}");
            }

            // Required skills come from the posting's explicit field plus anything the
            // model recognised in the posting text.
            var requiredSkills = Normalize(
                ParseDelimitedSkills(opportunity.RequiredSkills).Concat(postingTags.Skills));

            // Evidenced skills come from the candidate's projects and declared tags.
            var evidencedSkills = Normalize(
                candidateTags.Skills.Concat(payload.SkillTags));

            var (skillFit, matched, missing) = ComputeSkillFit(requiredSkills, evidencedSkills);

            var evaluatedScores = (student.Projects ?? new List<Project>())
                .Where(p => p.EvaluationStatus == ProjectEvaluationStatus.Evaluated
                            && p.ProjectEvaluation is not null)
                .Select(p => p.ProjectEvaluation!.Score)
                .ToList();

            var projectQuality = ComputeProjectQuality(evaluatedScores);

            var requiredDomains = Normalize(postingTags.Domains);
            var candidateDomains = Normalize(candidateTags.Domains);
            var (domainRelevance, matchedDomains) =
                ComputeDomainRelevance(requiredDomains, candidateDomains);

            return BuildBreakdown(
                technicalSkillFit: skillFit,
                projectQuality: projectQuality,
                domainRelevance: domainRelevance,
                weights: _weights,
                matchedSkills: matched,
                missingSkills: missing,
                matchedDomains: matchedDomains,
                requiredSkillCount: requiredSkills.Count,
                requiredDomainCount: requiredDomains.Count,
                projectsConsidered: (student.Projects ?? new List<Project>()).Count,
                evaluatedProjectsConsidered: evaluatedScores.Count);
        }

        // -----------------------------------------------------------------
        // Pure arithmetic - no model, no database. Unit-tested directly.
        // -----------------------------------------------------------------

        /// <summary>Clamps a component value into 0-100.</summary>
        public static decimal Clamp(decimal value)
        {
            if (value < 0) return 0m;
            if (value > 100) return 100m;
            return value;
        }

        /// <summary>
        /// Assembles the breakdown from three raw component values. Each component is
        /// clamped to 0-100 *before* the weight is applied, so an out-of-range input
        /// cannot push the total past 100.
        /// </summary>
        public static MatchScoreBreakdownDto BuildBreakdown(
            decimal technicalSkillFit,
            decimal projectQuality,
            decimal domainRelevance,
            MatchWeightsOptions weights,
            IReadOnlyList<string>? matchedSkills = null,
            IReadOnlyList<string>? missingSkills = null,
            IReadOnlyList<string>? matchedDomains = null,
            int requiredSkillCount = 0,
            int requiredDomainCount = 0,
            int projectsConsidered = 0,
            int evaluatedProjectsConsidered = 0)
        {
            ArgumentNullException.ThrowIfNull(weights);

            matchedSkills ??= Array.Empty<string>();
            missingSkills ??= Array.Empty<string>();
            matchedDomains ??= Array.Empty<string>();

            var skillComponent = MakeComponent(
                TechnicalSkillFitComponent,
                "Teknik Beceri Uyumu",
                technicalSkillFit,
                (decimal)weights.TechnicalSkillFit,
                requiredSkillCount == 0
                    ? "İlan için gerekli beceri belirtilmemiş, bu bileşen ölçülemedi."
                    : $"{matchedSkills.Count}/{requiredSkillCount} gerekli beceri projelerde kanıtlandı.",
                isMeasurable: requiredSkillCount > 0);

            var qualityComponent = MakeComponent(
                ProjectQualityComponent,
                "Proje Kalitesi",
                projectQuality,
                (decimal)weights.ProjectQuality,
                evaluatedProjectsConsidered == 0
                    ? "Değerlendirilmiş proje bulunmadığı için bu bileşen ölçülemedi."
                    : $"{evaluatedProjectsConsidered} değerlendirilmiş projenin ortalaması.",
                isMeasurable: evaluatedProjectsConsidered > 0);

            var domainComponent = MakeComponent(
                DomainRelevanceComponent,
                "Alan Uyumu",
                domainRelevance,
                (decimal)weights.DomainRelevance,
                requiredDomainCount == 0
                    ? "İlan metninden alan bilgisi çıkarılamadı, bu bileşen ölçülemedi."
                    : $"{matchedDomains.Count}/{requiredDomainCount} alan örtüştü.",
                isMeasurable: requiredDomainCount > 0);

            var components = new[] { skillComponent, qualityComponent, domainComponent };

            var total = Math.Round(components.Sum(c => c.Contribution), 2, MidpointRounding.AwayFromZero);

            return new MatchScoreBreakdownDto
            {
                Components = components,
                WeightedTotal = Clamp(total),
                Status = AiEvaluationStatus.Success,
                Summary = BuildSummary(total, components),
                MatchedSkills = matchedSkills,
                MissingSkills = missingSkills,
                MatchedDomains = matchedDomains,
                ProjectsConsidered = projectsConsidered,
                EvaluatedProjectsConsidered = evaluatedProjectsConsidered
            };
        }

        private static MatchComponentDto MakeComponent(
            string name,
            string displayName,
            decimal rawScore,
            decimal weight,
            string explanation,
            bool isMeasurable)
        {
            var clamped = Clamp(rawScore);

            return new MatchComponentDto
            {
                Name = name,
                DisplayName = displayName,
                Score = clamped,
                Weight = weight,
                Contribution = clamped * weight,
                Explanation = explanation,
                IsMeasurable = isMeasurable
            };
        }

        /// <summary>
        /// Technical skill fit = share of the posting's required skills that are
        /// evidenced by the candidate, as a percentage.
        /// </summary>
        public static (decimal Score, List<string> Matched, List<string> Missing) ComputeSkillFit(
            IReadOnlyCollection<string> requiredSkills,
            IReadOnlyCollection<string> evidencedSkills)
        {
            var matched = new List<string>();
            var missing = new List<string>();

            foreach (var required in requiredSkills)
            {
                if (evidencedSkills.Any(evidenced => TagsMatch(required, evidenced)))
                    matched.Add(required);
                else
                    missing.Add(required);
            }

            if (requiredSkills.Count == 0)
                return (0m, matched, missing);

            var score = 100m * matched.Count / requiredSkills.Count;
            return (Clamp(score), matched, missing);
        }

        /// <summary>
        /// Project quality = mean of the AI evaluation scores of the candidate's
        /// evaluated projects. Projects that failed evaluation contribute nothing and
        /// are not counted as zeros.
        /// </summary>
        public static decimal ComputeProjectQuality(IReadOnlyCollection<decimal> evaluatedProjectScores)
        {
            if (evaluatedProjectScores.Count == 0)
                return 0m;

            var mean = evaluatedProjectScores.Sum() / evaluatedProjectScores.Count;
            return Clamp(mean);
        }

        /// <summary>
        /// Domain relevance = share of the posting's domains also present among the
        /// candidate's project domains.
        /// </summary>
        public static (decimal Score, List<string> Matched) ComputeDomainRelevance(
            IReadOnlyCollection<string> requiredDomains,
            IReadOnlyCollection<string> candidateDomains)
        {
            var matched = requiredDomains
                .Where(required => candidateDomains.Any(candidate => TagsMatch(required, candidate)))
                .ToList();

            if (requiredDomains.Count == 0)
                return (0m, matched);

            var score = 100m * matched.Count / requiredDomains.Count;
            return (Clamp(score), matched);
        }

        /// <summary>
        /// Two tags match when they are equal after normalisation, or when one contains
        /// the other. The length guard keeps short tags such as "go" or "r" from
        /// matching every word that happens to contain those letters.
        /// </summary>
        public static bool TagsMatch(string a, string b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
                return false;

            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
                return true;

            const int minimumLengthForSubstringMatch = 3;

            if (a.Length >= minimumLengthForSubstringMatch &&
                b.Contains(a, StringComparison.OrdinalIgnoreCase))
                return true;

            if (b.Length >= minimumLengthForSubstringMatch &&
                a.Contains(b, StringComparison.OrdinalIgnoreCase))
                return true;

            return false;
        }

        /// <summary>Splits a free-text required-skills field on common separators.</summary>
        public static List<string> ParseDelimitedSkills(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return new List<string>();

            return raw
                .Split(new[] { ',', ';', '|', '/', '\n', '\r', '\t' },
                       StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
        }

        /// <summary>Lowercases, collapses whitespace, trims stray punctuation, de-duplicates.</summary>
        public static List<string> Normalize(IEnumerable<string> tags)
        {
            return tags
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => Regex.Replace(t.Trim().ToLowerInvariant(), @"\s+", " "))
                .Select(t => t.Trim('.', ',', ';', ':', '-', '_', '"', '\'', '(', ')'))
                .Where(t => t.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

        private static string BuildSummary(decimal total, IReadOnlyList<MatchComponentDto> components)
        {
            var band = total switch
            {
                >= 75m => "Yüksek uyum",
                >= 50m => "Orta uyum",
                >= 25m => "Düşük uyum",
                _ => "Çok düşük uyum"
            };

            var parts = components.Select(c =>
                $"{c.DisplayName}: {c.Score:0.#}/100 (ağırlık %{c.Weight * 100:0.#})");

            return $"{band} — toplam %{total:0.##}. " + string.Join(", ", parts) + ".";
        }

        private static MatchScoreBreakdownDto Failed(AiEvaluationStatus status, string reason) =>
            new()
            {
                Status = status,
                FailureReason = reason,
                WeightedTotal = 0m,
                Summary = string.Empty
            };
    }
}

using System.Security.Cryptography;
using System.Text;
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

            // Posting tags are extracted once per version of the posting and stored on it,
            // so every applicant to the same posting is scored against the same tags.
            var (postingTags, postingTagsRefreshed) = await GetPostingTagsAsync(opportunity);

            if (!postingTags.IsSuccess)
            {
                _logger.LogWarning(
                    "Match calculation aborted: posting tag extraction returned {Status} ({Reason}).",
                    postingTags.Status, postingTags.FailureReason);

                return Failed(postingTags.Status,
                    $"Posting tag extraction failed: {postingTags.FailureReason}");
            }

            // Required skills come from the posting's explicit RequiredSkills field and
            // nothing else. They used to be unioned with whatever the model recognised in
            // the posting prose, which inflated the denominator with tags the employer
            // never asked for and made the score depend on the model's reading of the
            // advert. The denominator is now exactly what the employer typed.
            var requiredSkills = Normalize(ParseDelimitedSkills(opportunity.RequiredSkills));

            // Evidenced skills are the skills the model found in the candidate's project
            // text, and nothing else. Declared profile tags used to be unioned in, which let
            // a typed claim raise the skill-fit component (45% of the score) without any
            // supporting project. They are now kept apart and reported as declared but not
            // evidenced.
            var evidencedSkills = Normalize(candidateTags.Skills);
            var declaredSkills = Normalize(CandidatePayloadBuilder.DeclaredSkills(student));

            var evaluatedScores = (student.Projects ?? new List<Project>())
                .Where(p => p.EvaluationStatus == ProjectEvaluationStatus.Evaluated
                            && p.ProjectEvaluation is not null)
                .Select(p => p.ProjectEvaluation!.Score)
                .ToList();

            var breakdown = Score(
                requiredSkills: requiredSkills,
                evidencedSkills: evidencedSkills,
                evaluatedProjectScores: evaluatedScores,
                postingDomains: Normalize(postingTags.Domains),
                candidateDomains: Normalize(candidateTags.Domains),
                weights: _weights,
                projectsConsidered: (student.Projects ?? new List<Project>()).Count,
                declaredSkills: declaredSkills);

            breakdown.PostingTagsRefreshed = postingTagsRefreshed;
            return breakdown;
        }

        /// <summary>
        /// Returns the posting's tags, extracting them only when the stored ones were
        /// produced from a different version of the posting text (or never produced).
        /// On a fresh extraction the tags and the text hash are written onto the entity;
        /// the caller saves it.
        /// </summary>
        private async Task<(SkillTagExtractionResultDto Tags, bool Refreshed)> GetPostingTagsAsync(
            Opportunity opportunity)
        {
            var postingText = BuildPostingText(opportunity);
            var hash = PostingTextHash(postingText);

            if (string.Equals(opportunity.TagSourceHash, hash, StringComparison.Ordinal)
                && opportunity.ExtractedSkillTags is not null
                && opportunity.ExtractedDomainTags is not null)
            {
                return (new SkillTagExtractionResultDto
                {
                    Status = AiEvaluationStatus.Success,
                    Skills = SplitStoredTags(opportunity.ExtractedSkillTags),
                    Domains = SplitStoredTags(opportunity.ExtractedDomainTags)
                }, false);
            }

            var extracted = await _aiEvaluationService.ExtractSkillsAndDomainsAsync(postingText);

            if (!extracted.IsSuccess)
                return (extracted, false);

            opportunity.ExtractedSkillTags = JoinStoredTags(extracted.Skills);
            opportunity.ExtractedDomainTags = JoinStoredTags(extracted.Domains);
            opportunity.TagSourceHash = hash;
            opportunity.TagsExtractedAt = DateTime.UtcNow;

            return (extracted, true);
        }

        /// <summary>SHA-256 of the posting text, as upper-case hex: the posting's version key.</summary>
        public static string PostingTextHash(string postingText)
        {
            ArgumentNullException.ThrowIfNull(postingText);
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(postingText)));
        }

        private static string JoinStoredTags(IEnumerable<string> tags) =>
            string.Join("\n", tags);

        private static List<string> SplitStoredTags(string stored) =>
            stored.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();

        /// <summary>
        /// The posting text handed to the model for tag extraction.
        ///
        /// Exposed so an offline evaluation sends byte-for-byte what the running system
        /// sends, rather than its own approximation of it.
        /// </summary>
        public static string BuildPostingText(Opportunity opportunity)
        {
            ArgumentNullException.ThrowIfNull(opportunity);

            return $"""
                Title:
                {opportunity.Title}

                Description:
                {opportunity.Description}

                Required Skills:
                {opportunity.RequiredSkills}

                Requirements:
                {opportunity.Requirements}
                """;
        }

        /// <summary>
        /// Scores a candidate against a posting from tag sets that have already been
        /// extracted. This is the whole of the scoring arithmetic; <see cref="CalculateAsync"/>
        /// is just this method plus the two model calls that produce its inputs.
        ///
        /// Exposed so an offline evaluation can score many candidate-posting pairs from
        /// one set of extracted tags without re-calling the model, and without any
        /// duplicate of the formulas living outside this class.
        /// </summary>
        public static MatchScoreBreakdownDto Score(
            IReadOnlyCollection<string> requiredSkills,
            IReadOnlyCollection<string> evidencedSkills,
            IReadOnlyCollection<decimal> evaluatedProjectScores,
            IReadOnlyCollection<string> postingDomains,
            IReadOnlyCollection<string> candidateDomains,
            MatchWeightsOptions weights,
            int projectsConsidered = 0,
            IReadOnlyCollection<string>? declaredSkills = null)
        {
            var (skillFit, matched, missing) = ComputeSkillFit(requiredSkills, evidencedSkills);
            var declaredNotEvidenced = DeclaredNotEvidenced(missing, declaredSkills ?? Array.Empty<string>());
            var projectQuality = ComputeProjectQuality(evaluatedProjectScores);
            var (domainRelevance, matchedDomains) =
                ComputeDomainRelevance(postingDomains, candidateDomains);

            return BuildBreakdown(
                technicalSkillFit: skillFit,
                projectQuality: projectQuality,
                domainRelevance: domainRelevance,
                weights: weights,
                matchedSkills: matched,
                missingSkills: missing,
                matchedDomains: matchedDomains,
                requiredSkillCount: requiredSkills.Count,
                requiredDomainCount: postingDomains.Count,
                projectsConsidered: projectsConsidered,
                evaluatedProjectsConsidered: evaluatedProjectScores.Count,
                declaredNotEvidencedSkills: declaredNotEvidenced);
        }

        /// <summary>
        /// The required skills that are missing from the evidenced set but appear among
        /// the candidate's declared profile tags. Reported, never scored.
        /// </summary>
        public static List<string> DeclaredNotEvidenced(
            IReadOnlyCollection<string> missingRequiredSkills,
            IReadOnlyCollection<string> declaredSkills)
        {
            var declared = new HashSet<string>(
                declaredSkills.Select(Canonicalise), StringComparer.Ordinal);

            return missingRequiredSkills
                .Where(skill => declared.Contains(Canonicalise(skill)))
                .ToList();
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
            int evaluatedProjectsConsidered = 0,
            IReadOnlyList<string>? declaredNotEvidencedSkills = null)
        {
            ArgumentNullException.ThrowIfNull(weights);

            matchedSkills ??= Array.Empty<string>();
            missingSkills ??= Array.Empty<string>();
            matchedDomains ??= Array.Empty<string>();
            declaredNotEvidencedSkills ??= Array.Empty<string>();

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
                Summary = BuildSummary(total, components, declaredNotEvidencedSkills),
                MatchedSkills = matchedSkills,
                MissingSkills = missingSkills,
                MatchedDomains = matchedDomains,
                DeclaredNotEvidencedSkills = declaredNotEvidencedSkills,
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

            // Exact set membership on canonical forms. O(1) per lookup, and - more to the
            // point - a required skill is either evidenced or it is not.
            var evidenced = new HashSet<string>(
                evidencedSkills.Select(Canonicalise), StringComparer.Ordinal);

            foreach (var required in requiredSkills)
            {
                if (evidenced.Contains(Canonicalise(required)))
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
        /// Canonical spellings for tags that mean the same technology. Keys and values are
        /// both written in canonical form (see <see cref="Canonicalise"/>), because the map
        /// is applied after canonicalisation.
        ///
        /// Deliberately small. An alias is a statement that two names denote one
        /// technology; it is not a place to encode "related to", which is how substring
        /// matching came to treat React Native as React.
        /// </summary>
        private static readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal)
        {
            ["js"] = "javascript",
            ["ts"] = "typescript",
            ["ef core"] = "entity framework core",
            ["efcore"] = "entity framework core",
            ["dotnet"] = "net",
            ["mssql"] = "sql server",
            ["mssql server"] = "sql server",
            ["postgres"] = "postgresql",
            ["psql"] = "postgresql",
            ["k8s"] = "kubernetes",
            ["py"] = "python",
            ["golang"] = "go"
        };

        /// <summary>
        /// Reduces a tag to the form used for comparison: lower-cased, punctuation
        /// removed, whitespace collapsed, then mapped through <see cref="Aliases"/>.
        ///
        /// Punctuation is dropped rather than replaced with a space so that "ef core
        /// in-memory" and "ef core inmemory" converge, while "react" and "react native"
        /// stay distinct - the two tags are different technologies and must not match.
        /// '#' and '+' survive, because "c#" and "c++" are names.
        /// </summary>
        public static string Canonicalise(string? tag)
        {
            if (string.IsNullOrWhiteSpace(tag))
                return string.Empty;

            var chars = tag
                .Trim()
                .ToLowerInvariant()
                .Where(c => char.IsLetterOrDigit(c) || c == '#' || c == '+' || char.IsWhiteSpace(c))
                .ToArray();

            var cleaned = Regex.Replace(new string(chars), @"\s+", " ").Trim();

            return Aliases.TryGetValue(cleaned, out var canonical) ? canonical : cleaned;
        }

        /// <summary>
        /// Two tags match when their canonical forms are equal. Nothing else matches:
        /// substring containment was removed because it made "react" match "react native"
        /// and "asp.net" match "asp.net core", silently crediting skills the candidate had
        /// not evidenced.
        /// </summary>
        public static bool TagsMatch(string a, string b)
        {
            var left = Canonicalise(a);

            if (left.Length == 0)
                return false;

            return string.Equals(left, Canonicalise(b), StringComparison.Ordinal);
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

        /// <summary>
        /// Canonicalises every tag and de-duplicates. There is one normalisation
        /// definition in the system - <see cref="Canonicalise"/> - so a tag set and the
        /// comparison performed on it cannot disagree.
        /// </summary>
        public static List<string> Normalize(IEnumerable<string> tags)
        {
            return tags
                .Select(Canonicalise)
                .Where(t => t.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

        private static string BuildSummary(
            decimal total,
            IReadOnlyList<MatchComponentDto> components,
            IReadOnlyList<string> declaredNotEvidencedSkills)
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

            var summary = $"{band} — toplam %{total:0.##}. " + string.Join(", ", parts) + ".";

            // A component that cannot be measured scores 0 and the weights are not
            // renormalised, which lowers the total and the band. Say so in the text the
            // employer reads, rather than letting a lower label look like a weaker match.
            var unmeasurable = components.Where(c => !c.IsMeasurable).Select(c => c.DisplayName).ToList();
            if (unmeasurable.Count > 0)
            {
                summary += $" Not: {string.Join(", ", unmeasurable)} ölçülemedi; skor üç bileşenden " +
                           "azıyla hesaplandı ve ağırlıklar yeniden dağıtılmadı.";
            }

            if (declaredNotEvidencedSkills.Count > 0)
            {
                summary += " Profilde beyan edilen ancak projelerde kanıtlanmayan gerekli beceriler: " +
                           $"{string.Join(", ", declaredNotEvidencedSkills)} (beceri uyumuna dahil edilmedi).";
            }

            return summary;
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

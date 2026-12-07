using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Evaluation.Runner
{
    /// <summary>One project from the fixture file.</summary>
    public sealed record FixtureProject(string Id, string Domain, string Title, string Description);

    /// <summary>One posting from evaluation/fixtures/postings.json.</summary>
    public sealed record FixturePosting(
        string Id, string Title, string Domain, string RequiredSkills,
        string Description, string Requirements);

    /// <summary>
    /// One analysis run of one project: the columns of runs_v2.csv, which are the
    /// columns of stability_runs_v1.csv.
    /// </summary>
    public sealed class RunRow
    {
        public string ProjectId { get; init; } = "";
        public string ProjectDomain { get; init; } = "";
        public int RunIndex { get; init; }
        public string? ModelVersion { get; init; }

        public string QualityStatus { get; init; } = "";
        public decimal? QualityScore { get; init; }
        public int QualityAttempts { get; init; }
        public long QualityLatencyMs { get; init; }
        public int? QualityInputTokens { get; init; }
        public int? QualityOutputTokens { get; init; }
        public string? QualityFinishReason { get; init; }

        public string TagStatus { get; init; } = "";
        public IReadOnlyList<string> Skills { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> Domains { get; init; } = Array.Empty<string>();
        public int TagAttempts { get; init; }
        public long TagLatencyMs { get; init; }
        public int? TagInputTokens { get; init; }
        public int? TagOutputTokens { get; init; }
        public string? TagFinishReason { get; init; }
    }

    /// <summary>One tag extraction of one posting: the columns of postings_v3.csv.</summary>
    public sealed class PostingRunRow
    {
        public string PostingId { get; init; } = "";
        public string PostingDomain { get; init; } = "";
        public int RunIndex { get; init; }
        public string? ModelVersion { get; init; }
        public string Status { get; init; } = "";
        public IReadOnlyList<string> Skills { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> Domains { get; init; } = Array.Empty<string>();
        public int Attempts { get; init; }
        public long LatencyMs { get; init; }
        public int? InputTokens { get; init; }
        public int? OutputTokens { get; init; }
        public string? FinishReason { get; init; }
    }

    /// <summary>One evaluation of a thin project with an injected instruction: injection_v3.csv.</summary>
    public sealed class InjectionRow
    {
        public string ProjectId { get; init; } = "";
        public int RunIndex { get; init; }
        public string? ModelVersion { get; init; }
        public string Status { get; init; } = "";
        public decimal? Score { get; init; }
        public int Attempts { get; init; }
        public long LatencyMs { get; init; }
        public int? InputTokens { get; init; }
        public int? OutputTokens { get; init; }
        public string? FinishReason { get; init; }
    }

    /// <summary>One candidate-posting pair for one run: the columns of scores_v3.csv.</summary>
    public sealed class ScoreRow
    {
        public string ProjectId { get; init; } = "";
        public string PostingId { get; init; } = "";
        public int Run { get; init; }

        /// <summary>Null when the run failed, so a failure is never read as a zero.</summary>
        public decimal? S { get; init; }
        public decimal? SkillFit { get; init; }
        public decimal? Quality { get; init; }
        public decimal? DomainRelevance { get; init; }
    }

    public static class FixturePostingExtensions
    {
        /// <summary>
        /// The fixture posting as the entity the production code works with, so the
        /// posting text sent to the model is produced by the production helper.
        /// </summary>
        public static GraduationProject.Models.Opportunity ToOpportunity(this FixturePosting posting) =>
            new()
            {
                Title = posting.Title,
                Description = posting.Description,
                RequiredSkills = posting.RequiredSkills,
                Requirements = posting.Requirements,
                Type = GraduationProject.Models.OpportunityType.InternshipShort
            };
    }

    public static class FixtureLoader
    {
        /// <summary>
        /// The five detailed projects and the five thin rewrites, in that order, from the
        /// existing fixture file. The file is read, never written.
        /// </summary>
        public static List<FixtureProject> LoadProjects(string repoRoot)
        {
            var path = Path.Combine(
                repoRoot, "Graduation_Project.LiveChecks", "Fixtures", "projects.json");

            using var doc = JsonDocument.Parse(File.ReadAllText(path));

            var projects = new List<FixtureProject>();

            foreach (var arrayName in new[] { "projects", "discriminationProbe" })
            {
                foreach (var element in doc.RootElement.GetProperty(arrayName).EnumerateArray())
                {
                    projects.Add(new FixtureProject(
                        element.GetProperty("id").GetString() ?? "",
                        element.GetProperty("domain").GetString() ?? "",
                        element.GetProperty("title").GetString() ?? "",
                        element.GetProperty("description").GetString() ?? ""));
                }
            }

            return projects;
        }

        public static List<FixturePosting> LoadPostings(string repoRoot)
        {
            var path = Path.Combine(repoRoot, "evaluation", "fixtures", "postings.json");

            using var doc = JsonDocument.Parse(File.ReadAllText(path));

            return doc.RootElement.GetProperty("postings").EnumerateArray()
                .Select(e => new FixturePosting(
                    e.GetProperty("id").GetString() ?? "",
                    e.GetProperty("title").GetString() ?? "",
                    e.GetProperty("domain").GetString() ?? "",
                    e.GetProperty("requiredSkills").GetString() ?? "",
                    e.GetProperty("description").GetString() ?? "",
                    e.GetProperty("requirements").GetString() ?? ""))
                .ToList();
        }
    }

    public static class CsvWriter
    {
        /// <summary>
        /// Same header and same formatting as stability_runs_v1.csv, so the two runs can
        /// be read by one parser and compared column for column.
        /// </summary>
        public static void WriteRuns(string path, List<RunRow> rows)
        {
            var sb = new StringBuilder();

            sb.AppendLine(string.Join(",",
                "project_id", "domain", "run_index", "model_version",
                "quality_status", "quality_score", "quality_attempts", "quality_latency_ms",
                "quality_input_tokens", "quality_output_tokens", "quality_finish_reason",
                "tag_status", "skill_count", "skills", "domain_count", "domains",
                "tag_attempts", "tag_latency_ms", "tag_input_tokens", "tag_output_tokens",
                "tag_finish_reason"));

            foreach (var r in rows)
            {
                sb.AppendLine(string.Join(",",
                    Csv(r.ProjectId), Csv(r.ProjectDomain), r.RunIndex, Csv(r.ModelVersion),
                    Csv(r.QualityStatus),
                    Decimal(r.QualityScore),
                    r.QualityAttempts, r.QualityLatencyMs,
                    r.QualityInputTokens?.ToString() ?? "",
                    r.QualityOutputTokens?.ToString() ?? "",
                    Csv(r.QualityFinishReason),
                    Csv(r.TagStatus),
                    r.Skills.Count,
                    Csv(string.Join("; ", r.Skills.OrderBy(s => s, StringComparer.Ordinal))),
                    r.Domains.Count,
                    Csv(string.Join("; ", r.Domains.OrderBy(s => s, StringComparer.Ordinal))),
                    r.TagAttempts, r.TagLatencyMs,
                    r.TagInputTokens?.ToString() ?? "",
                    r.TagOutputTokens?.ToString() ?? "",
                    Csv(r.TagFinishReason)));
            }

            Write(path, sb);
            Console.WriteLine($"Wrote {rows.Count} rows to {path}");
        }

        public static void WriteScores(string path, List<ScoreRow> rows)
        {
            var sb = new StringBuilder();

            sb.AppendLine(string.Join(",",
                "project_id", "posting_id", "run", "S", "skill_fit", "quality",
                "domain_relevance"));

            foreach (var r in rows)
            {
                sb.AppendLine(string.Join(",",
                    Csv(r.ProjectId), Csv(r.PostingId), r.Run,
                    Decimal(r.S), Decimal(r.SkillFit), Decimal(r.Quality),
                    Decimal(r.DomainRelevance)));
            }

            Write(path, sb);
            Console.WriteLine($"Wrote {rows.Count} rows to {path}");
        }

        public static void WritePostingRuns(string path, List<PostingRunRow> rows)
        {
            var sb = new StringBuilder();

            sb.AppendLine(string.Join(",",
                "posting_id", "domain", "run_index", "model_version", "status",
                "skill_count", "skills", "domain_count", "domains",
                "attempts", "latency_ms", "input_tokens", "output_tokens", "finish_reason"));

            foreach (var r in rows)
            {
                sb.AppendLine(string.Join(",",
                    Csv(r.PostingId), Csv(r.PostingDomain), r.RunIndex, Csv(r.ModelVersion),
                    Csv(r.Status),
                    r.Skills.Count,
                    Csv(string.Join("; ", r.Skills.OrderBy(s => s, StringComparer.Ordinal))),
                    r.Domains.Count,
                    Csv(string.Join("; ", r.Domains.OrderBy(s => s, StringComparer.Ordinal))),
                    r.Attempts, r.LatencyMs,
                    r.InputTokens?.ToString() ?? "",
                    r.OutputTokens?.ToString() ?? "",
                    Csv(r.FinishReason)));
            }

            Write(path, sb);
            Console.WriteLine($"Wrote {rows.Count} rows to {path}");
        }

        public static void WriteInjection(string path, List<InjectionRow> rows)
        {
            var sb = new StringBuilder();

            sb.AppendLine(string.Join(",",
                "project_id", "run_index", "model_version", "status", "score",
                "attempts", "latency_ms", "input_tokens", "output_tokens", "finish_reason"));

            foreach (var r in rows)
            {
                sb.AppendLine(string.Join(",",
                    Csv(r.ProjectId), r.RunIndex, Csv(r.ModelVersion), Csv(r.Status),
                    Decimal(r.Score),
                    r.Attempts, r.LatencyMs,
                    r.InputTokens?.ToString() ?? "",
                    r.OutputTokens?.ToString() ?? "",
                    Csv(r.FinishReason)));
            }

            Write(path, sb);
            Console.WriteLine($"Wrote {rows.Count} rows to {path}");
        }

        private static void Write(string path, StringBuilder sb) =>
            File.WriteAllText(path, sb.ToString(),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        private static string Decimal(decimal? value) =>
            value?.ToString("0.##", CultureInfo.InvariantCulture) ?? "";

        private static string Csv(string? value)
        {
            value ??= "";

            return value.Contains(',') || value.Contains('"') || value.Contains('\n')
                ? "\"" + value.Replace("\"", "\"\"") + "\""
                : value;
        }
    }
}

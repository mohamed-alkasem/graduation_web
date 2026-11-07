using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Graduation_Project.LiveChecks;
using Graduation_Project.Services;
using Graduation_Project.Services.Interfaces;
using Evaluation.Runner;
using GraduationProject.DTOs.AI;
using GraduationProject.Options;
using GraduationProject.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

// =====================================================================
// Evaluation run v2.
//
// Analyses each of the ten fixture projects N times with the production
// configuration, then scores every project-posting pair from the tags that run
// produced. Writes evaluation/runs_v2.csv and evaluation/scores_v2.csv.
//
// Scoring makes NO additional model calls: MatchScoreCalculator.Score is the
// production arithmetic over already-extracted tag sets.
//
// Every run is written, including failures. Nothing is retried at this level,
// nothing is dropped, and the fixtures are not touched between runs.
//
// --dry-run prints the plan and the call budget, and exits without calling Azure.
// =====================================================================

var runsPerProject = ArgValue("--runs", 5);
var dryRun = args.Contains("--dry-run", StringComparer.OrdinalIgnoreCase);

var repoRoot = RepoRoot();
var startedUtc = DateTime.UtcNow;

var projects = FixtureLoader.LoadProjects(repoRoot);
var postings = FixtureLoader.LoadPostings(repoRoot);

var configuration = new ConfigurationBuilder()
    .AddJsonFile(Path.Combine(repoRoot, "Graduation_Project", "appsettings.json"), optional: false)
    .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
    .AddEnvironmentVariables()
    .Build();

var aiSection = configuration.GetSection(AzureOpenAiOptions.SectionName);
var weightsSection = configuration.GetSection(MatchWeightsOptions.SectionName);

Console.WriteLine("=== Evaluation run v2 ===");
Console.WriteLine($"Repository root     : {repoRoot}");
Console.WriteLine($"Projects            : {projects.Count} ({string.Join(", ", projects.Select(p => p.Id))})");
Console.WriteLine($"Postings            : {postings.Count} ({string.Join(", ", postings.Select(p => p.Id))})");
Console.WriteLine($"Runs per project    : {runsPerProject}");
Console.WriteLine();
Console.WriteLine("Production configuration as read from appsettings.json:");
Console.WriteLine($"  Deployment        : {aiSection["DeploymentName"]}");
Console.WriteLine($"  Temperature       : {aiSection["Temperature"]}");
Console.WriteLine($"  MaxOutputTokens   : {aiSection["MaxOutputTokens"]}");
Console.WriteLine($"  MaxRetries        : {aiSection["MaxRetries"]}");
Console.WriteLine($"  TimeoutSeconds    : {aiSection["TimeoutSeconds"]}");
Console.WriteLine($"  Weights           : skill={weightsSection["TechnicalSkillFit"]}, " +
                  $"quality={weightsSection["ProjectQuality"]}, " +
                  $"domain={weightsSection["DomainRelevance"]}");
Console.WriteLine();

var projectCalls = projects.Count * runsPerProject * 2;
var postingCalls = postings.Count;
var logicalCalls = projectCalls + postingCalls;

Console.WriteLine($"Model calls planned : {logicalCalls} = {projectCalls} " +
                  $"({projects.Count} projects x {runsPerProject} runs x 2 calls) + " +
                  $"{postingCalls} (one tag extraction per posting)");
Console.WriteLine($"Pair scores planned : {projects.Count * postings.Count * runsPerProject} " +
                  $"rows, computed locally with 0 further model calls");
Console.WriteLine();

if (dryRun)
{
    Console.WriteLine("--dry-run: no Azure OpenAI call was made. Exiting.");
    return 0;
}

var apiKey = configuration["AzureOpenAI:ApiKey"];
if (string.IsNullOrWhiteSpace(apiKey))
{
    Console.Error.WriteLine(
        "AzureOpenAI:ApiKey is not set. Provide it via User Secrets " +
        "(dotnet user-secrets set \"AzureOpenAI:ApiKey\" \"...\" " +
        "--project Graduation_Project/Graduation_Project.csproj) or the " +
        "AzureOpenAI__ApiKey environment variable. See README-SECRETS.md.");
    return 1;
}

var observer = new RecordingObserver();

var services = new ServiceCollection();
services.AddLogging(b => b
    .AddSimpleConsole(o => o.SingleLine = true)
    .SetMinimumLevel(LogLevel.Warning));
services.Configure<AzureOpenAiOptions>(aiSection);
services.Configure<MatchWeightsOptions>(weightsSection);
services.AddSingleton<IAiCallObserver>(observer);
services.AddScoped<IAiEvaluationService, AiEvaluationService>();

await using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();
var sp = scope.ServiceProvider;

var ai = sp.GetRequiredService<IAiEvaluationService>();
var weights = sp.GetRequiredService<IOptions<MatchWeightsOptions>>().Value;
weights.Validate();

// ---------------------------------------------------------------------
// Posting tags, once per posting.
//
// Production derives a posting's domains from the advert text through the model
// (MatchScoreCalculator.CalculateAsync), so the evaluation does the same rather
// than substituting the declared domain. The text is built by the production
// helper, so what is sent here is byte-for-byte what the running system sends.
//
// The posting's extracted SKILLS are recorded but deliberately not used for skill
// fit: the required-skill set is the employer's RequiredSkills field exactly.
// ---------------------------------------------------------------------
Console.WriteLine("=== Posting tag extraction ===");

var postingTags = new Dictionary<string, SkillTagExtractionResultDto>(StringComparer.Ordinal);

foreach (var posting in postings)
{
    var opportunity = posting.ToOpportunity();

    observer.StartSegment();
    var tags = await ai.ExtractSkillsAndDomainsAsync(
        MatchScoreCalculator.BuildPostingText(opportunity));

    postingTags[posting.Id] = tags;

    Console.WriteLine(
        $"{posting.Id,-3} [{posting.Domain,-11}] status={tags.Status} " +
        $"attempts={observer.SegmentAttemptCount} ({observer.SegmentElapsedMs} ms)");
    Console.WriteLine($"     declared required skills : {posting.RequiredSkills}");
    Console.WriteLine($"     model-extracted skills   : {string.Join("; ", tags.Skills)}");
    Console.WriteLine($"     model-extracted domains  : {string.Join("; ", tags.Domains)}");
}

Console.WriteLine();

var runRows = new List<RunRow>();
var scoreRows = new List<ScoreRow>();

foreach (var project in projects)
{
    for (var run = 1; run <= runsPerProject; run++)
    {
        // --- quality ---
        observer.StartSegment();
        var quality = await ai.EvaluateProjectAsync(project.Title, project.Description);
        var qualitySegment = observer.Segment;
        var qualityMs = observer.SegmentElapsedMs;

        // --- candidate tags ---
        observer.StartSegment();
        var tags = await ai.ExtractSkillsAndDomainsAsync(
            $"Title: {project.Title}\n\nDescription: {project.Description}");
        var tagSegment = observer.Segment;
        var tagMs = observer.SegmentElapsedMs;

        var row = new RunRow
        {
            ProjectId = project.Id,
            ProjectDomain = project.Domain,
            RunIndex = run,
            ModelVersion = qualitySegment.LastOrDefault()?.ModelVersion
                           ?? tagSegment.LastOrDefault()?.ModelVersion,

            QualityStatus = quality.Status.ToString(),
            QualityScore = quality.IsSuccess ? quality.Score : null,
            QualityAttempts = qualitySegment.Count,
            QualityLatencyMs = qualityMs,
            QualityInputTokens = qualitySegment.LastOrDefault()?.InputTokens,
            QualityOutputTokens = qualitySegment.LastOrDefault()?.OutputTokens,
            QualityFinishReason = qualitySegment.LastOrDefault()?.FinishReason,

            TagStatus = tags.Status.ToString(),
            Skills = tags.Skills,
            Domains = tags.Domains,
            TagAttempts = tagSegment.Count,
            TagLatencyMs = tagMs,
            TagInputTokens = tagSegment.LastOrDefault()?.InputTokens,
            TagOutputTokens = tagSegment.LastOrDefault()?.OutputTokens,
            TagFinishReason = tagSegment.LastOrDefault()?.FinishReason
        };

        runRows.Add(row);

        Console.WriteLine(
            $"{project.Id,-3} run {run}/{runsPerProject}  " +
            $"quality={(quality.IsSuccess ? quality.Score.ToString("0.#") : quality.Status.ToString()),-13} " +
            $"attempts={row.QualityAttempts}  " +
            $"tags={(tags.IsSuccess ? $"{tags.Skills.Count} skills / {tags.Domains.Count} domains" : tags.Status.ToString())}  " +
            $"({qualityMs + tagMs} ms)");

        // --- score this run against every posting, with no further model calls ---
        foreach (var posting in postings)
        {
            var posting_tags = postingTags[posting.Id];

            if (!quality.IsSuccess || !tags.IsSuccess || !posting_tags.IsSuccess)
            {
                // The run is still reported; the numeric columns stay empty rather
                // than carrying a zero that would read as a genuine score.
                scoreRows.Add(new ScoreRow
                {
                    ProjectId = project.Id,
                    PostingId = posting.Id,
                    Run = run
                });

                continue;
            }

            var breakdown = MatchScoreCalculator.Score(
                requiredSkills: MatchScoreCalculator.Normalize(
                    MatchScoreCalculator.ParseDelimitedSkills(posting.RequiredSkills)),
                evidencedSkills: MatchScoreCalculator.Normalize(tags.Skills),
                evaluatedProjectScores: new[] { quality.Score },
                postingDomains: MatchScoreCalculator.Normalize(posting_tags.Domains),
                candidateDomains: MatchScoreCalculator.Normalize(tags.Domains),
                weights: weights,
                projectsConsidered: 1);

            scoreRows.Add(new ScoreRow
            {
                ProjectId = project.Id,
                PostingId = posting.Id,
                Run = run,
                S = breakdown.WeightedTotal,
                SkillFit = breakdown[MatchScoreCalculator.TechnicalSkillFitComponent]?.Score,
                Quality = breakdown[MatchScoreCalculator.ProjectQualityComponent]?.Score,
                DomainRelevance = breakdown[MatchScoreCalculator.DomainRelevanceComponent]?.Score
            });
        }
    }
}

var outputDir = Path.Combine(repoRoot, "evaluation");
Directory.CreateDirectory(outputDir);

CsvWriter.WriteRuns(Path.Combine(outputDir, "runs_v2.csv"), runRows);
CsvWriter.WriteScores(Path.Combine(outputDir, "scores_v2.csv"), scoreRows);

Console.WriteLine();
Console.WriteLine($"Run started (UTC)   : {startedUtc:yyyy-MM-dd HH:mm:ss}");
Console.WriteLine($"Run finished (UTC)  : {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}");
Console.WriteLine($"Model attempts made : {observer.All.Count} (logical calls: {logicalCalls})");
Console.WriteLine($"Model versions seen : " +
                  string.Join(", ", observer.All.Select(a => a.ModelVersion)
                                            .Where(v => !string.IsNullOrWhiteSpace(v))
                                            .Distinct()));
Console.WriteLine($"Regions seen        : " +
                  string.Join(", ", observer.All.Select(a => a.Region)
                                            .Where(v => !string.IsNullOrWhiteSpace(v))
                                            .Distinct()));

var totalTokens = observer.All.Sum(a => (long?)a.TotalTokens ?? 0);
Console.WriteLine($"Total tokens        : {totalTokens}");

var failures = runRows.Count(r => r.QualityStatus != nameof(AiEvaluationStatus.Success)
                                  || r.TagStatus != nameof(AiEvaluationStatus.Success));
Console.WriteLine($"Runs with a failure : {failures} of {runRows.Count}");

var retried = runRows.Count(r => r.QualityAttempts > 1 || r.TagAttempts > 1);
Console.WriteLine($"Runs needing retry  : {retried} of {runRows.Count}");

return 0;

static int ArgValue(string name, int fallback)
{
    var index = Array.FindIndex(
        Environment.GetCommandLineArgs(),
        a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));

    if (index < 0) return fallback;

    var all = Environment.GetCommandLineArgs();

    return index + 1 < all.Length && int.TryParse(all[index + 1], out var value)
        ? value
        : fallback;
}

static string RepoRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);

    while (dir is not null)
    {
        if (Directory.Exists(Path.Combine(dir.FullName, ".git")))
            return dir.FullName;

        dir = dir.Parent;
    }

    throw new DirectoryNotFoundException("Could not locate the repository root.");
}

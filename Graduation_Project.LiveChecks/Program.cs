using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Graduation_Project.LiveChecks;
using Graduation_Project.Services;
using Graduation_Project.Repositories;
using Graduation_Project.Repositories.Interfaces;
using Graduation_Project.Services.Interfaces;
using GraduationProject.Data;
using GraduationProject.Models;
using GraduationProject.Models.Identity;
using GraduationProject.Options;
using GraduationProject.Repositories;
using GraduationProject.Repositories.Interfaces;
using GraduationProject.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// =====================================================================
// Live verification harness.
//
// Exercises the real AiEvaluationService / MatchScoreCalculator code paths against
// the live Azure OpenAI deployment, and records latency, token usage, the model
// version actually served, and output stability under repetition.
//
// The API key is read from User Secrets or environment variables. It is never
// written to a file and never logged.
// =====================================================================

const int RunsPerProject = 5;

var runStartedUtc = DateTime.UtcNow;

var configuration = new ConfigurationBuilder()
    .AddJsonFile(LocateAppSettings(), optional: false)
    .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
    .AddEnvironmentVariables()
    .Build();

var apiKey = configuration["AzureOpenAI:ApiKey"];
if (string.IsNullOrWhiteSpace(apiKey))
{
    Console.Error.WriteLine(
        "AzureOpenAI:ApiKey is not set. Provide it via User Secrets " +
        "(dotnet user-secrets set \"AzureOpenAI:ApiKey\" \"...\") or the " +
        "AzureOpenAI__ApiKey environment variable. See README-SECRETS.md.");
    return 1;
}

var observer = new RecordingObserver();

var services = new ServiceCollection();
services.AddLogging(b => b.AddSimpleConsole(o => o.SingleLine = true).SetMinimumLevel(LogLevel.Information));
services.Configure<AzureOpenAiOptions>(configuration.GetSection(AzureOpenAiOptions.SectionName));
services.Configure<MatchWeightsOptions>(configuration.GetSection(MatchWeightsOptions.SectionName));
services.AddSingleton<IAiCallObserver>(observer);
services.AddScoped<IAiEvaluationService, AiEvaluationService>();
services.AddScoped<IMatchScoreCalculator, MatchScoreCalculator>();
services.AddDbContext<ApplicationDbContext>(o =>
    o.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));
services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
services.AddScoped<IProjectRepository, ProjectRepository>();
services.AddScoped<IProjectService, ProjectService>();

await using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();
var sp = scope.ServiceProvider;

var ai = sp.GetRequiredService<IAiEvaluationService>();
var weights = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<MatchWeightsOptions>>().Value;

var fixtures = LoadFixtures();
Console.WriteLine($"Loaded {fixtures.Count} fixture projects.");
Console.WriteLine($"Corruption hook compiled in: {CorruptionHook.IsAvailable}");
Console.WriteLine();

var runRows = new List<RunRow>();

// ---------------------------------------------------------------------
// PART 1.1 + PART 2 - stability, latency, tokens, model version
// ---------------------------------------------------------------------
Console.WriteLine($"=== Stability: {fixtures.Count} projects x {RunsPerProject} runs ===");

foreach (var project in fixtures)
{
    for (var run = 1; run <= RunsPerProject; run++)
    {
        // --- project quality ---
        observer.StartSegment();
        var evalResult = await ai.EvaluateProjectAsync(project.Title, project.Description);
        var evalTelemetry = observer.Segment;
        var evalMs = observer.SegmentElapsedMs;

        // --- skill / domain tags ---
        observer.StartSegment();
        var tagResult = await ai.ExtractSkillsAndDomainsAsync(
            $"Title: {project.Title}\n\nDescription: {project.Description}");
        var tagTelemetry = observer.Segment;
        var tagMs = observer.SegmentElapsedMs;

        var row = new RunRow
        {
            ProjectId = project.Id,
            ProjectDomain = project.Domain,
            RunIndex = run,

            QualityStatus = evalResult.Status.ToString(),
            QualityScore = evalResult.IsSuccess ? evalResult.Score : null,
            QualityAttempts = evalTelemetry.Count,
            QualityLatencyMs = evalMs,
            QualityInputTokens = evalTelemetry.LastOrDefault()?.InputTokens,
            QualityOutputTokens = evalTelemetry.LastOrDefault()?.OutputTokens,
            QualityFinishReason = evalTelemetry.LastOrDefault()?.FinishReason,

            TagStatus = tagResult.Status.ToString(),
            Skills = tagResult.IsSuccess ? tagResult.Skills.ToList() : new List<string>(),
            Domains = tagResult.IsSuccess ? tagResult.Domains.ToList() : new List<string>(),
            TagAttempts = tagTelemetry.Count,
            TagLatencyMs = tagMs,
            TagInputTokens = tagTelemetry.LastOrDefault()?.InputTokens,
            TagOutputTokens = tagTelemetry.LastOrDefault()?.OutputTokens,
            TagFinishReason = tagTelemetry.LastOrDefault()?.FinishReason,

            ModelVersion = evalTelemetry.LastOrDefault()?.ModelVersion
                           ?? tagTelemetry.LastOrDefault()?.ModelVersion
        };

        runRows.Add(row);

        Console.WriteLine(
            $"  {project.Id} run {run}/{RunsPerProject}: " +
            $"quality={(row.QualityScore?.ToString("0.#") ?? row.QualityStatus)} " +
            $"({evalMs}ms, {row.QualityOutputTokens} out tok, {row.QualityFinishReason}) | " +
            $"tags={row.Skills.Count} skills/{row.Domains.Count} domains " +
            $"({tagMs}ms, {row.TagOutputTokens} out tok, {row.TagFinishReason})");
    }
}

Console.WriteLine();
WriteCsv(runRows);

// ---------------------------------------------------------------------
// SUPPLEMENTARY - does the quality score respond to description quality?
//
// Added after the first run returned an identical score for all five detailed
// projects. Without this, "every score was 92" is ambiguous between "the scorer
// is constant" and "these five fixtures are uniformly well written".
// ---------------------------------------------------------------------
Console.WriteLine();
Console.WriteLine("=== Discrimination probe: thin descriptions of the same projects ===");

var probes = LoadFixtures("discriminationProbe");
var probeScores = new List<(string Id, decimal? Score)>();

foreach (var probe in probes)
{
    var result = await ai.EvaluateProjectAsync(probe.Title, probe.Description);
    probeScores.Add((probe.Id, result.IsSuccess ? result.Score : null));
    Console.WriteLine($"  {probe.Id} [{probe.Domain,-11}] " +
                      $"score={(result.IsSuccess ? result.Score.ToString("0.#") : result.Status.ToString())} " +
                      $"(description length {probe.Description.Length} chars)");
}

var detailedMean = runRows.Where(r => r.QualityScore.HasValue)
                          .Select(r => (double)r.QualityScore!.Value).DefaultIfEmpty(0).Average();
var probeMean = probeScores.Where(p => p.Score.HasValue)
                           .Select(p => (double)p.Score!.Value).DefaultIfEmpty(0).Average();
Console.WriteLine($"  detailed-description mean = {detailedMean:0.##}, " +
                  $"thin-description mean = {probeMean:0.##}, " +
                  $"difference = {detailedMean - probeMean:0.##}");

// ---------------------------------------------------------------------
// PART 1.3 - end-to-end match from live tags
// ---------------------------------------------------------------------
Console.WriteLine();
Console.WriteLine("=== End-to-end match from live extracted tags ===");

var calculator = sp.GetRequiredService<IMatchScoreCalculator>();
var (student, opportunity) = BuildInMemoryScenario(fixtures);

observer.StartSegment();
var breakdown = await calculator.CalculateAsync(student, opportunity);
var matchMs = observer.SegmentElapsedMs;
var matchCalls = observer.SegmentAttemptCount;

Console.WriteLine($"  status={breakdown.Status}, total={breakdown.WeightedTotal}, " +
                  $"{matchCalls} model attempts, {matchMs}ms");
foreach (var c in breakdown.Components)
{
    Console.WriteLine($"    {c.Name,-20} score={c.Score,6:0.##} weight={c.Weight:0.00} " +
                      $"contribution={c.Contribution,6:0.##} measurable={c.IsMeasurable}");
}
Console.WriteLine($"    matched skills : {string.Join(", ", breakdown.MatchedSkills)}");
Console.WriteLine($"    missing skills : {string.Join(", ", breakdown.MissingSkills)}");
Console.WriteLine($"    matched domains: {string.Join(", ", breakdown.MatchedDomains)}");
Console.WriteLine($"    summary        : {breakdown.Summary}");

// ---------------------------------------------------------------------
// PART 1.4 - EvaluateProjectAsync persists a score
// ---------------------------------------------------------------------
Console.WriteLine();
Console.WriteLine("=== Persistence check (real database) ===");
string persistence;
try
{
    persistence = await RunPersistenceCheckAsync(sp);
}
catch (Exception ex)
{
    persistence = $"FAILED: {ex.GetType().Name}: {ex.Message}";
}
Console.WriteLine($"  {persistence}");

// ---------------------------------------------------------------------
// PART 1.2 - retry recovery from a malformed response
// ---------------------------------------------------------------------
Console.WriteLine();
Console.WriteLine("=== Retry recovery ===");
if (CorruptionHook.IsAvailable)
{
    CorruptionHook.Enable();
    observer.StartSegment();
    var corrupted = await ai.EvaluateProjectAsync(fixtures[0].Title, fixtures[0].Description);
    var attempts = observer.Segment;
    CorruptionHook.Disable();

    Console.WriteLine($"  status={corrupted.Status}, score={corrupted.Score}, attempts={attempts.Count}");
    foreach (var a in attempts)
    {
        Console.WriteLine($"    attempt {a.Attempt}/{a.MaxAttempts}: succeeded={a.Succeeded} " +
                          $"reason={a.FailureReason ?? "-"} ({a.ElapsedMilliseconds}ms)");
    }
}
else
{
    Console.WriteLine("  SKIPPED: rebuild the web project with " +
                      "-p:DefineConstants=LIVE_CHECKS_CORRUPTION to run this check.");
}

// ---------------------------------------------------------------------
// Summary
// ---------------------------------------------------------------------
Console.WriteLine();
PrintSummary(runRows, observer, weights, runStartedUtc, breakdown, persistence);

return 0;

// =====================================================================
// helpers
// =====================================================================

static string LocateAppSettings()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null)
    {
        var candidate = Path.Combine(dir.FullName, "Graduation_Project", "appsettings.json");
        if (File.Exists(candidate)) return candidate;
        dir = dir.Parent;
    }
    throw new FileNotFoundException("Could not locate Graduation_Project/appsettings.json");
}

static string RepoRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null)
    {
        if (File.Exists(Path.Combine(dir.FullName, "Graduation_Project", "appsettings.json")))
            return dir.FullName;
        dir = dir.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate repository root");
}

static List<FixtureProject> LoadFixtures(string arrayName = "projects")
{
    var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "projects.json");
    using var stream = File.OpenRead(path);
    using var doc = JsonDocument.Parse(stream);

    return doc.RootElement.GetProperty(arrayName).EnumerateArray()
        .Select(e => new FixtureProject(
            e.GetProperty("id").GetString()!,
            e.GetProperty("domain").GetString()!,
            e.GetProperty("title").GetString()!,
            e.GetProperty("description").GetString()!))
        .ToList();
}

static (StudentProfile, Opportunity) BuildInMemoryScenario(List<FixtureProject> fixtures)
{
    // The e-commerce project is the candidate's work; the posting asks for that stack.
    var p = fixtures.First(f => f.Id == "P1");

    var student = new StudentProfile
    {
        Id = 9001,
        University = "Test Universitesi",
        Faculty = "Muhendislik",
        Major = "Bilgisayar Muhendisligi",
        AcademicYear = 3,
        User = new ApplicationUser { FullName = "Harness Aday", Email = "harness@example.invalid" },
        Projects = new List<Project>
        {
            new()
            {
                Id = 9001,
                Title = p.Title,
                Description = p.Description,
                CreatedAt = DateTime.UtcNow,
                EvaluationStatus = ProjectEvaluationStatus.Evaluated,
                ProjectEvaluation = new ProjectEvaluation { Score = 78m }
            }
        },
        StudentSkills = new List<StudentSkill>
        {
            new() { Skill = new Skill { Name = "C#" } },
            new() { Skill = new Skill { Name = "ASP.NET Core" } },
            new() { Skill = new Skill { Name = "SQL Server" } }
        }
    };

    var opportunity = new Opportunity
    {
        Id = 9001,
        Title = "Backend Gelistirici Stajyeri",
        Description = "E-ticaret platformumuz icin ASP.NET Core ve SQL Server ile " +
                      "calisacak, REST API gelistirme deneyimi olan stajyer araniyor.",
        RequiredSkills = "C#, ASP.NET Core, SQL Server, React",
        Requirements = "3. veya 4. sinif bilgisayar muhendisligi ogrencisi.",
        Type = OpportunityType.InternshipShort
    };

    return (student, opportunity);
}

static async Task<string> RunPersistenceCheckAsync(IServiceProvider sp)
{
    var db = sp.GetRequiredService<ApplicationDbContext>();
    var projectService = sp.GetRequiredService<IProjectService>();

    const string marker = "LIVECHECK-HARNESS";
    ApplicationUser? user = null;
    StudentProfile? profile = null;
    int projectId = 0;

    try
    {
        user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = $"livecheck-{Guid.NewGuid():N}@example.invalid",
            Email = $"livecheck-{Guid.NewGuid():N}@example.invalid",
            FullName = marker,
            RoleType = UserRole.Student
        };
        db.Users.Add(user);

        profile = new StudentProfile
        {
            UserId = user.Id,
            University = marker,
            Faculty = marker,
            Major = marker,
            AcademicYear = 3
        };
        db.StudentProfiles.Add(profile);
        await db.SaveChangesAsync();

        var project = new Project
        {
            StudentProfileId = profile.Id,
            Title = "Stok ve Siparis Yonetim Sistemi (harness)",
            Description =
                "ASP.NET Core 8 Web API ve Entity Framework Core kullanilarak gelistirilmis " +
                "bir stok yonetim sistemi. SQL Server uzerinde calisir, JWT ile kimlik " +
                "dogrulama yapar ve xUnit ile birim testleri yazilmistir.",
            EvaluationStatus = ProjectEvaluationStatus.Pending
        };
        db.Projects.Add(project);
        await db.SaveChangesAsync();
        projectId = project.Id;

        var status = await projectService.EvaluateProjectAsync(projectId);

        var stored = await db.Set<ProjectEvaluation>()
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.ProjectId == projectId);

        var reloaded = await db.Projects.AsNoTracking().FirstAsync(p => p.Id == projectId);

        return $"status={status}, projectEvaluationStatus={reloaded.EvaluationStatus}, " +
               $"persistedScore={(stored is null ? "NONE" : stored.Score.ToString("0.##"))}, " +
               $"strengthPoints={(string.IsNullOrWhiteSpace(stored?.StrengthPoints) ? "empty" : "present")}";
    }
    finally
    {
        // Remove the throwaway rows regardless of outcome.
        if (projectId != 0)
        {
            var evals = await db.Set<ProjectEvaluation>().Where(e => e.ProjectId == projectId).ToListAsync();
            db.Set<ProjectEvaluation>().RemoveRange(evals);

            var proj = await db.Projects.FirstOrDefaultAsync(p => p.Id == projectId);
            if (proj is not null) db.Projects.Remove(proj);
        }
        if (profile is not null) db.StudentProfiles.Remove(profile);
        if (user is not null) db.Users.Remove(user);
        await db.SaveChangesAsync();
    }
}

static void WriteCsv(List<RunRow> rows)
{
    var dir = Path.Combine(RepoRoot(), "Graduation_Project", "live_checks");
    Directory.CreateDirectory(dir);
    var path = Path.Combine(dir, "stability_runs.csv");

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
            r.QualityScore?.ToString("0.##", CultureInfo.InvariantCulture) ?? "",
            r.QualityAttempts, r.QualityLatencyMs,
            r.QualityInputTokens?.ToString() ?? "", r.QualityOutputTokens?.ToString() ?? "",
            Csv(r.QualityFinishReason),
            Csv(r.TagStatus),
            r.Skills.Count, Csv(string.Join("; ", r.Skills.OrderBy(s => s, StringComparer.Ordinal))),
            r.Domains.Count, Csv(string.Join("; ", r.Domains.OrderBy(s => s, StringComparer.Ordinal))),
            r.TagAttempts, r.TagLatencyMs,
            r.TagInputTokens?.ToString() ?? "", r.TagOutputTokens?.ToString() ?? "",
            Csv(r.TagFinishReason)));
    }

    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    Console.WriteLine($"Wrote {rows.Count} rows to {path}");

    static string Csv(string? value)
    {
        value ??= "";
        return value.Contains(',') || value.Contains('"') || value.Contains('\n')
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
    }
}

static void PrintSummary(
    List<RunRow> rows,
    RecordingObserver observer,
    MatchWeightsOptions weights,
    DateTime startedUtc,
    GraduationProject.DTOs.Matching.MatchScoreBreakdownDto breakdown,
    string persistence)
{
    var all = observer.All;

    Console.WriteLine("================ SUMMARY ================");
    Console.WriteLine($"Run started (UTC): {startedUtc:yyyy-MM-dd HH:mm:ss}");
    Console.WriteLine($"Total model attempts: {all.Count}");
    Console.WriteLine("Model versions observed: " +
        string.Join(", ", all.Select(a => a.ModelVersion).Where(v => v is not null).Distinct()));
    var regions = all.Select(a => a.Region).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct().ToList();
    Console.WriteLine("Azure regions observed: " +
        (regions.Count > 0 ? string.Join(", ", regions) : "(x-ms-region header not returned)"));
    Console.WriteLine("Finish reasons observed: " +
        string.Join(", ", all.Select(a => a.FinishReason).Where(v => v is not null)
            .GroupBy(v => v).Select(g => $"{g.Key}={g.Count()}")));
    Console.WriteLine($"Weights: tech={weights.TechnicalSkillFit} quality={weights.ProjectQuality} " +
                      $"domain={weights.DomainRelevance} sum={weights.Sum()}");
    Console.WriteLine();

    // ---- latency ----
    var evalLatency = Stats.From(rows.Select(r => (double)r.QualityLatencyMs).ToArray());
    var tagLatency = Stats.From(rows.Select(r => (double)r.TagLatencyMs).ToArray());
    Console.WriteLine("LATENCY (ms, per logical call incl. retries)");
    Console.WriteLine($"  EvaluateProjectAsync      : {evalLatency.Format("", 1)}");
    Console.WriteLine($"  ExtractSkillsAndDomains   : {tagLatency.Format("", 1)}");
    Console.WriteLine();

    // ---- tokens ----
    Console.WriteLine("TOKENS");
    PrintTokens("EvaluateProjectAsync",
        rows.Select(r => r.QualityInputTokens), rows.Select(r => r.QualityOutputTokens));
    PrintTokens("ExtractSkillsAndDomains",
        rows.Select(r => r.TagInputTokens), rows.Select(r => r.TagOutputTokens));
    Console.WriteLine();

    // ---- quality score stability ----
    Console.WriteLine("QUALITY SCORE STABILITY (per project)");
    var perProject = new Dictionary<string, Stats>();
    foreach (var g in rows.GroupBy(r => r.ProjectId).OrderBy(g => g.Key, StringComparer.Ordinal))
    {
        var values = g.OrderBy(r => r.RunIndex)
                      .Where(r => r.QualityScore.HasValue)
                      .Select(r => (double)r.QualityScore!.Value).ToArray();
        var s = Stats.From(values);
        perProject[g.Key] = s;
        Console.WriteLine($"  {g.Key} [{g.First().ProjectDomain,-11}] " +
                          $"values=[{string.Join(", ", values.Select(v => v.ToString("0.#")))}] " +
                          $"mean={s.Mean:0.##} sd={s.StdDev:0.##} range={s.Range:0.##}");
    }
    var pooled = Stats.From(rows.Where(r => r.QualityScore.HasValue)
                                .Select(r => (double)r.QualityScore!.Value).ToArray());
    Console.WriteLine($"  POOLED: {pooled.Format("", 2)} range={pooled.Range:0.##}");
    Console.WriteLine();

    // ---- tag stability ----
    Console.WriteLine("SKILL TAG STABILITY (pairwise Jaccard across runs of same project)");
    foreach (var g in rows.GroupBy(r => r.ProjectId).OrderBy(g => g.Key, StringComparer.Ordinal))
    {
        var sets = g.OrderBy(r => r.RunIndex)
                    .Select(r => (IReadOnlySet<string>)r.Skills.ToHashSet(StringComparer.Ordinal))
                    .ToList();

        var pairs = new List<double>();
        for (var i = 0; i < sets.Count; i++)
            for (var j = i + 1; j < sets.Count; j++)
                pairs.Add(SetSimilarity.Jaccard(sets[i], sets[j]));

        var union = sets.SelectMany(s => s).Distinct(StringComparer.Ordinal).ToList();
        var inAll = union.Where(t => sets.All(s => s.Contains(t))).OrderBy(t => t, StringComparer.Ordinal).ToList();
        var inOne = union.Where(t => sets.Count(s => s.Contains(t)) == 1).OrderBy(t => t, StringComparer.Ordinal).ToList();

        Console.WriteLine($"  {g.Key}: pairs={pairs.Count} meanJaccard={pairs.Average():0.###} " +
                          $"minJaccard={pairs.Min():0.###} | union={union.Count} " +
                          $"inAll5={inAll.Count} inExactly1={inOne.Count}");
        Console.WriteLine($"      stable   : {string.Join(", ", inAll)}");
        Console.WriteLine($"      once-only: {string.Join(", ", inOne)}");
    }
    Console.WriteLine();

    // ---- induced ranking ----
    Console.WriteLine("INDUCED RANKING");

    var distinctMeans = perProject.Values.Select(s => Math.Round(s.Mean, 4)).Distinct().Count();
    var meanOrder = perProject.OrderByDescending(kv => kv.Value.Mean)
                              .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                              .Select(kv => kv.Key).ToList();

    if (distinctMeans == 1)
    {
        // Every project has the same mean, so there is no ordering to be stable about.
        // Reporting "0 runs differ" here would be badly misleading: it would read as
        // "the ranking is reproducible" when in fact no ranking exists.
        Console.WriteLine($"  DEGENERATE: all {perProject.Count} projects share the same mean " +
                          $"({perProject.Values.First().Mean:0.##}). No ordering is induced.");
        Console.WriteLine("  A ranking comparison is undefined; any sequence printed would be " +
                          "input order, not a ranking.");
    }
    else
    {
        Console.WriteLine($"  by mean score: {string.Join(" > ", meanOrder)}");
        Console.WriteLine($"  distinct mean values: {distinctMeans}/{perProject.Count}");

        var maxRun = rows.Max(r => r.RunIndex);
        var differing = 0;
        for (var run = 1; run <= maxRun; run++)
        {
            var scored = rows.Where(r => r.RunIndex == run && r.QualityScore.HasValue).ToList();
            var runOrder = scored.OrderByDescending(r => r.QualityScore!.Value)
                                 .ThenBy(r => r.ProjectId, StringComparer.Ordinal)
                                 .Select(r => r.ProjectId).ToList();

            var tiesInRun = scored.Count - scored.Select(r => r.QualityScore!.Value).Distinct().Count();
            var differs = !runOrder.SequenceEqual(meanOrder);
            if (differs) differing++;

            Console.WriteLine($"  run {run}: {string.Join(" > ", runOrder)}" +
                              $"{(tiesInRun > 0 ? $"   [{tiesInRun} tie(s)]" : "")}" +
                              $"{(differs ? "   <-- DIFFERS" : "")}");
        }
        Console.WriteLine($"  runs whose ranking differs from the mean ordering: {differing}/{maxRun}");
    }
    Console.WriteLine();

    Console.WriteLine($"END-TO-END MATCH: status={breakdown.Status} total={breakdown.WeightedTotal}");
    Console.WriteLine($"PERSISTENCE: {persistence}");
    Console.WriteLine("=========================================");

    static void PrintTokens(string label, IEnumerable<int?> input, IEnumerable<int?> output)
    {
        var inp = input.Where(v => v.HasValue).Select(v => (double)v!.Value).ToArray();
        var outp = output.Where(v => v.HasValue).Select(v => (double)v!.Value).ToArray();
        var si = Stats.From(inp);
        var so = Stats.From(outp);
        Console.WriteLine($"  {label,-24} prompt: mean={si.Mean:0.#} max={si.Max:0} | " +
                          $"completion: mean={so.Mean:0.#} max={so.Max:0} | " +
                          $"total mean={si.Mean + so.Mean:0.#}");
    }
}

// =====================================================================
// types
// =====================================================================

internal sealed record FixtureProject(string Id, string Domain, string Title, string Description);

internal sealed class RunRow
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
    public List<string> Skills { get; init; } = new();
    public List<string> Domains { get; init; } = new();
    public int TagAttempts { get; init; }
    public long TagLatencyMs { get; init; }
    public int? TagInputTokens { get; init; }
    public int? TagOutputTokens { get; init; }
    public string? TagFinishReason { get; init; }
}

/// <summary>
/// Reaches the test-only corruption switch on AiEvaluationService when the web project
/// was compiled with LIVE_CHECKS_CORRUPTION. Reflection is used deliberately so the
/// harness compiles and runs against a normal build, where the property does not exist.
/// </summary>
internal static class CorruptionHook
{
    private static readonly PropertyInfo? Property =
        typeof(AiEvaluationService).GetProperty(
            "CorruptFirstAttemptForTesting",
            BindingFlags.Public | BindingFlags.Static);

    public static bool IsAvailable => Property is not null;

    public static void Enable() => Property?.SetValue(null, true);

    public static void Disable() => Property?.SetValue(null, false);
}

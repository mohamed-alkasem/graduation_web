using System.Text.Json;
using Evaluation.ApiVersionProbe;
using Graduation_Project.Services;
using GraduationProject.Options;
using GraduationProject.Services.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

// =====================================================================
// NOW_VALUES probe - read-only, offline.
//
// Runs the application's own AiEvaluationService against a loopback socket
// instead of Azure, so the request the Azure.AI.OpenAI SDK actually builds can
// be read off the wire: the api-version query parameter, the serialised
// inference parameters, and the full untruncated prompt.
//
// NO CALL REACHES AZURE. The endpoint is 127.0.0.1 and the key is a literal
// dummy string - the real endpoint and the real key are never read, used or
// printed. Application code is not modified.
//
// Also measures the two retry layers by controlling what the socket replies:
//   - malformed JSON on every attempt  -> application-level schema retries
//   - HTTP 500 on every attempt        -> SDK transport RetryPolicy retries
// =====================================================================

const int DescriptionWords = 3000;

var appSettingsPath = LocateAppSettings();
Console.WriteLine($"Reading shipped inference parameters from: {appSettingsPath}");

// Only the non-secret inference parameters are taken from configuration. The
// endpoint is replaced with the loopback address and the key with a dummy.
var shipped = ReadShippedParameters(appSettingsPath);

Console.WriteLine($"  DeploymentName   = {shipped.Deployment}");
Console.WriteLine($"  Temperature      = {shipped.Temperature}");
Console.WriteLine($"  MaxOutputTokens  = {shipped.MaxOutputTokens}");
Console.WriteLine($"  MaxRetries       = {shipped.MaxRetries}");
Console.WriteLine($"  TimeoutSeconds   = {shipped.TimeoutSeconds}");
Console.WriteLine();

// A long description whose final word is a sentinel. If the sentinel reaches the
// wire, nothing truncated the description on the way.
var longDescription =
    string.Join(" ", Enumerable.Range(1, DescriptionWords).Select(i => "kelime" + i)) +
    " " + ProbeConstants.Sentinel;

Console.WriteLine($"Probe description: {DescriptionWords + 1} words, " +
                  $"{longDescription.Length} chars, ends with the sentinel.");
Console.WriteLine();

// ---------------------------------------------------------------------
// SCENARIO A - a well-formed reply. Captures the request itself.
// ---------------------------------------------------------------------
Console.WriteLine("=== Scenario A: well-formed reply (captures the request) ===");

await using (var server = new CaptureServer(_ => (200, ValidCompletionEnvelope())))
{
    var (service, observer) = BuildService(server.Endpoint);

    var result = await service.EvaluateProjectAsync("Sonda Projesi", longDescription);

    Console.WriteLine($"  HTTP requests observed : {server.RequestCount}");
    Console.WriteLine($"  Returned status        : {result.Status}");
    Console.WriteLine($"  Attempts recorded      : {observer.Attempts.Count}");

    var request = server.Requests.Single();

    Console.WriteLine($"  Method                 : {request.Method}");
    Console.WriteLine($"  Request target         : {request.RawTarget}");

    var uri = new Uri(new Uri(server.Endpoint), request.RawTarget);
    Console.WriteLine($"  Path                   : {uri.AbsolutePath}");
    Console.WriteLine($"  Query                  : {uri.Query}");
    Console.WriteLine($"  >> api-version         : {ApiVersionOf(uri)}");

    ReportBody(request.Body);
}

Console.WriteLine();

// ---------------------------------------------------------------------
// SCENARIO B - malformed JSON every time. Measures the schema retry loop.
// ---------------------------------------------------------------------
Console.WriteLine("=== Scenario B: malformed JSON every time (schema retries) ===");

await using (var server = new CaptureServer(_ => (200, MalformedCompletionEnvelope())))
{
    var (service, observer) = BuildService(server.Endpoint);

    var result = await service.EvaluateProjectAsync("Sonda Projesi", "Kisa aciklama.");

    Console.WriteLine($"  HTTP requests observed : {server.RequestCount}");
    Console.WriteLine($"  Returned status        : {result.Status}");
    Console.WriteLine($"  Attempts recorded      : {observer.Attempts.Count}");

    foreach (var a in observer.Attempts)
    {
        Console.WriteLine($"    attempt {a.Attempt}/{a.MaxAttempts}: succeeded={a.Succeeded} " +
                          $"reason={Shorten(a.FailureReason)}");
    }
}

Console.WriteLine();

// ---------------------------------------------------------------------
// SCENARIO C - HTTP 500 every time. Measures the SDK transport policy.
// ---------------------------------------------------------------------
Console.WriteLine("=== Scenario C: HTTP 500 every time (transport retries) ===");

await using (var server = new CaptureServer(_ => (500, ErrorEnvelope())))
{
    var (service, observer) = BuildService(server.Endpoint);

    var result = await service.EvaluateProjectAsync("Sonda Projesi", "Kisa aciklama.");

    Console.WriteLine($"  HTTP requests observed : {server.RequestCount}");
    Console.WriteLine($"  Returned status        : {result.Status}");
    Console.WriteLine($"  Attempts recorded      : {observer.Attempts.Count}");
    Console.WriteLine("  (one application attempt; the retries above are transport-level)");
}

Console.WriteLine();
Console.WriteLine("Done. No request left the loopback interface.");
return 0;

// ---------------------------------------------------------------------
// Helpers
// ---------------------------------------------------------------------

static (IAiEvaluationService Service, RecordingObserver Observer) BuildService(string endpoint)
{
    var shipped = ReadShippedParameters(LocateAppSettings());

    var options = Options.Create(new AzureOpenAiOptions
    {
        Endpoint = endpoint,
        ApiKey = "dummy-key-not-a-real-credential",
        DeploymentName = shipped.Deployment,
        Temperature = shipped.Temperature,
        MaxOutputTokens = shipped.MaxOutputTokens,
        MaxRetries = shipped.MaxRetries,
        TimeoutSeconds = shipped.TimeoutSeconds
    });

    var observer = new RecordingObserver();

    var service = new AiEvaluationService(
        options,
        NullLogger<AiEvaluationService>.Instance,
        observer);

    return (service, observer);
}

static ShippedParameters ReadShippedParameters(string path)
{
    using var doc = JsonDocument.Parse(File.ReadAllText(path));
    var section = doc.RootElement.GetProperty("AzureOpenAI");

    return new ShippedParameters(
        section.GetProperty("DeploymentName").GetString() ?? string.Empty,
        section.GetProperty("Temperature").GetDouble(),
        section.GetProperty("MaxOutputTokens").GetInt32(),
        section.GetProperty("MaxRetries").GetInt32(),
        section.GetProperty("TimeoutSeconds").GetInt32());
}

static string LocateAppSettings()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);

    while (dir is not null)
    {
        var candidate = Path.Combine(dir.FullName, "Graduation_Project", "appsettings.json");
        if (File.Exists(candidate)) return candidate;
        dir = dir.Parent;
    }

    throw new FileNotFoundException("Could not locate Graduation_Project/appsettings.json.");
}

static string ApiVersionOf(Uri uri)
{
    foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
    {
        var parts = pair.Split('=', 2);

        if (parts[0].Equals("api-version", StringComparison.OrdinalIgnoreCase))
            return parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : "(empty)";
    }

    return "(absent)";
}

static void ReportBody(string body)
{
    using var doc = JsonDocument.Parse(body);
    var root = doc.RootElement;

    Console.WriteLine("  --- request body: top-level properties ---");

    foreach (var property in root.EnumerateObject())
    {
        var value = property.Value.ValueKind == JsonValueKind.Array
            ? $"[array of {property.Value.GetArrayLength()}]"
            : property.Value.GetRawText();

        Console.WriteLine($"    {property.Name,-24} = {value}");
    }

    // The prompt as it reached the wire, to show whether anything truncated it.
    Console.WriteLine("  --- messages on the wire ---");

    foreach (var message in root.GetProperty("messages").EnumerateArray())
    {
        var role = message.GetProperty("role").GetString();
        var content = message.GetProperty("content").GetString() ?? string.Empty;
        var words = content.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        var intact = content.TrimEnd().EndsWith(ProbeConstants.Sentinel, StringComparison.Ordinal);

        Console.WriteLine($"    role={role,-7} chars={content.Length,6} words={words,5} " +
                          $"endsWithSentinel={intact}");
    }
}

static string ValidCompletionEnvelope()
{
    // Content that satisfies the project-evaluation validator: a score in range and
    // three non-empty narrative fields.
    var content = JsonSerializer.Serialize(new
    {
        score = 92,
        strengthPoints = "guclu",
        weaknessPoints = "zayif",
        improvementSuggestions = "oneri"
    });

    return Envelope(content);
}

static string MalformedCompletionEnvelope() =>
    // Deliberately unparseable, mirroring the repository's own corruption hook.
    Envelope("{ \"score\": 42, this is deliberately malformed JSON");

static string ErrorEnvelope() => JsonSerializer.Serialize(new
{
    error = new { code = "500", message = "probe" }
});

static string Envelope(string content) => JsonSerializer.Serialize(new
{
    id = "chatcmpl-probe",
    @object = "chat.completion",
    created = 0,
    model = "probe-local-no-azure-call",
    choices = new[]
    {
        new
        {
            index = 0,
            finish_reason = "stop",
            message = new { role = "assistant", content }
        }
    },
    usage = new { prompt_tokens = 1, completion_tokens = 1, total_tokens = 2 }
});

static string Shorten(string? reason)
{
    if (string.IsNullOrEmpty(reason)) return "-";
    return reason.Length <= 70 ? reason : reason[..70] + "...";
}

/// <summary>The non-secret inference parameters as shipped in appsettings.json.</summary>
internal sealed record ShippedParameters(
    string Deployment,
    double Temperature,
    int MaxOutputTokens,
    int MaxRetries,
    int TimeoutSeconds);

/// <summary>
/// Records the per-attempt telemetry the service reports, so application-level
/// attempts can be counted without reading logs.
/// </summary>
internal sealed class RecordingObserver : IAiCallObserver
{
    public List<AiCallTelemetry> Attempts { get; } = new();

    public void Record(AiCallTelemetry telemetry) => Attempts.Add(telemetry);
}

internal static class ProbeConstants
{
    public const string Sentinel = "ZZSENTINELENDOFDESCRIPTIONZZ";
}

using System.ClientModel.Primitives;
using System.Text.Json;
using Azure;
using Azure.AI.OpenAI;
using Graduation_Project.Services.Interfaces;
using GraduationProject.DTOs.AI;
using GraduationProject.Options;
using GraduationProject.Services.Interfaces;
using Microsoft.Extensions.Options;
using OpenAI.Chat;

namespace Graduation_Project.Services
{
    public class AiEvaluationService : IAiEvaluationService
    {
        private readonly AzureOpenAiOptions _options;
        private readonly ChatClient _chatClient;
        private readonly ILogger<AiEvaluationService> _logger;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public AiEvaluationService(
            IOptions<AzureOpenAiOptions> options,
            ILogger<AiEvaluationService> logger)
        {
            _options = options.Value;
            _logger = logger;

            if (string.IsNullOrWhiteSpace(_options.Endpoint))
                throw new Exception("AzureOpenAI Endpoint is missing.");

            if (string.IsNullOrWhiteSpace(_options.ApiKey))
                throw new Exception("AzureOpenAI ApiKey is missing.");

            if (string.IsNullOrWhiteSpace(_options.DeploymentName))
                throw new Exception("AzureOpenAI DeploymentName is missing.");

            // Transport-level configuration is set explicitly rather than left to SDK
            // defaults: NetworkTimeout bounds each HTTP attempt, RetryPolicy governs
            // retries on transient transport failures (429 / 5xx).
            var clientOptions = new AzureOpenAIClientOptions
            {
                NetworkTimeout = TimeSpan.FromSeconds(_options.TimeoutSeconds),
                RetryPolicy = new ClientRetryPolicy(maxRetries: _options.MaxRetries)
            };

            var azureClient = new AzureOpenAIClient(
                new Uri(_options.Endpoint),
                new AzureKeyCredential(_options.ApiKey),
                clientOptions);

            _chatClient = azureClient.GetChatClient(_options.DeploymentName);
        }

        /// <summary>
        /// Inference parameters applied to every model call. Built per call because
        /// ChatCompletionOptions is not documented as thread-safe for reuse.
        /// </summary>
        private ChatCompletionOptions BuildChatOptions() => new()
        {
            Temperature = (float)_options.Temperature,
            MaxOutputTokenCount = _options.MaxOutputTokens,
            ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat()
        };

        // ---------------------------------------------------------------------
        // Project evaluation
        // ---------------------------------------------------------------------

        public async Task<ProjectEvaluationResultDto> EvaluateProjectAsync(
            string projectTitle,
            string projectDescription)
        {
            const string systemPrompt = """
                You are an expert software project evaluator.

                CRITICAL INSTRUCTIONS:
                1. Return ONLY raw valid JSON.
                2. Do not wrap the JSON in markdown or use ```json.
                3. ALL text values (strengthPoints, weaknessPoints, improvementSuggestions) MUST be in TURKISH language (Türkçe).
                4. Keep the JSON keys in English as specified below.
                5. "score" MUST be a number between 0 and 100.

                Format:
                {
                  "score": 0,
                  "strengthPoints": "Türkçe açıklama",
                  "weaknessPoints": "Türkçe açıklama",
                  "improvementSuggestions": "Türkçe açıklama"
                }
                """;

            var userPrompt = $"""
                Project Title:
                {projectTitle}

                Project Description:
                {projectDescription}
                """;

            var outcome = await CallModelAsync<ProjectEvaluationJson>(
                systemPrompt,
                userPrompt,
                ValidateProjectEvaluation,
                nameof(EvaluateProjectAsync));

            if (!outcome.IsSuccess)
            {
                return new ProjectEvaluationResultDto
                {
                    Status = outcome.Status,
                    FailureReason = outcome.FailureReason,
                    Score = 0,
                    StrengthPoints = string.Empty,
                    WeaknessPoints = string.Empty,
                    ImprovementSuggestions = string.Empty,
                    RawResponse = outcome.RawResponse
                };
            }

            var json = outcome.Value!;

            return new ProjectEvaluationResultDto
            {
                Status = AiEvaluationStatus.Success,
                Score = NormalizeScore(json.Score),
                StrengthPoints = json.StrengthPoints ?? string.Empty,
                WeaknessPoints = json.WeaknessPoints ?? string.Empty,
                ImprovementSuggestions = json.ImprovementSuggestions ?? string.Empty,
                RawResponse = outcome.RawResponse
            };
        }

        private static string? ValidateProjectEvaluation(ProjectEvaluationJson json)
        {
            if (json.Score is < 0 or > 100)
                return $"'score' out of range: {json.Score}";

            if (string.IsNullOrWhiteSpace(json.StrengthPoints))
                return "required field 'strengthPoints' is missing or empty";

            if (string.IsNullOrWhiteSpace(json.WeaknessPoints))
                return "required field 'weaknessPoints' is missing or empty";

            if (string.IsNullOrWhiteSpace(json.ImprovementSuggestions))
                return "required field 'improvementSuggestions' is missing or empty";

            return null;
        }

        // ---------------------------------------------------------------------
        // CV / opportunity match
        // ---------------------------------------------------------------------

        public async Task<CvMatchResultDto> MatchCvToOpportunityAsync(
            string cvText,
            string opportunityDescription,
            string requiredSkills)
        {
            const string systemPrompt = """
                You are an expert recruitment assistant.

                CRITICAL INSTRUCTIONS:
                1. Return ONLY raw valid JSON.
                2. Do not wrap the JSON in markdown.
                3. The "summary" field MUST be written in TURKISH language (Türkçe).
                4. "matchPercentage" MUST be a number between 0 and 100.

                Format:
                {
                  "matchPercentage": 0,
                  "summary": "Türkçe özet açıklaması"
                }
                """;

            var userPrompt = $"""
                CV Text:
                {cvText}

                Opportunity Description:
                {opportunityDescription}

                Required Skills:
                {requiredSkills}
                """;

            var outcome = await CallModelAsync<CvMatchJson>(
                systemPrompt,
                userPrompt,
                ValidateCvMatch,
                nameof(MatchCvToOpportunityAsync));

            if (!outcome.IsSuccess)
            {
                return new CvMatchResultDto
                {
                    Status = outcome.Status,
                    FailureReason = outcome.FailureReason,
                    MatchPercentage = 0,
                    Summary = string.Empty,
                    RawResponse = outcome.RawResponse
                };
            }

            var json = outcome.Value!;

            return new CvMatchResultDto
            {
                Status = AiEvaluationStatus.Success,
                MatchPercentage = NormalizeScore(json.MatchPercentage),
                Summary = json.Summary ?? string.Empty,
                RawResponse = outcome.RawResponse
            };
        }

        private static string? ValidateCvMatch(CvMatchJson json)
        {
            if (json.MatchPercentage is < 0 or > 100)
                return $"'matchPercentage' out of range: {json.MatchPercentage}";

            if (string.IsNullOrWhiteSpace(json.Summary))
                return "required field 'summary' is missing or empty";

            return null;
        }

        // ---------------------------------------------------------------------
        // Shared call / retry / validation machinery
        // ---------------------------------------------------------------------

        /// <summary>
        /// Result of a model call after retries have been exhausted.
        /// </summary>
        private sealed class ModelOutcome<T>
        {
            public T? Value { get; init; }
            public AiEvaluationStatus Status { get; init; }
            public string? FailureReason { get; init; }
            public string RawResponse { get; init; } = string.Empty;
            public bool IsSuccess => Status == AiEvaluationStatus.Success;
        }

        /// <summary>
        /// Calls the model and validates the parsed result, retrying up to
        /// <see cref="AzureOpenAiOptions.MaxRetries"/> times when the response does not
        /// parse as JSON, is missing a required field, or carries an out-of-range score.
        ///
        /// Transport failures are not retried here - the client's own RetryPolicy already
        /// covers transient 429/5xx - so an exception is reported immediately as
        /// ServiceError rather than being conflated with a schema problem.
        /// </summary>
        private async Task<ModelOutcome<T>> CallModelAsync<T>(
            string systemPrompt,
            string userPrompt,
            Func<T, string?> validate,
            string operationName)
        {
            var maxAttempts = Math.Max(1, _options.MaxRetries + 1);
            var lastRaw = string.Empty;
            var lastReason = "no attempt was made";

            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                string raw;

                try
                {
                    var response = await _chatClient.CompleteChatAsync(
                        new ChatMessage[]
                        {
                            new SystemChatMessage(systemPrompt),
                            new UserChatMessage(userPrompt)
                        },
                        BuildChatOptions());

                    raw = string.Concat(
                        response.Value.Content
                            .Where(c => !string.IsNullOrWhiteSpace(c.Text))
                            .Select(c => c.Text));
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "{Operation}: model call failed on attempt {Attempt}/{MaxAttempts}. " +
                        "Reporting ServiceError.",
                        operationName, attempt, maxAttempts);

                    return new ModelOutcome<T>
                    {
                        Status = AiEvaluationStatus.ServiceError,
                        FailureReason = ex.Message,
                        RawResponse = string.Empty
                    };
                }

                lastRaw = raw;

                // --- parse ---
                T? parsed;
                try
                {
                    parsed = JsonSerializer.Deserialize<T>(CleanJson(raw), JsonOptions);
                }
                catch (JsonException ex)
                {
                    lastReason = $"response did not parse as JSON: {ex.Message}";
                    LogRetry(operationName, attempt, maxAttempts, lastReason);
                    continue;
                }

                if (parsed is null)
                {
                    lastReason = "response deserialised to null";
                    LogRetry(operationName, attempt, maxAttempts, lastReason);
                    continue;
                }

                // --- validate ---
                var validationError = validate(parsed);
                if (validationError is not null)
                {
                    lastReason = validationError;
                    LogRetry(operationName, attempt, maxAttempts, lastReason);
                    continue;
                }

                if (attempt > 1)
                {
                    _logger.LogInformation(
                        "{Operation}: succeeded on attempt {Attempt}/{MaxAttempts}.",
                        operationName, attempt, maxAttempts);
                }

                return new ModelOutcome<T>
                {
                    Value = parsed,
                    Status = AiEvaluationStatus.Success,
                    RawResponse = raw
                };
            }

            _logger.LogError(
                "{Operation}: schema validation failed on all {MaxAttempts} attempts. " +
                "Last reason: {Reason}. Reporting SchemaFailure - this is NOT a score of zero.",
                operationName, maxAttempts, lastReason);

            return new ModelOutcome<T>
            {
                Status = AiEvaluationStatus.SchemaFailure,
                FailureReason = lastReason,
                RawResponse = lastRaw
            };
        }

        private void LogRetry(string operationName, int attempt, int maxAttempts, string reason)
        {
            if (attempt < maxAttempts)
            {
                _logger.LogWarning(
                    "{Operation}: attempt {Attempt}/{MaxAttempts} rejected ({Reason}). Retrying.",
                    operationName, attempt, maxAttempts, reason);
            }
            else
            {
                _logger.LogWarning(
                    "{Operation}: attempt {Attempt}/{MaxAttempts} rejected ({Reason}). No retries left.",
                    operationName, attempt, maxAttempts, reason);
            }
        }

        private static string CleanJson(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "{}";

            raw = raw.Trim();

            // Strip markdown fences if the model emitted them despite instructions.
            if (raw.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
                raw = raw[7..].Trim();

            if (raw.StartsWith("```"))
                raw = raw[3..].Trim();

            if (raw.EndsWith("```"))
                raw = raw[..^3].Trim();

            var start = raw.IndexOf('{');
            var end = raw.LastIndexOf('}');

            if (start >= 0 && end > start)
                raw = raw[start..(end + 1)];

            return raw.Trim();
        }

        private static decimal NormalizeScore(decimal score)
        {
            if (score < 0) return 0;
            if (score > 100) return 100;
            return score;
        }

        private class ProjectEvaluationJson
        {
            public decimal Score { get; set; }
            public string? StrengthPoints { get; set; }
            public string? WeaknessPoints { get; set; }
            public string? ImprovementSuggestions { get; set; }
        }

        private class CvMatchJson
        {
            public decimal MatchPercentage { get; set; }
            public string? Summary { get; set; }
        }
    }
}

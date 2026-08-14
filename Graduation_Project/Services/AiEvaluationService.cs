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

        public async Task<ProjectEvaluationResultDto> EvaluateProjectAsync(string projectTitle, string projectDescription)
        {
            _logger.LogWarning("AI EvaluateProjectAsync started for Turkish response");

            try
            {
                var systemPrompt = """
                You are an expert software project evaluator.
                
                CRITICAL INSTRUCTIONS:
                1. Return ONLY raw valid JSON.
                2. Do not wrap the JSON in markdown or use ```json.
                3. ALL text values (strengthPoints, weaknessPoints, improvementSuggestions) MUST be in TURKISH language (Türkçe).
                4. Keep the JSON keys in English as specified below.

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

                var response = await _chatClient.CompleteChatAsync(
                    new ChatMessage[]
                    {
                        new SystemChatMessage(systemPrompt),
                        new UserChatMessage(userPrompt)
                    },
                    BuildChatOptions());

                var raw = string.Concat(
                    response.Value.Content
                        .Where(x => !string.IsNullOrWhiteSpace(x.Text))
                        .Select(x => x.Text));

                var cleanedJson = CleanJson(raw);

                var json = JsonSerializer.Deserialize<ProjectEvaluationJson>(
                    cleanedJson,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });

                return new ProjectEvaluationResultDto
                {
                    Score = NormalizeScore(json?.Score ?? 0),
                    StrengthPoints = json?.StrengthPoints ?? string.Empty,
                    WeaknessPoints = json?.WeaknessPoints ?? string.Empty,
                    ImprovementSuggestions = json?.ImprovementSuggestions ?? string.Empty,
                    RawResponse = raw
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AI evaluation failed");

                return new ProjectEvaluationResultDto
                {
                    Score = 0,
                    StrengthPoints = "Değerlendirme başarısız",
                    WeaknessPoints = ex.Message,
                    ImprovementSuggestions = "Lütfen Azure OpenAI yapılandırmasını kontrol edin.",
                    RawResponse = ex.ToString()
                };
            }
        }

        public async Task<CvMatchResultDto> MatchCvToOpportunityAsync(string cvText, string opportunityDescription, string requiredSkills)
        {
            try
            {
                var systemPrompt = """
                You are an expert recruitment assistant.

                CRITICAL INSTRUCTIONS:
                1. Return ONLY raw valid JSON.
                2. Do not wrap the JSON in markdown.
                3. The "summary" field MUST be written in TURKISH language (Türkçe).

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

                var response = await _chatClient.CompleteChatAsync(
                    new ChatMessage[]
                    {
                        new SystemChatMessage(systemPrompt),
                        new UserChatMessage(userPrompt)
                    },
                    BuildChatOptions());

                var raw = string.Concat(
                    response.Value.Content
                        .Where(c => !string.IsNullOrWhiteSpace(c.Text))
                        .Select(c => c.Text));

                var cleanedJson = CleanJson(raw);

                var json = JsonSerializer.Deserialize<CvMatchJson>(
                    cleanedJson,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });

                return new CvMatchResultDto
                {
                    MatchPercentage = NormalizeScore(json?.MatchPercentage ?? 0),
                    Summary = json?.Summary ?? string.Empty,
                    RawResponse = raw
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while matching CV to opportunity.");

                return new CvMatchResultDto
                {
                    MatchPercentage = 0,
                    Summary = $"Eşleştirme hatası: {ex.Message}",
                    RawResponse = ex.ToString()
                };
            }
        }

        private static string CleanJson(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "{}";

            raw = raw.Trim();

            // إزالة علامات Markdown إذا وجدت بالخطأ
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
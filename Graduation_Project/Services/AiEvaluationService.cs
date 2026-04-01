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

            var azureClient = new AzureOpenAIClient(
                new Uri(_options.Endpoint),
                new AzureKeyCredential(_options.ApiKey));

            _chatClient = azureClient.GetChatClient(_options.DeploymentName);
        }

        public async Task<ProjectEvaluationResultDto> EvaluateProjectAsync(string projectTitle, string projectDescription)
        {
            _logger.LogWarning("AI EvaluateProjectAsync started");
            _logger.LogWarning("Endpoint: {Endpoint}", _options.Endpoint);
            _logger.LogWarning("Deployment: {Deployment}", _options.DeploymentName);
            _logger.LogWarning("Title: {Title}", projectTitle);

            try
            {
                var systemPrompt = """
You are an expert software project evaluator.

Return ONLY raw valid JSON.
Do not wrap the JSON in markdown.
Do not use ```json or ``` fences.

Format:
{
  "score": 0,
  "strengthPoints": "string",
  "weaknessPoints": "string",
  "improvementSuggestions": "string"
}
""";

                var userPrompt = $"""
Project Title:
{projectTitle}

Project Description:
{projectDescription}
""";

                _logger.LogWarning("Before CompleteChatAsync");

                var response = await _chatClient.CompleteChatAsync(
                    new ChatMessage[]
                    {
                        new SystemChatMessage(systemPrompt),
                        new UserChatMessage(userPrompt)
                    });

                _logger.LogWarning("After CompleteChatAsync");

                var raw = string.Concat(
                    response.Value.Content
                        .Where(x => !string.IsNullOrWhiteSpace(x.Text))
                        .Select(x => x.Text));

                _logger.LogWarning("Raw response: {Raw}", raw);

                var cleanedJson = CleanJson(raw);

                _logger.LogWarning("Cleaned JSON: {CleanedJson}", cleanedJson);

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
                    StrengthPoints = "Evaluation failed",
                    WeaknessPoints = ex.Message,
                    ImprovementSuggestions = "Check AI response format and Azure OpenAI configuration.",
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

Return ONLY raw valid JSON.
Do not wrap the JSON in markdown.
Do not use ```json or ``` fences.

Format:
{
  "matchPercentage": 0,
  "summary": "string"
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

                _logger.LogWarning("Before CompleteChatAsync for CV match");

                var response = await _chatClient.CompleteChatAsync(
                    new ChatMessage[]
                    {
                        new SystemChatMessage(systemPrompt),
                        new UserChatMessage(userPrompt)
                    });

                _logger.LogWarning("After CompleteChatAsync for CV match");

                var raw = string.Concat(
                    response.Value.Content
                        .Where(c => !string.IsNullOrWhiteSpace(c.Text))
                        .Select(c => c.Text));

                _logger.LogInformation("AI Raw CV Match Response: {Raw}", raw);

                var cleanedJson = CleanJson(raw);

                _logger.LogInformation("Cleaned CV Match JSON: {CleanedJson}", cleanedJson);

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
                    Summary = $"Match failed: {ex.Message}",
                    RawResponse = ex.ToString()
                };
            }
        }

        private static string CleanJson(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "{}";

            raw = raw.Trim();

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
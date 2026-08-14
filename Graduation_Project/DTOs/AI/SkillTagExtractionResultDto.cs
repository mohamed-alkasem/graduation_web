namespace GraduationProject.DTOs.AI
{
    /// <summary>
    /// Skill and domain tags extracted from free text by the model.
    ///
    /// The model is used only for this extraction and for project quality. It is never
    /// asked for the final match percentage - that arithmetic is done in C# by
    /// MatchScoreCalculator so it is inspectable, reproducible and testable.
    /// </summary>
    public class SkillTagExtractionResultDto
    {
        /// <summary>Technology / skill tags, e.g. "c#", "asp.net core", "sql server".</summary>
        public List<string> Skills { get; set; } = new();

        /// <summary>Application domain tags, e.g. "healthcare", "fintech", "e-commerce".</summary>
        public List<string> Domains { get; set; } = new();

        public AiEvaluationStatus Status { get; set; } = AiEvaluationStatus.Success;

        public string? FailureReason { get; set; }

        public string RawResponse { get; set; } = string.Empty;

        public bool IsSuccess => Status == AiEvaluationStatus.Success;
    }
}

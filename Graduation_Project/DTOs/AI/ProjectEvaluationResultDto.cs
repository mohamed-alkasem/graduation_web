namespace GraduationProject.DTOs.AI
{
    public class ProjectEvaluationResultDto
    {
        public decimal Score { get; set; }
        public string StrengthPoints { get; set; } = string.Empty;
        public string WeaknessPoints { get; set; } = string.Empty;
        public string ImprovementSuggestions { get; set; } = string.Empty;
        public string RawResponse { get; set; } = string.Empty;
    }
}
using GraduationProject.Models.Common;

namespace GraduationProject.Models
{
    public class ProjectEvaluation : BaseEntity
    {
        public int ProjectId { get; set; }
        public Project Project { get; set; } = null!;

        public decimal Score { get; set; }

        public string StrengthPoints { get; set; } = string.Empty;
        public string WeaknessPoints { get; set; } = string.Empty;
        public string ImprovementSuggestions { get; set; } = string.Empty;

        public string? RawAiResponse { get; set; }
    }
}
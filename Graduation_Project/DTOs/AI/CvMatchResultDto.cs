namespace GraduationProject.DTOs.AI
{
    public class CvMatchResultDto
    {
        /// <summary>
        /// Only meaningful when <see cref="Status"/> is
        /// <see cref="AiEvaluationStatus.Success"/>. On any other status this is 0
        /// as a placeholder and must not be shown or stored as a score.
        /// </summary>
        public decimal MatchPercentage { get; set; }

        public string Summary { get; set; } = string.Empty;
        public string RawResponse { get; set; } = string.Empty;

        public AiEvaluationStatus Status { get; set; } = AiEvaluationStatus.Success;

        /// <summary>Diagnostic detail when <see cref="Status"/> is not Success.</summary>
        public string? FailureReason { get; set; }

        public bool IsSuccess => Status == AiEvaluationStatus.Success;
    }
}

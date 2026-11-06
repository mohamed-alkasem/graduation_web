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

        // There is deliberately no RawAiResponse column. The full model completion used to
        // be persisted here, which stored an echo of the student's free text - including
        // anything the scrubber was meant to keep out of the record - indefinitely and
        // with no access control of its own. Only the parsed fields above are kept.
    }
}
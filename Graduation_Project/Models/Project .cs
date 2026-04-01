using GraduationProject.Models.Common;

namespace GraduationProject.Models
{
    public class Project : BaseEntity
    {
        public int StudentProfileId { get; set; }
        public StudentProfile StudentProfile { get; set; } = null!;

        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? RepositoryUrl { get; set; }
        public string? DemoUrl { get; set; }
        public string? FilePath { get; set; }

        public ProjectEvaluationStatus EvaluationStatus { get; set; } = ProjectEvaluationStatus.Pending;

        public ProjectEvaluation? ProjectEvaluation { get; set; }
    }
}
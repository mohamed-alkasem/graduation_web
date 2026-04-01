namespace GraduationProject.ViewModels.Project
{
    public class ProjectDetailsViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? RepositoryUrl { get; set; }
        public string? DemoUrl { get; set; }
        public string EvaluationStatus { get; set; } = string.Empty;
    }
}
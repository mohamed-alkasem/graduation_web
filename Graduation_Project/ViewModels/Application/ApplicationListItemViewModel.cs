namespace GraduationProject.ViewModels.Application
{
    public class ApplicationListItemViewModel
    {
        public int ApplicationId { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string OpportunityTitle { get; set; } = string.Empty;
        public decimal MatchPercentage { get; set; }
        public bool IsBlindApplication { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }
}
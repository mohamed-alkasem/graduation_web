namespace GraduationProject.ViewModels.Opportunity
{
    public class OpportunityCardViewModel
    {
        public int Id { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string RequiredSkills { get; set; } = string.Empty;
        public DateTime Deadline { get; set; }
    }
}
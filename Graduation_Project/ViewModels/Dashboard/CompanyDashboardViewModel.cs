namespace GraduationProject.ViewModels.Dashboard
{
    public class CompanyDashboardViewModel
    {
        public string CompanyName { get; set; } = string.Empty;
        public bool IsApproved { get; set; }

        public int OpportunitiesCount { get; set; }
        public int ApplicantsCount { get; set; }
    }
}
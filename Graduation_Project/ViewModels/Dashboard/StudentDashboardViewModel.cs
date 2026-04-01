namespace GraduationProject.ViewModels.Dashboard
{
    public class StudentDashboardViewModel
    {
        public string FullName { get; set; } = string.Empty;
        public string University { get; set; } = string.Empty;
        public string Major { get; set; } = string.Empty;

        public int ProjectsCount { get; set; }
        public int ApplicationsCount { get; set; }
        public int NotificationsCount { get; set; }
    }
}
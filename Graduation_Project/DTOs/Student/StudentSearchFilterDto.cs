namespace Graduation_Project.DTOs.Student
{
    public class StudentSearchFilterDto
    {
        public string? Name { get; set; }
        public string? University { get; set; }
        public string? Faculty { get; set; }
        public string? Major { get; set; }
        public int? AcademicYear { get; set; }
        public string? Skill { get; set; }
        public int? MinScore { get; set; }
        public string? ProjectTitle { get; set; }
        public bool? HasProjects { get; set; }
    }
}
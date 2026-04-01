using System.ComponentModel.DataAnnotations;

namespace Graduation_Project.DTOs.Student
{
    public class UpdateStudentProfileDto
    {
        [Required]
        [StringLength(150)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string University { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string Faculty { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string Major { get; set; } = string.Empty;

        [Range(1, 10)]
        public int AcademicYear { get; set; }

        [StringLength(1000)]
        public string? Bio { get; set; }

        [Url]
        public string? LinkedInUrl { get; set; }

        [Url]
        public string? GitHubUrl { get; set; }

        [Url]
        public string? PortfolioUrl { get; set; }

        [Phone]
        public string? PhoneNumber { get; set; }

        public string? SkillsText { get; set; }
    }
}
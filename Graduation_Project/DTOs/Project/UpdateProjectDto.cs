using System.ComponentModel.DataAnnotations;

namespace GraduationProject.DTOs.Project
{
    public class UpdateProjectDto
    {
        [Required]
        public int Id { get; set; }

        [Required]
        [StringLength(150)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [StringLength(3000)]
        public string Description { get; set; } = string.Empty;

        [Url]
        public string? RepositoryUrl { get; set; }

        [Url]
        public string? DemoUrl { get; set; }
    }
}
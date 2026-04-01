using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Graduation_Project.DTOs.Project
{
    public class CreateProjectDto
    {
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

        public IFormFile? ProjectFile { get; set; }
    }
}
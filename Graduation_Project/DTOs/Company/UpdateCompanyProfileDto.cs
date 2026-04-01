using System.ComponentModel.DataAnnotations;

namespace Graduation_Project.DTOs.Company
{
    public class UpdateCompanyProfileDto
    {
        [Required]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [StringLength(200)]
        public string CompanyName { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string Industry { get; set; } = string.Empty;

        [Required]
        [StringLength(3000)]
        public string Description { get; set; } = string.Empty;

        [Url]
        public string? WebsiteUrl { get; set; }

        [Phone]
        public string? PhoneNumber { get; set; }
    }
}
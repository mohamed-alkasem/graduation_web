using System.ComponentModel.DataAnnotations;
using GraduationProject.Models;

namespace GraduationProject.DTOs.Opportunity
{
    public class CreateOpportunityDto
    {
        [Required]
        [StringLength(150)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [StringLength(4000)]
        public string Description { get; set; } = string.Empty;

        [Required]
        public OpportunityType Type { get; set; }

        [Required]
        public string RequiredSkills { get; set; } = string.Empty;

        public string? Requirements { get; set; }

        [Required]
        public DateTime Deadline { get; set; }
    }
}
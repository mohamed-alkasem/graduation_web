using GraduationProject.Models;

namespace GraduationProject.DTOs.Opportunity
{
    public class UpdateOpportunityDto
    {
        public int Id { get; set; }
        public int CompanyProfileId { get; set; }

        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        public OpportunityType Type { get; set; }
        public string RequiredSkills { get; set; } = string.Empty;
        public string? Requirements { get; set; }

        public DateTime Deadline { get; set; }
        public bool IsActive { get; set; }
    }
}
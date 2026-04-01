using GraduationProject.Models.Common;
using static System.Net.Mime.MediaTypeNames;

namespace GraduationProject.Models
{
    public class Opportunity : BaseEntity
    {
        public int CompanyProfileId { get; set; }
        public CompanyProfile CompanyProfile { get; set; } = null!;

        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        public OpportunityType Type { get; set; }
        public string RequiredSkills { get; set; } = string.Empty;
        public string? Requirements { get; set; }

        public DateTime Deadline { get; set; }
        public bool IsActive { get; set; } = true;

        public ICollection<Application> Applications { get; set; } = new List<Application>();
    }
}
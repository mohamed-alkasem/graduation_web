using GraduationProject.Models.Common;
using GraduationProject.Models.Identity;

namespace GraduationProject.Models
{
    public class CompanyProfile : BaseEntity
    {
        public string UserId { get; set; } = string.Empty;
        public ApplicationUser User { get; set; } = null!;

        public string CompanyName { get; set; } = string.Empty;
        public string Industry { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? WebsiteUrl { get; set; }
        public bool IsApproved { get; set; } = false;

        public ICollection<Opportunity> Opportunities { get; set; } = new List<Opportunity>();
    }
}
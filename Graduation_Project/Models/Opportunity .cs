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

        // --- Model-extracted posting tags, stored once per posting version ---
        //
        // The posting text used to be re-sent for tag extraction at every application.
        // Model output is not deterministic, so two applicants to the same posting could
        // be scored against different extracted domain tags. The tags are now extracted
        // at the first application to a given version of the posting and reused for every
        // later applicant; editing the title, description, required skills or
        // requirements changes the hash and triggers a fresh extraction.

        /// <summary>Model-extracted skill tags, one per line. Recorded, not used for skill fit.</summary>
        public string? ExtractedSkillTags { get; set; }

        /// <summary>Model-extracted domain tags, one per line. Used for domain relevance.</summary>
        public string? ExtractedDomainTags { get; set; }

        /// <summary>SHA-256 (hex) of the posting text the stored tags were extracted from.</summary>
        public string? TagSourceHash { get; set; }

        public DateTime? TagsExtractedAt { get; set; }

        public ICollection<Application> Applications { get; set; } = new List<Application>();
    }
}
using System.ComponentModel.DataAnnotations;

namespace GraduationProject.DTOs.Application
{
    public class CreateApplicationDto
    {
        [Required]
        public int OpportunityId { get; set; }

        public bool IsBlindApplication { get; set; }
    }
}   
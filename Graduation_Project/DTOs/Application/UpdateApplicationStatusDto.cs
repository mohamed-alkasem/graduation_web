using System.ComponentModel.DataAnnotations;
using GraduationProject.Models;

namespace GraduationProject.DTOs.Application
{
    public class UpdateApplicationStatusDto
    {
        [Required]
        public int ApplicationId { get; set; }

        [Required]
        public ApplicationStatus Status { get; set; }
    }
}
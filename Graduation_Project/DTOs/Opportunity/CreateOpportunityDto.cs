using System.ComponentModel.DataAnnotations;
using GraduationProject.Models;

namespace GraduationProject.DTOs.Opportunity
{
    public class CreateOpportunityDto
    {
        [Required(ErrorMessage = "Fırsat başlığı alanı zorunludur.")]
        [StringLength(150, ErrorMessage = "Başlık en fazla 150 karakter olabilir.")]
        [Display(Name = "Fırsat Başlığı")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Açıklama alanı zorunludur.")]
        [StringLength(4000, ErrorMessage = "Açıklama en fazla 4000 karakter olabilir.")]
        [Display(Name = "Açıklama")]
        public string Description { get; set; } = string.Empty;

        [Required(ErrorMessage = "Lütfen bir fırsat türü seçin.")]
        [Display(Name = "Fırsat Türü")]
        public OpportunityType Type { get; set; }

        [Required(ErrorMessage = "Gerekli yetenekler alanı zorunludur.")]
        [Display(Name = "Gerekli Yetenekler")]
        public string RequiredSkills { get; set; } = string.Empty;

        [Display(Name = "Gereksinimler")]
        public string? Requirements { get; set; }

        [Required(ErrorMessage = "Son başvuru tarihi zorunludur.")]
        [Display(Name = "Son Başvuru Tarihi")]
        [DataType(DataType.Date)]
        public DateTime Deadline { get; set; }
    }
}
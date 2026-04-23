using System.ComponentModel.DataAnnotations;

namespace Graduation_Project.DTOs.Company
{
    public class UpdateCompanyProfileDto
    {
        [Required(ErrorMessage = "Tam ad alanı zorunludur.")]
        [StringLength(100)]
        [Display(Name = "Tam Ad")] // هذا ما سيظهر في الـ label بالواجهة
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Şirket adı alanı zorunludur.")]
        [StringLength(200)]
        [Display(Name = "Şirket Adı")]
        public string CompanyName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Sektör alanı zorunludur.")]
        [StringLength(150)]
        [Display(Name = "Sektör")]
        public string Industry { get; set; } = string.Empty;

        [Required(ErrorMessage = "Açıklama alanı zorunludur.")]
        [StringLength(3000)]
        [Display(Name = "Şirket Açıklaması")]
        public string Description { get; set; } = string.Empty;

        [Url(ErrorMessage = "Lütfen geçerli bir web sitesi adresi girin.")]
        [Display(Name = "Web Sitesi")]
        public string? WebsiteUrl { get; set; }

        [Phone(ErrorMessage = "Lütfen geçerli bir telefon numarası girin.")]
        [Display(Name = "Telefon Numarası")]
        public string? PhoneNumber { get; set; }
    }
}
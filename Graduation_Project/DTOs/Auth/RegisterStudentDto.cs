using System.ComponentModel.DataAnnotations;

namespace GraduationProject.DTOs.Auth
{
    public class RegisterStudentDto
    {
        [Required]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [StringLength(100, MinimumLength = 6)]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required]
        [Compare(nameof(Password))]
        [DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string University { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string Faculty { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string Major { get; set; } = string.Empty;

        [Range(1, 10)]
        public int AcademicYear { get; set; }

        [Phone]
        public string? PhoneNumber { get; set; }
    }
}
using Microsoft.AspNetCore.Identity;

namespace GraduationProject.Models.Identity
{
    public class ApplicationUser : IdentityUser
    {
        public string FullName { get; set; } = string.Empty;
        public UserRole RoleType { get; set; }

        public StudentProfile? StudentProfile { get; set; }
        public CompanyProfile? CompanyProfile { get; set; }

        public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
    }
}
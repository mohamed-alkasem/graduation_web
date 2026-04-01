using GraduationProject.Models.Common;
using GraduationProject.Models.Identity;

namespace GraduationProject.Models
{
    public class Notification : BaseEntity
    {
        public string UserId { get; set; } = string.Empty;
        public ApplicationUser User { get; set; } = null!;

        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public NotificationType Type { get; set; } = NotificationType.General;

        public bool IsRead { get; set; } = false;
    }
}
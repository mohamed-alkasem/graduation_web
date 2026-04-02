using GraduationProject.Models.Common;
using GraduationProject.Models.Identity;

namespace GraduationProject.Models
{
    public class Message : BaseEntity
    {
        public int ApplicationId { get; set; }
        public Application Application { get; set; } = null!;

        public string SenderUserId { get; set; } = string.Empty;
        public ApplicationUser SenderUser { get; set; } = null!;

        public string ReceiverUserId { get; set; } = string.Empty;
        public ApplicationUser ReceiverUser { get; set; } = null!;

        public string Content { get; set; } = string.Empty;

        public bool IsRead { get; set; } = false;
    }
}
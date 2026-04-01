using GraduationProject.Models;

namespace GraduationProject.Services.Interfaces
{
    public interface INotificationService
    {
        Task CreateAsync(string userId, string title, string message, NotificationType type);
        Task<IEnumerable<Notification>> GetUserNotificationsAsync(string userId);
        Task MarkAsReadAsync(int notificationId);
    }
}
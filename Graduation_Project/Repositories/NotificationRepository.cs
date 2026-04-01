using GraduationProject.Data;
using GraduationProject.Models;
using GraduationProject.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GraduationProject.Repositories
{
    public class NotificationRepository(ApplicationDbContext context)
        : Repository<Notification>(context), INotificationRepository
    {
        public async Task<IEnumerable<Notification>> GetUserNotificationsAsync(string userId)
        {
            return await _context.Notifications
                .Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();
        }
    }
}
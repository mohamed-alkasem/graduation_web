using GraduationProject.Data;
using GraduationProject.Models;
using GraduationProject.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GraduationProject.Repositories
{
    public class MessageRepository(ApplicationDbContext context)
        : Repository<Message>(context), IMessageRepository
    {
        public async Task<IEnumerable<Message>> GetMessagesByApplicationAsync(int applicationId)
        {
            return await _context.Messages
                .Where(m => m.ApplicationId == applicationId)
                .Include(m => m.SenderUser)
                .Include(m => m.ReceiverUser)
                .Include(m => m.Application)
                    .ThenInclude(a => a.Opportunity)
                .OrderBy(m => m.CreatedAt)
                .ToListAsync();
        }

        public async Task<int> GetUnreadCountAsync(string userId)
        {
            return await _context.Messages
                .CountAsync(m => m.ReceiverUserId == userId && !m.IsRead);
        }

        public async Task<IEnumerable<Message>> GetUnreadMessagesForUserAsync(string userId)
        {
            return await _context.Messages
                .Where(m => m.ReceiverUserId == userId && !m.IsRead)
                .Include(m => m.SenderUser)
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync();
        }

        public async Task<IEnumerable<Message>> GetUserMessagesAsync(string userId)
        {
            return await _context.Messages
                .Where(m => m.SenderUserId == userId || m.ReceiverUserId == userId)
                .Include(m => m.SenderUser)
                .Include(m => m.ReceiverUser)
                .Include(m => m.Application)
                    .ThenInclude(a => a.Opportunity)
                        .ThenInclude(o => o.CompanyProfile)
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync();
        }
    }
}
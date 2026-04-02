using GraduationProject.Models;

namespace GraduationProject.Repositories.Interfaces
{
    public interface IMessageRepository : IRepository<Message>
    {
        Task<IEnumerable<Message>> GetMessagesByApplicationAsync(int applicationId);
        Task<int> GetUnreadCountAsync(string userId);
        Task<IEnumerable<Message>> GetUnreadMessagesForUserAsync(string userId);
        Task<IEnumerable<Message>> GetUserMessagesAsync(string userId);
    }
}
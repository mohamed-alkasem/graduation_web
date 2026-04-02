using Graduation_Project.ViewModels.Messages;
using GraduationProject.Models;

namespace GraduationProject.Services.Interfaces
{
    public interface IMessageService
    {
        Task<bool> CanAccessConversationAsync(int applicationId, string currentUserId);
        Task<bool> CanStartConversationAsync(int applicationId, string currentUserId);
        Task<IEnumerable<Message>> GetConversationMessagesAsync(int applicationId, string currentUserId);
        Task<IEnumerable<ConversationListItemViewModel>> GetUserConversationsAsync(string userId);
        Task<bool> SendMessageAsync(int applicationId, string senderUserId, string content);
        Task MarkConversationAsReadAsync(int applicationId, string currentUserId);
        Task<int> GetUnreadCountAsync(string userId);
    }
}
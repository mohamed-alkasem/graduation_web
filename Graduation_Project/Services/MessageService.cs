using Graduation_Project.Hubs;
using Graduation_Project.Repositories.Interfaces;
using Graduation_Project.ViewModels.Messages;
using GraduationProject.Models;
using GraduationProject.Repositories.Interfaces;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace GraduationProject.Services
{
    public class MessageService : IMessageService
    {
        private readonly IMessageRepository _messageRepository;
        private readonly IApplicationRepository _applicationRepository;
        private readonly ICompanyRepository _companyRepository;
        private readonly IStudentRepository _studentRepository;
        private readonly INotificationService _notificationService;
        private readonly IHubContext<ChatHub> _hubContext;

        public MessageService(
            IMessageRepository messageRepository,
            IApplicationRepository applicationRepository,
            ICompanyRepository companyRepository,
            IStudentRepository studentRepository,
            INotificationService notificationService,
            IHubContext<ChatHub> hubContext)
        {
            _messageRepository = messageRepository;
            _applicationRepository = applicationRepository;
            _companyRepository = companyRepository;
            _studentRepository = studentRepository;
            _notificationService = notificationService;
            _hubContext = hubContext;
        }

        public async Task<bool> CanAccessConversationAsync(int applicationId, string currentUserId)
        {
            var application = await _applicationRepository.GetByIdAsync(applicationId);
            if (application is null)
                return false;

            var student = await _studentRepository.GetByIdAsync(application.StudentProfileId);
            if (student is null)
                return false;

            var applications = await _applicationRepository.GetApplicationsForOpportunityAsync(application.OpportunityId);
            var fullApplication = applications.FirstOrDefault(a => a.Id == applicationId);
            if (fullApplication is null)
                return false;

            var companyUserId = fullApplication.Opportunity.CompanyProfile.UserId;
            var studentUserId = student.UserId;

            return currentUserId == studentUserId || currentUserId == companyUserId;
        }

        public async Task<bool> CanStartConversationAsync(int applicationId, string currentUserId)
        {
            var application = await _applicationRepository.GetByIdAsync(applicationId);
            if (application is null)
                return false;

            var student = await _studentRepository.GetByIdAsync(application.StudentProfileId);
            if (student is null)
                return false;

            var applications = await _applicationRepository.GetApplicationsForOpportunityAsync(application.OpportunityId);
            var fullApplication = applications.FirstOrDefault(a => a.Id == applicationId);
            if (fullApplication is null)
                return false;

            var companyUserId = fullApplication.Opportunity.CompanyProfile.UserId;
            var studentUserId = student.UserId;

            var isParticipant = currentUserId == studentUserId || currentUserId == companyUserId;
            if (!isParticipant)
                return false;

            if (!application.IsBlindApplication)
                return true;

            return application.Status == ApplicationStatus.Shortlisted
                || application.Status == ApplicationStatus.InterviewScheduled
                || application.Status == ApplicationStatus.Accepted;
        }

        public async Task<IEnumerable<Message>> GetConversationMessagesAsync(int applicationId, string currentUserId)
        {
            var canAccess = await CanAccessConversationAsync(applicationId, currentUserId);
            if (!canAccess)
                return Enumerable.Empty<Message>();

            return await _messageRepository.GetMessagesByApplicationAsync(applicationId);
        }

        public async Task<IEnumerable<ConversationListItemViewModel>> GetUserConversationsAsync(string userId)
        {
            var messages = await _messageRepository.GetUserMessagesAsync(userId);

            var result = messages
                .GroupBy(m => m.ApplicationId)
                .Select(g =>
                {
                    var latest = g.OrderByDescending(x => x.CreatedAt).First();

                    var otherUserName = latest.SenderUserId == userId
                        ? (latest.ReceiverUser?.FullName ?? "Kullanıcı")
                        : (latest.SenderUser?.FullName ?? "Kullanıcı");

                    return new ConversationListItemViewModel
                    {
                        ApplicationId = g.Key,
                        OtherUserName = otherUserName,
                        OpportunityTitle = latest.Application?.Opportunity?.Title ?? "Pozisyon",
                        LastMessage = latest.Content,
                        LastMessageAt = latest.CreatedAt,
                        UnreadCount = g.Count(x => x.ReceiverUserId == userId && !x.IsRead)
                    };
                })
                .OrderByDescending(x => x.LastMessageAt)
                .ToList();

            return result;
        }

        public async Task<bool> SendMessageAsync(int applicationId, string senderUserId, string content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return false;

            var canStart = await CanStartConversationAsync(applicationId, senderUserId);
            if (!canStart)
                return false;

            var application = await _applicationRepository.GetByIdAsync(applicationId);
            if (application is null)
                return false;

            var student = await _studentRepository.GetByIdAsync(application.StudentProfileId);
            if (student is null)
                return false;

            var applications = await _applicationRepository.GetApplicationsForOpportunityAsync(application.OpportunityId);
            var fullApplication = applications.FirstOrDefault(a => a.Id == applicationId);
            if (fullApplication is null)
                return false;

            var companyUserId = fullApplication.Opportunity.CompanyProfile.UserId;
            var studentUserId = student.UserId;

            string receiverUserId;

            if (senderUserId == studentUserId)
                receiverUserId = companyUserId;
            else if (senderUserId == companyUserId)
                receiverUserId = studentUserId;
            else
                return false;

            var message = new Message
            {
                ApplicationId = applicationId,
                SenderUserId = senderUserId,
                ReceiverUserId = receiverUserId,
                Content = content.Trim(),
                IsRead = false
            };

            await _messageRepository.AddAsync(message);
            await _messageRepository.SaveChangesAsync();

            await _notificationService.CreateAsync(
                receiverUserId,
                "Yeni Mesaj",
                "Size yeni bir mesaj gönderildi.",
                NotificationType.General);

            await _hubContext.Clients.User(receiverUserId).SendAsync("ReceiveMessage", new
            {
                applicationId = applicationId,
                senderUserId = senderUserId,
                content = message.Content,
                createdAt = message.CreatedAt.ToString("yyyy-MM-dd HH:mm")
            });

            await _hubContext.Clients.User(receiverUserId).SendAsync("RefreshBadges");

            return true;
        }

        public async Task MarkConversationAsReadAsync(int applicationId, string currentUserId)
        {
            var canAccess = await CanAccessConversationAsync(applicationId, currentUserId);
            if (!canAccess)
                return;

            var messages = await _messageRepository.GetMessagesByApplicationAsync(applicationId);

            var unreadMessages = messages
                .Where(m => m.ReceiverUserId == currentUserId && !m.IsRead)
                .ToList();

            foreach (var message in unreadMessages)
            {
                message.IsRead = true;
                message.UpdatedAt = DateTime.UtcNow;
                _messageRepository.Update(message);
            }

            await _messageRepository.SaveChangesAsync();
        }

        public async Task<int> GetUnreadCountAsync(string userId)
        {
            return await _messageRepository.GetUnreadCountAsync(userId);
        }
    }
}
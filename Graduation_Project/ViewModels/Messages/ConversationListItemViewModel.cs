namespace Graduation_Project.ViewModels.Messages
{
    public class ConversationListItemViewModel
    {
        public int ApplicationId { get; set; }
        public string OtherUserName { get; set; } = string.Empty;
        public string OpportunityTitle { get; set; } = string.Empty;
        public string LastMessage { get; set; } = string.Empty;
        public DateTime LastMessageAt { get; set; }
        public int UnreadCount { get; set; }
    }
}
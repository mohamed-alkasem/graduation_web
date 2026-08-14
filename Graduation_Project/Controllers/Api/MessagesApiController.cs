using System.Security.Claims;
using Graduation_Project.DTOs.Api;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Graduation_Project.Controllers.Api
{
    [ApiController]
    [Route("api/messages")]
    [Authorize(AuthenticationSchemes = "Bearer")]
    public class MessagesApiController : ControllerBase
    {
        private readonly IMessageService _messageService;

        public MessagesApiController(IMessageService messageService)
        {
            _messageService = messageService;
        }

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        [HttpGet]
        public async Task<IActionResult> GetConversations()
        {
            var conversations = await _messageService.GetUserConversationsAsync(UserId);

            var result = conversations.Select(c => new
            {
                c.ApplicationId,
                c.OtherUserName,
                c.OpportunityTitle,
                c.LastMessage,
                lastMessageAt = c.LastMessageAt,
                c.UnreadCount
            });

            return Ok(ApiResponse<object>.Ok(result));
        }

        [HttpGet("{applicationId:int}")]
        public async Task<IActionResult> GetMessages(int applicationId)
        {
            var canAccess = await _messageService.CanAccessConversationAsync(applicationId, UserId);
            if (!canAccess) return Forbid();

            var messages = await _messageService.GetConversationMessagesAsync(applicationId, UserId);
            await _messageService.MarkConversationAsReadAsync(applicationId, UserId);

            var result = messages.Select(m => new
            {
                m.Id,
                m.Content,
                m.SenderUserId,
                senderName = m.SenderUser?.FullName,
                m.IsRead,
                createdAt = m.CreatedAt,
                isMine = m.SenderUserId == UserId
            });

            return Ok(ApiResponse<object>.Ok(result));
        }

        [HttpPost("send")]
        public async Task<IActionResult> Send([FromBody] SendMessageRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Content))
                return BadRequest(ApiResponse.Fail("Mesaj içeriği boş olamaz."));

            var success = await _messageService.SendMessageAsync(
                request.ApplicationId, UserId, request.Content);

            if (!success)
                return BadRequest(ApiResponse.Fail("Mesaj gönderilemedi."));

            return Ok(ApiResponse.Ok("Mesaj gönderildi."));
        }

        [HttpGet("unread-count")]
        public async Task<IActionResult> UnreadCount()
        {
            var count = await _messageService.GetUnreadCountAsync(UserId);
            return Ok(ApiResponse<object>.Ok(new { count }));
        }
    }

    public class SendMessageRequest
    {
        public int ApplicationId { get; set; }
        public string Content { get; set; } = string.Empty;
    }
}

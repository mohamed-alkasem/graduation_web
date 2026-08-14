using System.Security.Claims;
using Graduation_Project.DTOs.Api;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Graduation_Project.Controllers.Api
{
    [ApiController]
    [Route("api/notifications")]
    [Authorize(AuthenticationSchemes = "Bearer")]
    public class NotificationsApiController : ControllerBase
    {
        private readonly INotificationService _notificationService;

        public NotificationsApiController(INotificationService notificationService)
        {
            _notificationService = notificationService;
        }

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var items = await _notificationService.GetUserNotificationsAsync(UserId);

            var result = items.Select(n => new
            {
                n.Id,
                n.Title,
                n.Message,
                type = n.Type.ToString(),
                n.IsRead,
                createdAt = n.CreatedAt
            });

            return Ok(ApiResponse<object>.Ok(result));
        }

        [HttpGet("unread-count")]
        public async Task<IActionResult> UnreadCount()
        {
            var items = await _notificationService.GetUserNotificationsAsync(UserId);
            var count = items.Count(n => !n.IsRead);
            return Ok(ApiResponse<object>.Ok(new { count }));
        }

        [HttpPost("{id}/read")]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            await _notificationService.MarkAsReadAsync(id);
            return Ok(ApiResponse.Ok("Okundu olarak işaretlendi."));
        }
    }
}

using System.Security.Claims;
using Graduation_Project.Services.Interfaces;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GraduationProject.Controllers
{
    [Authorize]
    public class MessagesController : Controller
    {
        private readonly IMessageService _messageService;
        private readonly IApplicationService _applicationService;

        public MessagesController(
            IMessageService messageService,
            IApplicationService applicationService)
        {
            _messageService = messageService;
            _applicationService = applicationService;
        }

        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null)
                return Unauthorized();

            var conversations = await _messageService.GetUserConversationsAsync(userId);
            return View(conversations);
        }

        public async Task<IActionResult> Conversation(int applicationId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null)
                return Unauthorized();

            var canAccess = await _messageService.CanAccessConversationAsync(applicationId, userId);
            if (!canAccess)
                return Forbid();

            await _messageService.MarkConversationAsReadAsync(applicationId, userId);

            var messages = await _messageService.GetConversationMessagesAsync(applicationId, userId);
            var application = await _applicationService.GetByIdWithDetailsAsync(applicationId);

            ViewBag.ApplicationId = applicationId;
            ViewBag.IsBlindApplication = application?.IsBlindApplication ?? false;
            ViewBag.IsIdentityRevealed = application?.IsIdentityRevealed ?? false;
            ViewBag.IsStudentOwner = application?.StudentProfile?.UserId == userId;

            return View(messages);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Send(int applicationId, string content)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null)
                return Unauthorized();

            var success = await _messageService.SendMessageAsync(applicationId, userId, content);

            if (!success)
                TempData["ErrorMessage"] = "Mesaj gönderilemedi.";
            else
                TempData["SuccessMessage"] = "Mesaj gönderildi.";

            return RedirectToAction(nameof(Conversation), new { applicationId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RevealIdentity(int applicationId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null)
                return Unauthorized();

            await _applicationService.RevealIdentityAsync(applicationId, userId);

            TempData["SuccessMessage"] = "Bilgileriniz görünür hale getirildi.";
            return RedirectToAction(nameof(Conversation), new { applicationId });
        }
    }
}
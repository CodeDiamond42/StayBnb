using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StayBnb.Data;
using StayBnb.Models;
using StayBnb.Services;
using StayBnb.ViewModels;

namespace StayBnb.Controllers
{
    // Database-backed inbox for every role (no SignalR, pages refresh to show new messages)
    [Authorize]
    public class MessagesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly NotificationService _notifications;
        private readonly ActivityLogService _activityLog;

        public MessagesController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            NotificationService notifications,
            ActivityLogService activityLog)
        {
            _context = context;
            _userManager = userManager;
            _notifications = notifications;
            _activityLog = activityLog;
        }

        private string CurrentUserId => _userManager.GetUserId(User)!;

        // Inbox: one row per conversation, newest first
        public async Task<IActionResult> Index()
        {
            var userId = CurrentUserId;

            var messages = await _context.Messages
                .Include(m => m.Sender)
                .Include(m => m.Receiver)
                .Where(m => m.SenderId == userId || m.ReceiverId == userId)
                .OrderByDescending(m => m.Timestamp)
                .ToListAsync();

            var model = new InboxViewModel
            {
                Conversations = messages
                    .GroupBy(m => m.SenderId == userId ? m.ReceiverId : m.SenderId)
                    .Select(g =>
                    {
                        var last = g.First();
                        return new ConversationSummary
                        {
                            OtherUser = last.SenderId == userId ? last.Receiver! : last.Sender!,
                            LastMessage = last,
                            UnreadCount = g.Count(m => m.ReceiverId == userId && !m.IsRead)
                        };
                    })
                    .OrderByDescending(c => c.LastMessage.Timestamp)
                    .ToList()
            };

            return View("Inbox", model);
        }

        // One conversation (id = the other user's id). Opening it marks their messages as read.
        public async Task<IActionResult> Conversation(string id)
        {
            var userId = CurrentUserId;

            if (string.IsNullOrEmpty(id) || id == userId)
            {
                return RedirectToAction(nameof(Index));
            }

            var otherUser = await _userManager.FindByIdAsync(id);
            if (otherUser == null)
            {
                return NotFound();
            }

            var messages = await _context.Messages
                .Where(m => (m.SenderId == userId && m.ReceiverId == id) ||
                            (m.SenderId == id && m.ReceiverId == userId))
                .OrderBy(m => m.Timestamp)
                .ToListAsync();

            // Mark everything they sent me as read
            var unread = messages.Where(m => m.ReceiverId == userId && !m.IsRead).ToList();
            if (unread.Count > 0)
            {
                foreach (var message in unread)
                {
                    message.IsRead = true;
                }
                await _context.SaveChangesAsync();
            }

            var model = new ConversationViewModel
            {
                OtherUser = otherUser,
                CurrentUserId = userId,
                Messages = messages
            };

            return View(model);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Send(string receiverId, string newMessage)
        {
            var userId = CurrentUserId;

            if (string.IsNullOrWhiteSpace(newMessage))
            {
                TempData["Error"] = "Please type a message.";
                return RedirectToAction(nameof(Conversation), new { id = receiverId });
            }

            if (receiverId == userId)
            {
                return RedirectToAction(nameof(Index));
            }

            var receiver = await _userManager.FindByIdAsync(receiverId);
            if (receiver == null)
            {
                return NotFound();
            }

            var content = newMessage.Trim();
            if (content.Length > 2000)
            {
                content = content[..2000];
            }

            _context.Messages.Add(new Message
            {
                SenderId = userId,
                ReceiverId = receiverId,
                Content = content,
                Timestamp = DateTime.UtcNow,
                IsRead = false
            });

            await _context.SaveChangesAsync();

            var sender = await _userManager.GetUserAsync(User);

            await _notifications.CreateAsync(receiverId, "New Message",
                $"{sender?.FullName ?? "Someone"} sent you a message.",
                NotificationType.NewMessage, $"/Messages/Conversation/{userId}");

            await _activityLog.LogAsync(userId, "MessageSent", ActivityType.Message, $"To {receiver.Email}");

            return RedirectToAction(nameof(Conversation), new { id = receiverId });
        }
    }
}
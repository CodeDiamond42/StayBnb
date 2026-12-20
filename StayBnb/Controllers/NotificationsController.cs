using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StayBnb.Models;
using StayBnb.Services;
using StayBnb.ViewModels;

namespace StayBnb.Controllers
{
    // Notification center behind the bell icon (works for every role)
    [Authorize]
    public class NotificationsController : Controller
    {
        private readonly NotificationService _notifications;
        private readonly UserManager<ApplicationUser> _userManager;

        public NotificationsController(NotificationService notifications, UserManager<ApplicationUser> userManager)
        {
            _notifications = notifications;
            _userManager = userManager;
        }

        private string CurrentUserId => _userManager.GetUserId(User)!;

        // /Notifications?selectedId=61&filter=unread
        public async Task<IActionResult> Index(int? selectedId, string filter = "all")
        {
            var userId = CurrentUserId;

            // Opening a notification marks it as read
            if (selectedId.HasValue)
            {
                await _notifications.MarkAsReadAsync(selectedId.Value, userId);
            }

            var all = await _notifications.GetForUserAsync(userId);
            var today = DateTime.UtcNow.Date;

            var filtered = filter switch
            {
                "unread" => all.Where(n => !n.IsRead).ToList(),
                "read" => all.Where(n => n.IsRead).ToList(),
                "today" => all.Where(n => n.CreatedAt.Date == today).ToList(),
                _ => all
            };

            var model = new NotificationCenterViewModel
            {
                Notifications = filtered,
                Selected = selectedId.HasValue
                    ? all.FirstOrDefault(n => n.Id == selectedId.Value)
                    : filtered.FirstOrDefault(),
                Filter = filter,
                AllCount = all.Count,
                UnreadCount = all.Count(n => !n.IsRead),
                ReadCount = all.Count(n => n.IsRead),
                TodayCount = all.Count(n => n.CreatedAt.Date == today)
            };

            return View(model);
        }

        // "Take Action": mark as read, then go to the page the notification is about
        public async Task<IActionResult> Open(int id)
        {
            var notification = await _notifications.GetAsync(id, CurrentUserId);
            if (notification == null)
            {
                return NotFound();
            }

            await _notifications.MarkAsReadAsync(id, CurrentUserId);

            if (!string.IsNullOrEmpty(notification.Link) && Url.IsLocalUrl(notification.Link))
            {
                return Redirect(notification.Link);
            }

            return RedirectToAction(nameof(Index), new { selectedId = id });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAsRead(int id, string filter = "all")
        {
            await _notifications.MarkAsReadAsync(id, CurrentUserId);
            return RedirectToAction(nameof(Index), new { selectedId = id, filter });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllAsRead()
        {
            await _notifications.MarkAllAsReadAsync(CurrentUserId);
            TempData["Success"] = "All notifications marked as read.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, string filter = "all")
        {
            await _notifications.DeleteAsync(id, CurrentUserId);
            return RedirectToAction(nameof(Index), new { filter });
        }
    }
}
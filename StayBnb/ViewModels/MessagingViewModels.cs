using System.ComponentModel.DataAnnotations;
using StayBnb.Models;

namespace StayBnb.ViewModels
{
    // Inbox: one row per person the user has talked to
    public class InboxViewModel
    {
        public List<ConversationSummary> Conversations { get; set; } = new();
        public int TotalUnread => Conversations.Sum(c => c.UnreadCount);
    }

    public class ConversationSummary
    {
        public ApplicationUser OtherUser { get; set; } = null!;
        public Message LastMessage { get; set; } = null!;
        public int UnreadCount { get; set; }
    }

    // A single conversation thread plus the reply box
    public class ConversationViewModel
    {
        public ApplicationUser OtherUser { get; set; } = null!;
        public string CurrentUserId { get; set; } = string.Empty;
        public List<Message> Messages { get; set; } = new();

        [Required, StringLength(2000)]
        [Display(Name = "Message")]
        public string NewMessage { get; set; } = string.Empty;
    }

    // Notification center (list on the left, selected notification on the right)
    public class NotificationCenterViewModel
    {
        public List<Notification> Notifications { get; set; } = new();
        public Notification? Selected { get; set; }

        // "all", "unread", "read" or "today"
        public string Filter { get; set; } = "all";

        public int AllCount { get; set; }
        public int UnreadCount { get; set; }
        public int ReadCount { get; set; }
        public int TodayCount { get; set; }
    }
}
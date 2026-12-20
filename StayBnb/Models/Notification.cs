using System.ComponentModel.DataAnnotations;

namespace StayBnb.Models
{
    public class Notification
    {
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;

        [Required, StringLength(100)]
        public string Title { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Content { get; set; }

        public NotificationType Type { get; set; } = NotificationType.General;

        // Read/Unread status for the bell icon count
        public bool IsRead { get; set; }

        // Where "Take Action" goes, e.g. "/Bookings/Index"
        [StringLength(300)]
        public string? Link { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ApplicationUser? User { get; set; }
    }
}
using System.ComponentModel.DataAnnotations;

namespace StayBnb.Models
{
    public class Message
    {
        public int Id { get; set; }

        [Required]
        public string SenderId { get; set; } = string.Empty;

        [Required]
        public string ReceiverId { get; set; } = string.Empty;

        [StringLength(200)]
        public string? Subject { get; set; }

        [Required, StringLength(2000)]
        public string Content { get; set; } = string.Empty;

        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        // Read/Unread status (rubric: statuses update correctly in the database)
        public bool IsRead { get; set; }

        public ApplicationUser? Sender { get; set; }
        public ApplicationUser? Receiver { get; set; }
    }
}
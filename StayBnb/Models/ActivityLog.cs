using System.ComponentModel.DataAnnotations;

namespace StayBnb.Models
{
    public class ActivityLog
    {
        public int Id { get; set; }

        // Nullable so failed logins for unknown emails can still be logged
        public string? UserId { get; set; }

        // e.g. "UserLoggedIn", "RoleChanged", "BookingApproved", "HostApplicationSubmitted"
        [Required, StringLength(100)]
        public string Action { get; set; } = string.Empty;

        public ActivityType ActivityType { get; set; }

        [StringLength(500)]
        public string? Details { get; set; }

        [StringLength(50)]
        public string? IpAddress { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ApplicationUser? User { get; set; }
    }
}
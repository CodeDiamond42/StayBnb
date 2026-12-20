using System.ComponentModel.DataAnnotations;

namespace StayBnb.Models
{
    public class GuestDocument
    {
        public int Id { get; set; }

        public int GuestCheckInId { get; set; }

        // e.g. "ID" or "Passport"
        [Required, StringLength(100)]
        public string DocumentType { get; set; } = string.Empty;

        // Stored file name inside App_Data/guest-documents (not publicly reachable)
        [Required, StringLength(200)]
        public string FileName { get; set; } = string.Empty;

        // The name the guest uploaded, shown to the host
        [StringLength(200)]
        public string? OriginalFileName { get; set; }

        public DocumentStatus Status { get; set; } = DocumentStatus.Pending;

        public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

        public DateTime? VerifiedAt { get; set; }

        [StringLength(500)]
        public string? RejectionReason { get; set; }

        public GuestCheckIn? GuestCheckIn { get; set; }
    }
}
using System.ComponentModel.DataAnnotations;

namespace StayBnb.Models
{
    public class HostApplication
    {
        public int Id { get; set; }

        [Required]
        public string ApplicationUserId { get; set; } = string.Empty;

        // The property submitted with this application (must have at least one PropertyImage)
        public int PropertyId { get; set; }

        public ApplicationStatus Status { get; set; } = ApplicationStatus.Pending;

        public DateTime AppliedAt { get; set; } = DateTime.UtcNow;

        // False = first application (Guest -> Host). True = an existing Host listing another property.
        public bool IsAdditionalProperty { get; set; }

        // Admin who reviewed it
        public string? ReviewedById { get; set; }

        public DateTime? ReviewedAt { get; set; }

        [StringLength(500)]
        public string? RejectionReason { get; set; }

        // Navigation
        public ApplicationUser? ApplicationUser { get; set; }
        public ApplicationUser? ReviewedBy { get; set; }
        public HostProperty? Property { get; set; }
    }
}
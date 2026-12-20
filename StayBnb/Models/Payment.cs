using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StayBnb.Models
{
    public class Payment
    {
        public int Id { get; set; }

        // One-to-One with Booking (unique index configured in ApplicationDbContext)
        public int BookingId { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

        // Simulated payment reference, e.g. "STB-20261019-0001"
        [StringLength(50)]
        public string? Reference { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? PaidAt { get; set; }

        public Booking? Booking { get; set; }
    }
}
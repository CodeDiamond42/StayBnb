namespace StayBnb.Models
{
    // A guest's progress through a property's CheckInProcess for one booking.
    public class GuestCheckIn
    {
        public int Id { get; set; }

        // One-to-One with Booking (unique index configured in ApplicationDbContext)
        public int BookingId { get; set; }

        public int CheckInProcessId { get; set; }

        public CheckInStatus Status { get; set; } = CheckInStatus.NotStarted;

        // Index of the step the guest is currently on (1-based)
        public int CurrentStep { get; set; } = 1;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? SubmittedAt { get; set; }

        public DateTime? CompletedAt { get; set; }

        public Booking? Booking { get; set; }
        public CheckInProcess? CheckInProcess { get; set; }

        // One-to-Many: GuestCheckIn -> GuestDocument
        public ICollection<GuestDocument> Documents { get; set; } = new List<GuestDocument>();
    }
}
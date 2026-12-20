using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StayBnb.Models
{
    public class Booking
    {
        // Service fee as a percentage of the accommodation cost (12%, matching R3 100 -> R372 in the brief)
        public const decimal ServiceFeeRate = 0.12m;

        public int Id { get; set; }

        public int PropertyId { get; set; }

        [Required]
        public string GuestId { get; set; } = string.Empty;

        [DataType(DataType.Date)]
        public DateTime CheckInDate { get; set; }

        [DataType(DataType.Date)]
        public DateTime CheckOutDate { get; set; }

        [Range(1, 50)]
        public int NumberOfGuests { get; set; } = 1;

        // Price per night is stored on the booking so later price changes don't alter past bookings
        [Column(TypeName = "decimal(18,2)")]
        public decimal PricePerNight { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal CleaningFee { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal ServiceFee { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalPrice { get; set; }

        public BookingStatus Status { get; set; } = BookingStatus.Pending;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation
        public HostProperty? Property { get; set; }
        public ApplicationUser? Guest { get; set; }

        // One-to-One: Booking -> Payment
        public Payment? Payment { get; set; }

        // One-to-One: Booking -> GuestCheckIn
        public GuestCheckIn? GuestCheckIn { get; set; }

        [NotMapped]
        public int Nights => (CheckOutDate.Date - CheckInDate.Date).Days;

        // Pricing (TotalPrice = (PricePerNight x Nights) + CleaningFee + ServiceFee) 

        public static int CalculateNights(DateTime checkIn, DateTime checkOut) =>
            (checkOut.Date - checkIn.Date).Days;

        public static decimal CalculateServiceFee(decimal pricePerNight, int nights) =>
            Math.Round(pricePerNight * nights * ServiceFeeRate, 2);

        public static decimal CalculateTotal(decimal pricePerNight, int nights, decimal cleaningFee, decimal serviceFee) =>
            (pricePerNight * nights) + cleaningFee + serviceFee;

        /// <summary>Fills PricePerNight, CleaningFee, ServiceFee and TotalPrice from the property.</summary>
        public void ApplyPricing(HostProperty property)
        {
            var nights = CalculateNights(CheckInDate, CheckOutDate);
            PricePerNight = property.PricePerNight;
            CleaningFee = property.CleaningFee;
            ServiceFee = CalculateServiceFee(property.PricePerNight, nights);
            TotalPrice = CalculateTotal(PricePerNight, nights, CleaningFee, ServiceFee);
        }
    }
}
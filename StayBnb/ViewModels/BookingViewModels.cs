using System.ComponentModel.DataAnnotations;
using StayBnb.Models;

namespace StayBnb.ViewModels
{
    // What the guest picks in the booking widget
    public class BookingRequestViewModel
    {
        public int PropertyId { get; set; }

        [Required, DataType(DataType.Date)]
        [Display(Name = "Check-in")]
        public DateTime CheckInDate { get; set; } = DateTime.Today.AddDays(1);

        [Required, DataType(DataType.Date)]
        [Display(Name = "Checkout")]
        public DateTime CheckOutDate { get; set; } = DateTime.Today.AddDays(2);

        [Range(1, 50)]
        [Display(Name = "Guests")]
        public int NumberOfGuests { get; set; } = 1;
    }

    // "Confirm and request" page: shows the price breakdown before the booking is created
    public class BookingSummaryViewModel
    {
        public HostProperty Property { get; set; } = null!;
        public BookingRequestViewModel Request { get; set; } = new();

        public int Nights { get; set; }
        public decimal Subtotal { get; set; }
        public decimal CleaningFee { get; set; }
        public decimal ServiceFee { get; set; }
        public decimal TotalPrice { get; set; }
    }

    // Simulated card payment (card details are validated but never stored)
    public class PaymentViewModel
    {
        public int BookingId { get; set; }
        public Booking? Booking { get; set; }

        [Required]
        [Display(Name = "Name on card")]
        public string CardholderName { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^\d{16}$", ErrorMessage = "Enter the 16-digit card number without spaces.")]
        [Display(Name = "Card number")]
        public string CardNumber { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^(0[1-9]|1[0-2])\/\d{2}$", ErrorMessage = "Use the format MM/YY.")]
        [Display(Name = "Expiry (MM/YY)")]
        public string Expiry { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^\d{3}$", ErrorMessage = "Enter the 3-digit CVV.")]
        public string Cvv { get; set; } = string.Empty;
    }

    // Guest check-in: one step of the host's CheckInProcess at a time
    public class CheckInViewModel
    {
        public int BookingId { get; set; }
        public Booking? Booking { get; set; }
        public GuestCheckIn? GuestCheckIn { get; set; }

        public List<CheckInStep> Steps { get; set; } = new();
        public int CurrentStep { get; set; } = 1;

        public CheckInStep? Step => Steps.FirstOrDefault(s => s.Order == CurrentStep)
                                    ?? Steps.ElementAtOrDefault(CurrentStep - 1);

        public bool IsLastStep => CurrentStep >= Steps.Count;

        // Posted values
        public IFormFile? Document { get; set; }

        [Display(Name = "Document type")]
        public string? DocumentType { get; set; }

        [Display(Name = "I have read and accept these instructions")]
        public bool Accepted { get; set; }

        // "next" or "back"
        public string Direction { get; set; } = "next";
    }
}
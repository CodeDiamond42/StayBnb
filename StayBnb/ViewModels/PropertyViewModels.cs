using System.ComponentModel.DataAnnotations;
using StayBnb.Models;

namespace StayBnb.ViewModels
{
    // The gallery page with its city / type / guests filters
    public class PropertySearchViewModel
    {
        public string? City { get; set; }
        public PropertyType? PropertyType { get; set; }
        public int? Guests { get; set; }

        public List<HostProperty> Properties { get; set; } = new();
        public List<string> Cities { get; set; } = new();

        // Property ids the current guest has saved (filled heart icon)
        public HashSet<int> WishlistIds { get; set; } = new();
    }

    // The single property page with the booking widget
    public class PropertyDetailsViewModel
    {
        public HostProperty Property { get; set; } = null!;
        public BookingRequestViewModel BookingRequest { get; set; } = new();

        public bool IsInWishlist { get; set; }

        // True only for signed-in Guests (Hosts and Admins can't book)
        public bool CanBook { get; set; }

        public decimal ServiceFeeRate => Booking.ServiceFeeRate;
    }

    // One form used for "Become a Host", "Add New Property" and "Edit Property"
    public class PropertyFormViewModel
    {
        public int? Id { get; set; }

        [Required, StringLength(100)]
        public string Title { get; set; } = string.Empty;

        [Required]
        public string Description { get; set; } = string.Empty;

        [Range(1, 1_000_000, ErrorMessage = "Enter a price per night greater than 0.")]
        [Display(Name = "Price per night (R)")]
        public decimal PricePerNight { get; set; }

        [Range(0, 100_000)]
        [Display(Name = "Cleaning fee (R)")]
        public decimal CleaningFee { get; set; }

        [Required, StringLength(250)]
        public string Address { get; set; } = string.Empty;

        [Required, StringLength(100)]
        public string City { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Province { get; set; }

        [Display(Name = "Property type")]
        public PropertyType PropertyType { get; set; } = PropertyType.Apartment;

        [Range(1, 50)]
        [Display(Name = "Maximum guests")]
        public int MaxGuests { get; set; } = 2;

        [Range(0, 50)]
        public int Bedrooms { get; set; } = 1;

        [Range(0, 100)]
        public int Beds { get; set; } = 1;

        [Range(0, 50)]
        public int Bathrooms { get; set; } = 1;

        // New uploads (at least one is required when applying)
        public List<IFormFile>? Images { get; set; }

        public List<int> SelectedAmenityIds { get; set; } = new();

        // Edit only: images already saved, and the ones the host ticked to remove
        public List<PropertyImage> ExistingImages { get; set; } = new();
        public List<int> RemoveImageIds { get; set; } = new();

        // For the amenity checkboxes
        public List<Amenity> AllAmenities { get; set; } = new();

        public bool IsEdit => Id.HasValue;

        public HostProperty ToEntity()
        {
            var property = new HostProperty();
            ApplyTo(property);
            return property;
        }

        public void ApplyTo(HostProperty property)
        {
            property.Title = Title.Trim();
            property.Description = Description.Trim();
            property.PricePerNight = PricePerNight;
            property.CleaningFee = CleaningFee;
            property.Address = Address.Trim();
            property.City = City.Trim();
            property.Province = Province?.Trim() ?? string.Empty;
            property.PropertyType = PropertyType;
            property.MaxGuests = MaxGuests;
            property.Bedrooms = Bedrooms;
            property.Beds = Beds;
            property.Bathrooms = Bathrooms;
        }

        public static PropertyFormViewModel FromEntity(HostProperty property) => new()
        {
            Id = property.Id,
            Title = property.Title,
            Description = property.Description,
            PricePerNight = property.PricePerNight,
            CleaningFee = property.CleaningFee,
            Address = property.Address,
            City = property.City,
            Province = property.Province,
            PropertyType = property.PropertyType,
            MaxGuests = property.MaxGuests,
            Bedrooms = property.Bedrooms,
            Beds = property.Beds,
            Bathrooms = property.Bathrooms,
            ExistingImages = property.Images.ToList(),
            SelectedAmenityIds = property.PropertyAmenities.Select(pa => pa.AmenityId).ToList()
        };
    }

    // "Host Application Status" page for guests
    public class HostApplicationStatusViewModel
    {
        public List<HostApplication> Applications { get; set; } = new();
        public bool HasPending => Applications.Any(a => a.Status == ApplicationStatus.Pending);
    }

    // Host: configure the check-in rules for one property
    public class CheckInProcessFormViewModel
    {
        public int PropertyId { get; set; }
        public string PropertyTitle { get; set; } = string.Empty;

        [Required, StringLength(200)]
        public string Title { get; set; } = "Guest Check-In";

        public List<CheckInStep> Steps { get; set; } = new();
    }
}
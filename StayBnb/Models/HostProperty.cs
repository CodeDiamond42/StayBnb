using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StayBnb.Models
{
    public class HostProperty
    {
        public int Id { get; set; }

        [Required, StringLength(100)]
        public string Title { get; set; } = string.Empty;

        [Required]
        public string Description { get; set; } = string.Empty;

        [Column(TypeName = "decimal(18,2)")]
        [Range(1, 1_000_000)]
        public decimal PricePerNight { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        [Range(0, 100_000)]
        public decimal CleaningFee { get; set; }

        [Required]
        public string HostId { get; set; } = string.Empty;

        [Required, StringLength(250)]
        public string Address { get; set; } = string.Empty;

        // Needed for "filter by city" on the gallery
        [Required, StringLength(100)]
        public string City { get; set; } = string.Empty;

        [StringLength(100)]
        public string Province { get; set; } = string.Empty;

        [StringLength(100)]
        public string Country { get; set; } = "South Africa";

        // Needed for "filter by property type"
        public PropertyType PropertyType { get; set; }

        [Range(1, 50)]
        public int MaxGuests { get; set; } = 1;

        [Range(0, 50)]
        public int Bedrooms { get; set; }

        [Range(0, 100)]
        public int Beds { get; set; }

        [Range(0, 50)]
        public int Bathrooms { get; set; }

        // Stays false until an Admin approves the HostApplication; the host can toggle it afterwards
        public bool IsActive { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation
        public ApplicationUser? Host { get; set; }

        // One-to-Many: HostProperty -> PropertyImage
        public ICollection<PropertyImage> Images { get; set; } = new List<PropertyImage>();

        // Many-to-Many: HostProperty <-> Amenity (through PropertyAmenity)
        public ICollection<PropertyAmenity> PropertyAmenities { get; set; } = new List<PropertyAmenity>();

        // One-to-Many: HostProperty -> Booking
        public ICollection<Booking> Bookings { get; set; } = new List<Booking>();

        // One-to-Many: HostProperty -> Review
        public ICollection<Review> Reviews { get; set; } = new List<Review>();

        // One-to-One: HostProperty -> CheckInProcess
        public CheckInProcess? CheckInProcess { get; set; }

        public ICollection<HostApplication> HostApplications { get; set; } = new List<HostApplication>();

        [NotMapped]
        public string? CoverImageUrl =>
            Images.FirstOrDefault(i => i.IsCover)?.ImageUrl ?? Images.FirstOrDefault()?.ImageUrl;

        [NotMapped]
        public double AverageRating => Reviews.Count == 0 ? 0 : Math.Round(Reviews.Average(r => r.Rating), 1);
    }
}
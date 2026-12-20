using System.ComponentModel.DataAnnotations;

namespace StayBnb.Models
{
    public class Amenity
    {
        public int Id { get; set; }

        [Required, StringLength(50)]
        public string Name { get; set; } = string.Empty;

        // Bootstrap Icons class, e.g. "bi-wifi"
        [StringLength(50)]
        public string IconClass { get; set; } = string.Empty;

        public ICollection<PropertyAmenity> PropertyAmenities { get; set; } = new List<PropertyAmenity>();
    }
}
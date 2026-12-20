namespace StayBnb.Models
{
    // Join table for the Many-to-Many HostProperty <-> Amenity relationship.
    // Composite key (PropertyId, AmenityId) is configured in ApplicationDbContext.
    public class PropertyAmenity
    {
        public int PropertyId { get; set; }
        public HostProperty? Property { get; set; }

        public int AmenityId { get; set; }
        public Amenity? Amenity { get; set; }
    }
}
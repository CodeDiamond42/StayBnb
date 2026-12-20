using System.ComponentModel.DataAnnotations;

namespace StayBnb.Models
{
    public class PropertyImage
    {
        public int Id { get; set; }

        public int PropertyId { get; set; }

        [Required, StringLength(300)]
        public string ImageUrl { get; set; } = string.Empty;

        // The image shown on the gallery card
        public bool IsCover { get; set; }

        public HostProperty? Property { get; set; }
    }
}
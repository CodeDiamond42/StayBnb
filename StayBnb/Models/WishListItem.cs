using System.ComponentModel.DataAnnotations;

namespace StayBnb.Models
{
    public class WishlistItem
    {
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;

        public int PropertyId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ApplicationUser? User { get; set; }
        public HostProperty? Property { get; set; }
    }
}
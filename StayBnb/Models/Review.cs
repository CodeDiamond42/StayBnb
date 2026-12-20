using System.ComponentModel.DataAnnotations;

namespace StayBnb.Models
{
    public class Review
    {
        public int Id { get; set; }

        public int PropertyId { get; set; }

        [Required]
        public string ReviewerId { get; set; } = string.Empty;

        [Range(1, 5)]
        public int Rating { get; set; }

        [StringLength(1000)]
        public string? Comment { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public HostProperty? Property { get; set; }
        public ApplicationUser? Reviewer { get; set; }
    }
}
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;

namespace StayBnb.Models
{
    // The host-defined check-in rules for ONE property (One-to-One with HostProperty).
    public class CheckInProcess
    {
        public int Id { get; set; }

        public int PropertyId { get; set; }

        [Required, StringLength(200)]
        public string Title { get; set; } = "Guest Check-In";

        // Serialized List<CheckInStep>
        public string StepsJson { get; set; } = "[]";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        public HostProperty? Property { get; set; }

        public ICollection<GuestCheckIn> GuestCheckIns { get; set; } = new List<GuestCheckIn>();

        // Helpers for working with StepsJson 

        public List<CheckInStep> GetSteps() =>
            string.IsNullOrWhiteSpace(StepsJson)
                ? new List<CheckInStep>()
                : JsonSerializer.Deserialize<List<CheckInStep>>(StepsJson) ?? new List<CheckInStep>();

        public void SetSteps(IEnumerable<CheckInStep> steps)
        {
            StepsJson = JsonSerializer.Serialize(steps.OrderBy(s => s.Order).ToList());
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>Default steps used when a host hasn't configured their own yet.</summary>
        public static List<CheckInStep> DefaultSteps() => new()
        {
            new CheckInStep { Order = 1, Title = "Confirm your details", Instructions = "Check that your name and contact number are correct." },
            new CheckInStep { Order = 2, Title = "Upload ID or Passport", Instructions = "Upload a clear photo of your ID or passport.", RequiresDocument = true, DocumentType = "ID or Passport" },
            new CheckInStep { Order = 3, Title = "Accept house rules", Instructions = "No smoking, no parties, quiet hours from 22:00." }
        };
    }

    // Not a database table: one step inside StepsJson
    [NotMapped]
    public class CheckInStep
    {
        public int Order { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Instructions { get; set; } = string.Empty;
        public bool RequiresDocument { get; set; }
        public string? DocumentType { get; set; }
    }
}
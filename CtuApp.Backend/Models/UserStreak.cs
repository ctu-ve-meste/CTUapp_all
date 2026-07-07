using System.Reflection.Metadata;

namespace CtuApp.Backend.Models
{
    public class UserStreak
    {
        public int Id { get; set; }
        public string DeviceId { get; set; } = string.Empty;
        public int CurrentStreak { get; set;} = 0;
        public int CurrentFreezes { get; set; } = 1;
        public DateTime lastReadDay { get; set; } = DateTime.UtcNow;
    }
}

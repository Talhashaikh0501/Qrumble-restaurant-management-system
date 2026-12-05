using System.ComponentModel.DataAnnotations;

namespace RestaurantQR.Models
{
    public class PlatformPaymentSetting
    {
        public int Id { get; set; }

        [MaxLength(500)]
        public string? UpiQrImagePath { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
using System.ComponentModel.DataAnnotations;

namespace RestaurantQR.ViewModels
{
    public class EditKitchenUserViewModel
    {
        [Required]
        public string Id { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Full Name")]
        [MaxLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [DataType(DataType.Password)]
        [MinLength(6)]
        [Display(Name = "New Password")]
        public string? NewPassword { get; set; }
    }
}
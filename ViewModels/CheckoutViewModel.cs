using System.ComponentModel.DataAnnotations;

namespace RestaurantQR.ViewModels
{
    public class CheckoutViewModel
    {
        public CartViewModel Cart { get; set; } = new();

        [Required(ErrorMessage = "Please enter your name.")]
        [StringLength(80, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 80 characters.")]
        [Display(Name = "Your name")]
        public string CustomerName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your phone number.")]
        [StringLength(24, ErrorMessage = "Phone number is too long.")]
        [RegularExpression(@"^\+?[0-9\s\-()]{7,24}$", ErrorMessage = "Enter a valid phone number.")]
        [Display(Name = "Phone number")]
        public string CustomerPhone { get; set; } = string.Empty;

        [MaxLength(1000)]
        [Display(Name = "Order Notes")]
        public string? CustomerNote { get; set; }
    }
}

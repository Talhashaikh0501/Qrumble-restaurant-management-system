namespace RestaurantQR.ViewModels
{
    public class RestaurantRenewalViewModel
    {
        public int RestaurantId { get; set; }

        public string RestaurantName { get; set; } = string.Empty;

        public string? Email { get; set; }

        public string? Phone { get; set; }

        public bool IsRestaurantActive { get; set; }

        public string? PlanName { get; set; }

        public DateTime? EndDate { get; set; }

        public int? DaysRemaining { get; set; }

        public string SubscriptionStatus { get; set; } = "No subscription";

        public string? PaymentStatus { get; set; }
    }
}

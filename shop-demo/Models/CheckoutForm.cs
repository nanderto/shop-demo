using System.ComponentModel.DataAnnotations;

namespace ShopDemo.Models
{
    /// <summary>
    /// Checkout step 1 — who's buying and where the bill goes.
    /// </summary>
    public class ProfileForm
    {
        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(200)]
        public string Email { get; set; } = string.Empty;

        // 0 = "add a new address", otherwise the id of a saved address.
        [Display(Name = "Billing address")]
        public int BillingAddressId { get; set; }
        public Address NewBillingAddress { get; set; } = new();

        // Populated by the controller for the dropdown — never posted back.
        public List<Address> SavedAddresses { get; set; } = new();
    }

    /// <summary>
    /// Checkout step 2 — where it ships, and payment. Card details are
    /// validated but deliberately never stored — this is a demo, not a PCI
    /// environment.
    /// </summary>
    public class DeliveryForm
    {
        public const int SameAsBilling = -1;

        // -1 = same as billing, 0 = "add a new address", otherwise a saved address id.
        [Display(Name = "Delivery address")]
        public int DeliveryAddressId { get; set; } = SameAsBilling;
        public Address NewDeliveryAddress { get; set; } = new();

        [Required]
        [Display(Name = "Name on card")]
        [StringLength(100)]
        public string CardName { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Card number")]
        [RegularExpression(@"^\d{13,19}$", ErrorMessage = "Card number must be 13–19 digits.")]
        public string CardNumber { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Expiry (MM/YY)")]
        [RegularExpression(@"^(0[1-9]|1[0-2])\/\d{2}$", ErrorMessage = "Use MM/YY.")]
        public string CardExpiry { get; set; } = string.Empty;

        [Required]
        [Display(Name = "CVV")]
        [RegularExpression(@"^\d{3,4}$", ErrorMessage = "CVV is 3 or 4 digits.")]
        public string CardCvv { get; set; } = string.Empty;

        // Populated by the controller for the dropdown — never posted back.
        public List<Address> SavedAddresses { get; set; } = new();
    }
}

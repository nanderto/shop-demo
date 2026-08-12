using System.ComponentModel.DataAnnotations;

namespace ShopDemo.Models
{
    public class Customer
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(200)]
        public string Email { get; set; } = string.Empty;

        public ICollection<Address> Addresses { get; set; } = new List<Address>();

        public ICollection<Order> Orders { get; set; } = new List<Order>();
    }

    public enum AddressType
    {
        Delivery,
        Billing
    }

    /// <summary>
    /// Owned by Customer — no DbSet of its own; EF stores it in a
    /// CustomerAddresses table keyed to the customer.
    /// </summary>
    public class Address
    {
        public int Id { get; set; }

        public AddressType Type { get; set; }

        [Required]
        [StringLength(200)]
        public string Line1 { get; set; } = string.Empty;

        [StringLength(200)]
        public string? Line2 { get; set; }

        [Required]
        [StringLength(100)]
        public string City { get; set; } = string.Empty;

        [Required]
        [StringLength(20)]
        public string Postcode { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string Country { get; set; } = string.Empty;

        public override string ToString() =>
            string.Join(", ", new[] { Line1, Line2, City, Postcode, Country }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
    }
}

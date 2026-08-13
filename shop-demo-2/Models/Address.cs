namespace ShopDemo.Models
{
    /// <summary>
    /// A value object — no Id, not mapped to a table. It formats itself once
    /// (ToString) and orders store that snapshot as text.
    /// </summary>
    public class Address
    {
        public string Line1 { get; set; } = "";
        public string? Line2 { get; set; }
        public string City { get; set; } = "";
        public string Postcode { get; set; } = "";
        public string Country { get; set; } = "";

        public bool IsComplete =>
            !string.IsNullOrWhiteSpace(Line1) &&
            !string.IsNullOrWhiteSpace(City) &&
            !string.IsNullOrWhiteSpace(Postcode) &&
            !string.IsNullOrWhiteSpace(Country);

        public override string ToString() =>
            string.Join(", ", new[] { Line1, Line2, City, Postcode, Country }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    /// <summary>Everything the checkout form posts — the service's input.</summary>
    public class CheckoutDetails
    {
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";
        public Address DeliveryAddress { get; set; } = new();
        public Address BillingAddress { get; set; } = new();
    }
}

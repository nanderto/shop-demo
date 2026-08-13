namespace ShopDemo.Models
{
    public class Order
    {
        public int Id { get; set; }
        public DateTime OrderedAt { get; set; } = DateTime.UtcNow;

        public int CustomerId { get; set; }
        public Customer? Customer { get; set; }
        public string CustomerName { get; set; } = "";

        // Snapshots taken at checkout — editing an address (or a price) later
        // must not rewrite what a past order actually was.
        public string DeliveryAddress { get; set; } = "";
        public string BillingAddress { get; set; } = "";

        public List<OrderLine> Lines { get; set; } = new();

        public decimal Total => Lines.Sum(l => l.LineTotal);   // get-only: EF doesn't map it
    }

    public class OrderLine
    {
        public int Id { get; set; }
        public int OrderId { get; set; }

        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";   // snapshot
        public decimal UnitPrice { get; set; }          // snapshot — do NOT read live off Product.Price
        public int Quantity { get; set; }

        public decimal LineTotal => UnitPrice * Quantity;
    }
}

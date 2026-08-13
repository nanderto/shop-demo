using System.Text.Json.Serialization;

namespace ShopDemo.Models
{
    public class CartItem
    {
        public int ProductId { get; set; }
        public string Name { get; set; } = "";
        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; }

        [JsonIgnore]
        public decimal LineTotal => UnitPrice * Quantity;
    }

    /// <summary>
    /// Plain cart logic — no web, session, or database dependency, so it
    /// unit tests directly. Prices are snapshots taken when the item is added.
    /// </summary>
    public class Cart
    {
        public List<CartItem> Items { get; set; } = new();

        public void AddItem(int productId, string name, decimal unitPrice, int quantity = 1)
        {
            if (quantity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");
            }

            var existing = Items.FirstOrDefault(i => i.ProductId == productId);
            if (existing is null)
            {
                Items.Add(new CartItem
                {
                    ProductId = productId,
                    Name = name,
                    UnitPrice = unitPrice,
                    Quantity = quantity
                });
            }
            else
            {
                existing.Quantity += quantity;   // same product = bump the qty, don't duplicate
            }
        }

        public void RemoveItem(int productId) => Items.RemoveAll(i => i.ProductId == productId);

        public void Clear() => Items.Clear();

        [JsonIgnore]
        public int TotalQuantity => Items.Sum(i => i.Quantity);

        [JsonIgnore]
        public decimal Total => Items.Sum(i => i.LineTotal);
    }
}

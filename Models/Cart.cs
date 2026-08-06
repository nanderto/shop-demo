using System.Text.Json.Serialization;

namespace ShopDemo.Models
{
    public class CartItem
    {
        public int ProductId { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; }

        [JsonIgnore]
        public decimal LineTotal => UnitPrice * Quantity;
    }

    /// <summary>
    /// Plain shopping-cart logic with no dependency on HTTP, session, or EF —
    /// so it can be unit tested directly.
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
                existing.Quantity += quantity;
            }
        }

        /// <summary>Sets an item's quantity; a quantity of 0 (or less) removes it.</summary>
        public void SetQuantity(int productId, int quantity)
        {
            var item = Items.FirstOrDefault(i => i.ProductId == productId);
            if (item is null)
            {
                return;
            }

            if (quantity <= 0)
            {
                Items.Remove(item);
            }
            else
            {
                item.Quantity = quantity;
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

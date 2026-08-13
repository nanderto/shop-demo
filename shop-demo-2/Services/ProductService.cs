using ShopDemo.Data;
using ShopDemo.Models;

namespace ShopDemo.Services
{
    /// <summary>
    /// Business rules live here, not in pages or the repository — and because
    /// it only knows IProductRepository, it unit tests without a database.
    /// </summary>
    public class ProductService
    {
        private readonly IProductRepository _repository;

        public ProductService(IProductRepository repository)
        {
            _repository = repository;
        }

        public Task<List<Product>> GetCatalogueAsync() => _repository.GetAllAsync();

        public Task<Product?> GetProductAsync(int id) => _repository.GetByIdAsync(id);

        public async Task AddProductAsync(Product product)
        {
            if (string.IsNullOrWhiteSpace(product.Name))
            {
                throw new ArgumentException("Product name is required.", nameof(product));
            }

            if (product.Price <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(product), "Price must be greater than zero.");
            }

            await _repository.AddAsync(product);
        }

        public async Task PurchaseAsync(int productId, int quantity)
        {
            if (quantity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");
            }

            var product = await _repository.GetByIdAsync(productId)
                ?? throw new InvalidOperationException("Product not found.");

            // The business rule this layer exists for: never oversell.
            if (product.StockQty < quantity)
            {
                throw new InvalidOperationException(
                    $"Only {product.StockQty} of '{product.Name}' left.");
            }

            product.StockQty -= quantity;
            await _repository.UpdateAsync(product);
        }

        /// <summary>
        /// Places the whole cart as one order — all-or-nothing. Every line is
        /// checked before anything is written, so a shortage on the last line
        /// can't leave the first lines already sold.
        /// </summary>
        public async Task CheckoutAsync(Cart cart)
        {
            if (!cart.Items.Any())
            {
                throw new InvalidOperationException("The cart is empty.");
            }

            var lines = new List<(Product Product, int Quantity)>();
            foreach (var item in cart.Items)
            {
                var product = await _repository.GetByIdAsync(item.ProductId)
                    ?? throw new InvalidOperationException($"'{item.Name}' is no longer available.");

                if (product.StockQty < item.Quantity)
                {
                    throw new InvalidOperationException(
                        $"Only {product.StockQty} of '{product.Name}' left.");
                }

                lines.Add((product, item.Quantity));
            }

            // Every line checked — now it's safe to write.
            foreach (var (product, quantity) in lines)
            {
                product.StockQty -= quantity;
                await _repository.UpdateAsync(product);
            }
        }
    }
}

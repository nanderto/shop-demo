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

    }
}

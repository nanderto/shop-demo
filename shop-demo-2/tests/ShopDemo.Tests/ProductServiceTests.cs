using Moq;
using ShopDemo.Data;
using ShopDemo.Models;
using ShopDemo.Services;

namespace ShopDemo.Tests;

/// <summary>
/// Unit tests — the database is mocked out entirely; only the service's own
/// rules are under test, so these run with no EF, no SQLite, no I/O.
/// </summary>
public class ProductServiceTests
{
    private readonly Mock<IProductRepository> _repository = new();
    private readonly ProductService _service;

    public ProductServiceTests()
    {
        _service = new ProductService(_repository.Object);
    }

    [Fact]
    public async Task GetCatalogueAsync_ReturnsWhatTheRepositoryReturns()
    {
        var products = new List<Product> { new() { Name = "Wireless Mouse", Price = 24.99m } };
        _repository.Setup(r => r.GetAllAsync()).ReturnsAsync(products);

        var result = await _service.GetCatalogueAsync();

        Assert.Same(products, result);
    }

    [Fact]
    public async Task AddProductAsync_ValidProduct_IsSaved()
    {
        var product = new Product { Name = "Wireless Mouse", Price = 24.99m, StockQty = 120 };

        await _service.AddProductAsync(product);

        _repository.Verify(r => r.AddAsync(product), Times.Once);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddProductAsync_BlankName_ThrowsAndNeverHitsTheDatabase(string name)
    {
        var product = new Product { Name = name, Price = 24.99m };

        await Assert.ThrowsAsync<ArgumentException>(() => _service.AddProductAsync(product));

        _repository.Verify(r => r.AddAsync(It.IsAny<Product>()), Times.Never);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task AddProductAsync_NonPositivePrice_ThrowsAndNeverHitsTheDatabase(decimal price)
    {
        var product = new Product { Name = "Wireless Mouse", Price = price };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.AddProductAsync(product));

        _repository.Verify(r => r.AddAsync(It.IsAny<Product>()), Times.Never);
    }
}

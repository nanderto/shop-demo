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

    // ---- PurchaseAsync: the "never oversell" rule ----

    private Product StockedMouse(int stockQty) =>
        new() { Id = 1, Name = "Wireless Mouse", Price = 24.99m, StockQty = stockQty };

    [Fact]
    public async Task PurchaseAsync_EnoughStock_DecrementsAndSaves()
    {
        _repository.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(StockedMouse(5));

        await _service.PurchaseAsync(1, 3);

        _repository.Verify(r => r.UpdateAsync(It.Is<Product>(p => p.StockQty == 2)), Times.Once);
    }

    [Fact]
    public async Task PurchaseAsync_NotEnoughStock_ThrowsAndNeverWrites()
    {
        _repository.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(StockedMouse(5));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.PurchaseAsync(1, 6));

        Assert.Contains("Only 5", ex.Message);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
    }

    [Fact]
    public async Task PurchaseAsync_ExactlyTheRemainingStock_SellsOut()
    {
        _repository.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(StockedMouse(5));

        await _service.PurchaseAsync(1, 5);

        _repository.Verify(r => r.UpdateAsync(It.Is<Product>(p => p.StockQty == 0)), Times.Once);
    }

    [Fact]
    public async Task PurchaseAsync_UnknownProduct_Throws()
    {
        _repository.Setup(r => r.GetByIdAsync(999)).ReturnsAsync((Product?)null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.PurchaseAsync(999, 1));

        _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public async Task PurchaseAsync_NonPositiveQuantity_ThrowsAndNeverWrites(int quantity)
    {
        _repository.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(StockedMouse(5));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.PurchaseAsync(1, quantity));

        _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
    }
}

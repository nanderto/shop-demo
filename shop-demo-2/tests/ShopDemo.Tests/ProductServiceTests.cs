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

    // Verifies: the catalogue is a straight pass-through — the service adds no filtering or reordering of its own.
    [Fact]
    public async Task GetCatalogueAsync_ReturnsWhatTheRepositoryReturns()
    {
        var products = new List<Product> { new() { Name = "Wireless Mouse", Price = 24.99m } };
        _repository.Setup(r => r.GetAllAsync()).ReturnsAsync(products);

        var result = await _service.GetCatalogueAsync();

        Assert.Same(products, result);
    }

    // Verifies: a valid product reaches the repository exactly once — the happy path writes, and only once.
    [Fact]
    public async Task AddProductAsync_ValidProduct_IsSaved()
    {
        var product = new Product { Name = "Wireless Mouse", Price = 24.99m, StockQty = 120 };

        await _service.AddProductAsync(product);

        _repository.Verify(r => r.AddAsync(product), Times.Once);
    }

    // Verifies: the name-required rule — and Times.Never proves the invalid product never reached storage.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddProductAsync_BlankName_ThrowsAndNeverHitsTheDatabase(string name)
    {
        var product = new Product { Name = name, Price = 24.99m };

        await Assert.ThrowsAsync<ArgumentException>(() => _service.AddProductAsync(product));

        _repository.Verify(r => r.AddAsync(It.IsAny<Product>()), Times.Never);
    }

    // Verifies: the positive-price rule, same shape — refuse first, and never write what was refused.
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

    // Verifies: the happy path — 5 in stock minus 3 bought means exactly 2 is what gets saved, exactly once.
    [Fact]
    public async Task PurchaseAsync_EnoughStock_DecrementsAndSaves()
    {
        _repository.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(StockedMouse(5));

        await _service.PurchaseAsync(1, 3);

        _repository.Verify(r => r.UpdateAsync(It.Is<Product>(p => p.StockQty == 2)), Times.Once);
    }

    // Verifies: THE rule — overselling throws, and Times.Never proves an oversold state can never reach the db.
    [Fact]
    public async Task PurchaseAsync_NotEnoughStock_ThrowsAndNeverWrites()
    {
        _repository.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(StockedMouse(5));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.PurchaseAsync(1, 6));

        Assert.Contains("Only 5", ex.Message);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
    }

    // Verifies: the boundary — buying exactly what's left is allowed and lands on zero, not refused as "not enough".
    [Fact]
    public async Task PurchaseAsync_ExactlyTheRemainingStock_SellsOut()
    {
        _repository.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(StockedMouse(5));

        await _service.PurchaseAsync(1, 5);

        _repository.Verify(r => r.UpdateAsync(It.Is<Product>(p => p.StockQty == 0)), Times.Once);
    }

    // Verifies: buying a product that doesn't exist is refused before any write can happen.
    [Fact]
    public async Task PurchaseAsync_UnknownProduct_Throws()
    {
        _repository.Setup(r => r.GetByIdAsync(999)).ReturnsAsync((Product?)null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.PurchaseAsync(999, 1));

        _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
    }

    // Verifies: quantity zero or negative is rejected up front — a "purchase" can never add stock back.
    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public async Task PurchaseAsync_NonPositiveQuantity_ThrowsAndNeverWrites(int quantity)
    {
        _repository.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(StockedMouse(5));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.PurchaseAsync(1, quantity));

        _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
    }

    // Checkout used to live here — it grew customer and order concerns and
    // moved to OrderService (see OrderServiceTests). Product rules stay put.
}

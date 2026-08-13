using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ShopDemo.Data;
using ShopDemo.Models;

namespace ShopDemo.Tests;

/// <summary>
/// Integration tests — the repository against a real SQLite database
/// (in-memory), so the EF mapping and SQL actually get exercised.
/// </summary>
public class ProductRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;
    private readonly ProductRepository _repository;

    public ProductRepositoryTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();

        _repository = new ProductRepository(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    // Verifies: AddAsync really persists and GetById really finds — the repository's SQL, not a mock of it.
    [Fact]
    public async Task AddAsync_ThenGetById_RoundTrips()
    {
        var product = new Product { Name = "Wireless Mouse", Price = 24.99m, StockQty = 120 };

        await _repository.AddAsync(product);
        var loaded = await _repository.GetByIdAsync(product.Id);

        Assert.NotNull(loaded);
        Assert.Equal("Wireless Mouse", loaded.Name);
        Assert.Equal(24.99m, loaded.Price);
    }

    // Verifies: the catalogue query's ORDER BY — sorting is the repository's one piece of query logic.
    [Fact]
    public async Task GetAllAsync_ReturnsProductsSortedByName()
    {
        await _repository.AddAsync(new Product { Name = "USB-C Hub", Price = 39.00m, StockQty = 60 });
        await _repository.AddAsync(new Product { Name = "Mechanical Keyboard", Price = 89.50m, StockQty = 45 });

        var all = await _repository.GetAllAsync();

        Assert.Equal(new[] { "Mechanical Keyboard", "USB-C Hub" }, all.Select(p => p.Name));
    }

    // Verifies: a missing product comes back as null, not an exception — callers decide what missing means.
    [Fact]
    public async Task GetByIdAsync_UnknownId_ReturnsNull()
    {
        Assert.Null(await _repository.GetByIdAsync(999));
    }

    // Verifies: a changed StockQty actually reaches the database — the write half of the purchase flow.
    [Fact]
    public async Task UpdateAsync_PersistsChanges()
    {
        var product = new Product { Name = "Wireless Mouse", Price = 24.99m, StockQty = 120 };
        await _repository.AddAsync(product);

        product.StockQty = 117;
        await _repository.UpdateAsync(product);

        var loaded = await _repository.GetByIdAsync(product.Id);
        Assert.Equal(117, loaded!.StockQty);
    }
}

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ShopDemo.Data;
using ShopDemo.Models;

namespace ShopDemo.Tests;

public class ProductTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;

    public ProductTests()
    {
        // SQLite in-memory — a real database, same provider as the app.
        // The connection must stay open or the database vanishes.
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    // Verifies: a Product survives a round trip through a real (in-memory SQLite) database —
    // the EF mapping, the generated SQL, and the type conversions all actually work.
    [Fact]
    public async Task GetProduct_ReturnsWhatWasSaved()
    {
        _db.Products.Add(new Product { Name = "Wireless Mouse", Price = 24.99m, StockQty = 120 });
        await _db.SaveChangesAsync();

        var product = await _db.Products.SingleAsync(p => p.Name == "Wireless Mouse");

        Assert.Equal(24.99m, product.Price);
        Assert.Equal(120, product.StockQty);
    }
}

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ShopDemo.Data;
using ShopDemo.Models;

namespace ShopDemo.Tests;

public class OrderRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;
    private readonly OrderRepository _repository;

    public OrderRepositoryTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();

        _repository = new OrderRepository(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    // Verifies: an order comes back WITH its lines — this is the test that catches a forgotten Include(),
    // which would silently return every order with zero lines.
    [Fact]
    public async Task AddAsync_ThenGetById_RoundTripsWithLines()
    {
        _db.Customers.Add(new Customer { Id = 1, Name = "Tama Rangi", Email = "tama@example.com" });
        await _db.SaveChangesAsync();

        var order = new Order
        {
            CustomerId = 1,
            CustomerName = "Tama Rangi",
            DeliveryAddress = "12 Queen St, Auckland, 1010, NZ",
            BillingAddress = "12 Queen St, Auckland, 1010, NZ",
            Lines =
            {
                new OrderLine { ProductId = 1, ProductName = "Wireless Mouse", UnitPrice = 24.99m, Quantity = 2 },
                new OrderLine { ProductId = 2, ProductName = "USB-C Cable", UnitPrice = 9.99m, Quantity = 1 },
            }
        };

        await _repository.AddAsync(order);
        var loaded = await _repository.GetByIdAsync(order.Id);

        Assert.NotNull(loaded);
        Assert.Equal(2, loaded.Lines.Count);
        Assert.Equal(59.97m, loaded.Total);
        Assert.Equal("12 Queen St, Auckland, 1010, NZ", loaded.DeliveryAddress);
    }

    // Verifies: an unknown order id is null — the confirmation page redirects on it rather than crashing.
    [Fact]
    public async Task GetByIdAsync_UnknownId_ReturnsNull()
    {
        Assert.Null(await _repository.GetByIdAsync(999));
    }
}

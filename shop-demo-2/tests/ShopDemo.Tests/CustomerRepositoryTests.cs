using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ShopDemo.Data;
using ShopDemo.Models;

namespace ShopDemo.Tests;

public class CustomerRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;
    private readonly CustomerRepository _repository;

    public CustomerRepositoryTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();

        _repository = new CustomerRepository(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    // Verifies: the email lookup the find-or-create rule depends on actually finds the saved row.
    [Fact]
    public async Task AddAsync_ThenGetByEmail_RoundTrips()
    {
        await _repository.AddAsync(new Customer { Name = "Tama Rangi", Email = "tama@example.com" });

        var loaded = await _repository.GetByEmailAsync("tama@example.com");

        Assert.NotNull(loaded);
        Assert.Equal("Tama Rangi", loaded.Name);
    }

    // Verifies: an unknown email is null, not an error — that's the signal that triggers "create" in the service.
    [Fact]
    public async Task GetByEmailAsync_UnknownEmail_ReturnsNull()
    {
        Assert.Null(await _repository.GetByEmailAsync("nobody@example.com"));
    }
}

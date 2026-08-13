using Moq;
using ShopDemo.Data;
using ShopDemo.Models;
using ShopDemo.Services;

namespace ShopDemo.Tests;

/// <summary>
/// All three repositories mocked — checkout's rules proven with no database:
/// all-or-nothing stock, find-or-create customer, snapshot order lines.
/// </summary>
public class OrderServiceTests
{
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<ICustomerRepository> _customers = new();
    private readonly Mock<IOrderRepository> _orders = new();
    private readonly OrderService _service;

    public OrderServiceTests()
    {
        _service = new OrderService(_products.Object, _customers.Object, _orders.Object);
    }

    private static Cart CartWith(params (int id, string name, decimal price, int qty)[] items)
    {
        var cart = new Cart();
        foreach (var (id, name, price, qty) in items)
        {
            cart.AddItem(id, name, price, qty);
        }
        return cart;
    }

    private static CheckoutDetails ValidDetails() => new()
    {
        Name = "Tama Rangi",
        Email = "tama@example.com",
        DeliveryAddress = new Address { Line1 = "12 Queen St", City = "Auckland", Postcode = "1010", Country = "NZ" },
        BillingAddress = new Address { Line1 = "99 Victoria St", City = "Wellington", Postcode = "6011", Country = "NZ" }
    };

    private void StockProduct(int id, string name, decimal price, int stockQty) =>
        _products.Setup(r => r.GetByIdAsync(id))
            .ReturnsAsync(new Product { Id = id, Name = name, Price = price, StockQty = stockQty });

    // ---- the happy path ----

    // Verifies: the order that gets saved is a faithful snapshot — the cart's name and add-time price on each
    // line (not a live read), addresses formatted once via ToString, total derived from the lines.
    [Fact]
    public async Task Checkout_CreatesOrderWithSnapshotLinesAndAddresses()
    {
        StockProduct(1, "Wireless Mouse", 24.99m, 5);
        var cart = CartWith((1, "Wireless Mouse", 24.99m, 2));

        var order = await _service.CheckoutAsync(cart, ValidDetails());

        _orders.Verify(r => r.AddAsync(order), Times.Once);
        var line = Assert.Single(order.Lines);
        Assert.Equal("Wireless Mouse", line.ProductName);
        Assert.Equal(24.99m, line.UnitPrice);   // the cart's snapshot, not a live read
        Assert.Equal(49.98m, order.Total);
        Assert.Equal("12 Queen St, Auckland, 1010, NZ", order.DeliveryAddress);
        Assert.Equal("99 Victoria St, Wellington, 6011, NZ", order.BillingAddress);
    }

    // Verifies: every line's stock is decremented by its own quantity, each product written exactly once.
    [Fact]
    public async Task Checkout_DecrementsStockForEveryLine()
    {
        StockProduct(1, "Wireless Mouse", 24.99m, 5);
        StockProduct(2, "USB-C Cable", 9.99m, 10);
        var cart = CartWith((1, "Wireless Mouse", 24.99m, 3), (2, "USB-C Cable", 9.99m, 4));

        await _service.CheckoutAsync(cart, ValidDetails());

        _products.Verify(r => r.UpdateAsync(It.Is<Product>(p => p.Id == 1 && p.StockQty == 2)), Times.Once);
        _products.Verify(r => r.UpdateAsync(It.Is<Product>(p => p.Id == 2 && p.StockQty == 6)), Times.Once);
    }

    // ---- never oversell, all-or-nothing ----

    // Verifies: all-or-nothing. The shortage is deliberately on the LAST line — if the implementation wrote as
    // it went, the first (in-stock) line would already be sold. Three Times.Never asserts prove no repository
    // was touched: no stock update, no order, no customer. A half-placed order is impossible.
    [Fact]
    public async Task Checkout_ShortageOnLastLine_WritesNothingAnywhere()
    {
        StockProduct(1, "Wireless Mouse", 24.99m, 5);       // fine
        StockProduct(2, "USB-C Cable", 9.99m, 1);           // short
        var cart = CartWith((1, "Wireless Mouse", 24.99m, 3), (2, "USB-C Cable", 9.99m, 4));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CheckoutAsync(cart, ValidDetails()));

        Assert.Contains("Only 1", ex.Message);
        _products.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
        _orders.Verify(r => r.AddAsync(It.IsAny<Order>()), Times.Never);
        _customers.Verify(r => r.AddAsync(It.IsAny<Customer>()), Times.Never);
    }

    // Verifies: a product deleted between add-to-cart and checkout refuses the order rather than half-placing it.
    [Fact]
    public async Task Checkout_ProductGone_WritesNothing()
    {
        _products.Setup(r => r.GetByIdAsync(1)).ReturnsAsync((Product?)null);
        var cart = CartWith((1, "Wireless Mouse", 24.99m, 1));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CheckoutAsync(cart, ValidDetails()));

        _orders.Verify(r => r.AddAsync(It.IsAny<Order>()), Times.Never);
    }

    // Verifies: an empty cart can't become an order — the guard fires before anything else runs.
    [Fact]
    public async Task Checkout_EmptyCart_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CheckoutAsync(new Cart(), ValidDetails()));
    }

    // ---- the details rules ----

    // Verifies: identity details are required, and the refusal happens before any stock moves or rows appear.
    [Theory]
    [InlineData("Name")]
    [InlineData("Email")]
    public async Task Checkout_BlankNameOrEmail_ThrowsAndWritesNothing(string blank)
    {
        StockProduct(1, "Wireless Mouse", 24.99m, 5);
        var cart = CartWith((1, "Wireless Mouse", 24.99m, 1));
        var details = ValidDetails();
        typeof(CheckoutDetails).GetProperty(blank)!.SetValue(details, "  ");

        await Assert.ThrowsAsync<ArgumentException>(() => _service.CheckoutAsync(cart, details));

        _products.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
        _orders.Verify(r => r.AddAsync(It.IsAny<Order>()), Times.Never);
    }

    // Verifies: the service leans on Address.IsComplete — an address missing its city can't be shipped to.
    [Fact]
    public async Task Checkout_IncompleteDeliveryAddress_Throws()
    {
        StockProduct(1, "Wireless Mouse", 24.99m, 5);
        var cart = CartWith((1, "Wireless Mouse", 24.99m, 1));
        var details = ValidDetails();
        details.DeliveryAddress.City = "";

        await Assert.ThrowsAsync<ArgumentException>(() => _service.CheckoutAsync(cart, details));

        _orders.Verify(r => r.AddAsync(It.IsAny<Order>()), Times.Never);
    }

    // ---- find-or-create customer ----

    // Verifies: find-or-create, the "find" half — a repeat email attaches the order to the existing customer
    // (id 42 flows through) and AddAsync is never called, so no duplicate customer rows accumulate.
    [Fact]
    public async Task Checkout_KnownEmail_ReusesTheCustomer()
    {
        StockProduct(1, "Wireless Mouse", 24.99m, 5);
        _customers.Setup(r => r.GetByEmailAsync("tama@example.com"))
            .ReturnsAsync(new Customer { Id = 42, Name = "Tama Rangi", Email = "tama@example.com" });
        var cart = CartWith((1, "Wireless Mouse", 24.99m, 1));

        var order = await _service.CheckoutAsync(cart, ValidDetails());

        Assert.Equal(42, order.CustomerId);
        _customers.Verify(r => r.AddAsync(It.IsAny<Customer>()), Times.Never);
    }

    // Verifies: find-or-create, the "create" half — an unknown email produces exactly one new customer row.
    [Fact]
    public async Task Checkout_NewEmail_CreatesTheCustomer()
    {
        StockProduct(1, "Wireless Mouse", 24.99m, 5);
        _customers.Setup(r => r.GetByEmailAsync("tama@example.com")).ReturnsAsync((Customer?)null);
        var cart = CartWith((1, "Wireless Mouse", 24.99m, 1));

        await _service.CheckoutAsync(cart, ValidDetails());

        _customers.Verify(r => r.AddAsync(It.Is<Customer>(
            c => c.Name == "Tama Rangi" && c.Email == "tama@example.com")), Times.Once);
    }
}

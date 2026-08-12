using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using shop_demo.Controllers;
using ShopDemo.Data;
using ShopDemo.Models;
using ShopDemo.Services;
using Xunit;

namespace ShopDemo.Tests;

/// <summary>
/// Drives the two-step checkout wizard on CartController against an
/// in-memory SQLite database and a fake session — same provider as the app,
/// so FK and key behaviour match production.
/// </summary>
public class CheckoutFlowTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;
    private readonly TestSession _session;
    private readonly CartController _controller;

    public CheckoutFlowTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();

        _db.Products.Add(new Product
        {
            Name = "Wireless Mouse",
            Price = 24.99m,
            StockQty = 10,
            Category = new Category { Name = "Electronics" }
        });
        _db.SaveChanges();

        _session = new TestSession();
        _controller = new CartController(_db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { Session = _session }
            }
        };
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    // ---- step 1: profile + billing ----

    [Fact]
    public async Task Checkout_EmptyCart_RedirectsToIndex()
    {
        var result = await _controller.Checkout(NewProfile());

        AssertRedirectsTo(result, "Index");
        Assert.Empty(_db.Customers);
    }

    [Fact]
    public async Task Checkout_NewCustomer_CreatesCustomerWithBillingAddress()
    {
        PutCartInSession();

        var result = await _controller.Checkout(NewProfile());

        AssertRedirectsTo(result, "Delivery");
        var customer = Assert.Single(_db.Customers.Include(c => c.Addresses));
        Assert.Equal("test@example.com", customer.Email);
        var address = Assert.Single(customer.Addresses);
        Assert.Equal(AddressType.Billing, address.Type);
        Assert.Equal(customer.Id, _session.GetInt32("customerId"));
        Assert.Equal(address.Id, _session.GetInt32("checkoutBillingId"));
    }

    [Fact]
    public async Task Checkout_ExistingEmail_ReusesCustomer()
    {
        _db.Customers.Add(new Customer { Name = "Old Name", Email = "test@example.com" });
        _db.SaveChanges();
        PutCartInSession();

        var result = await _controller.Checkout(NewProfile());

        AssertRedirectsTo(result, "Delivery");
        var customer = Assert.Single(_db.Customers);
        Assert.Equal("Test User", customer.Name);   // name refreshed, no duplicate row
    }

    [Fact]
    public async Task Checkout_SavedAddressPicked_IgnoresEmptyNewAddressFields()
    {
        var customer = CustomerWithBillingAddress();
        PutCartInSession();
        // Model binding would have flagged the untouched "new address" inputs.
        _controller.ModelState.AddModelError("NewBillingAddress.Line1", "The Line1 field is required.");

        var form = NewProfile();
        form.BillingAddressId = customer.Addresses.Single().Id;
        form.NewBillingAddress = new Address();

        var result = await _controller.Checkout(form);

        AssertRedirectsTo(result, "Delivery");
        Assert.Single(_db.Customers.Include(c => c.Addresses).Single().Addresses);
    }

    [Fact]
    public async Task Checkout_SomeoneElsesSavedAddress_IsRejected()
    {
        var other = CustomerWithBillingAddress("other@example.com");
        PutCartInSession();

        var form = NewProfile();   // test@example.com — not the address owner
        form.BillingAddressId = other.Addresses.Single().Id;

        var result = await _controller.Checkout(form);

        Assert.IsType<ViewResult>(result);
        Assert.False(_controller.ModelState.IsValid);
    }

    // ---- step 2: delivery + payment ----

    [Fact]
    public async Task Delivery_Get_WithoutProfileStep_RedirectsToCheckout()
    {
        PutCartInSession();

        var result = await _controller.Delivery();

        AssertRedirectsTo(result, "Checkout");
    }

    [Fact]
    public async Task Delivery_SameAsBilling_SnapshotsBillingOntoBothAndSavesNothingNew()
    {
        var billing = await CompleteProfileStepAsync();

        var result = await _controller.Delivery(NewDelivery(DeliveryForm.SameAsBilling));

        AssertRedirectsTo(result, "Confirmation");
        var order = Assert.Single(_db.Orders);
        Assert.Equal(billing.ToString(), order.DeliveryAddress);
        Assert.Equal(billing.ToString(), order.BillingAddress);
        Assert.Single(_db.Customers.Include(c => c.Addresses).Single().Addresses);
    }

    [Fact]
    public async Task Delivery_NewAddress_GoesIntoTheAddressBook()
    {
        var billing = await CompleteProfileStepAsync();

        var form = NewDelivery(0);
        form.NewDeliveryAddress = new Address
        {
            Line1 = "8 Beach Rd",
            City = "Tauranga",
            Postcode = "3110",
            Country = "NZ"
        };

        var result = await _controller.Delivery(form);

        AssertRedirectsTo(result, "Confirmation");
        var addresses = _db.Customers.Include(c => c.Addresses).Single().Addresses;
        Assert.Equal(2, addresses.Count);
        Assert.Contains(addresses, a => a.Type == AddressType.Delivery && a.Line1 == "8 Beach Rd");
        var order = Assert.Single(_db.Orders);
        Assert.StartsWith("8 Beach Rd", order.DeliveryAddress);
        Assert.Equal(billing.ToString(), order.BillingAddress);
    }

    [Fact]
    public async Task Delivery_PlacingOrder_SnapshotsCartLinesAndClearsCart()
    {
        await CompleteProfileStepAsync();

        await _controller.Delivery(NewDelivery(DeliveryForm.SameAsBilling));

        var line = Assert.Single(Assert.Single(_db.Orders.Include(o => o.Lines)).Lines);
        Assert.Equal(2, line.Quantity);
        Assert.Equal(24.99m, line.UnitPrice);
        Assert.Empty(_session.GetObject<Cart>("cart")!.Items);
        Assert.Null(_session.GetInt32("checkoutBillingId"));
    }

    // ---- confirmation ----

    [Fact]
    public async Task Confirmation_OwningSession_SeesTheOrder()
    {
        await CompleteProfileStepAsync();
        var redirect = Assert.IsType<RedirectToActionResult>(
            await _controller.Delivery(NewDelivery(DeliveryForm.SameAsBilling)));
        var orderId = (int)redirect.RouteValues!["id"]!;

        var result = await _controller.Confirmation(orderId);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal(orderId, Assert.IsType<Order>(view.Model).Id);
    }

    [Fact]
    public async Task Confirmation_DifferentSession_GetsNotFound()
    {
        await CompleteProfileStepAsync();
        var redirect = Assert.IsType<RedirectToActionResult>(
            await _controller.Delivery(NewDelivery(DeliveryForm.SameAsBilling)));
        var orderId = (int)redirect.RouteValues!["id"]!;

        _session.Remove("customerId");   // someone else's browser

        Assert.IsType<NotFoundResult>(await _controller.Confirmation(orderId));
    }

    // ---- helpers ----

    private void PutCartInSession()
    {
        var cart = new Cart();
        cart.AddItem(1, "Wireless Mouse", 24.99m, 2);
        _session.SetObject("cart", cart);
    }

    private static ProfileForm NewProfile() => new()
    {
        Name = "Test User",
        Email = "test@example.com",
        BillingAddressId = 0,
        NewBillingAddress = new Address
        {
            Line1 = "5 High St",
            City = "Hamilton",
            Postcode = "3204",
            Country = "NZ"
        }
    };

    private static DeliveryForm NewDelivery(int deliveryAddressId) => new()
    {
        DeliveryAddressId = deliveryAddressId,
        CardName = "Test User",
        CardNumber = "4111111111111111",
        CardExpiry = "12/27",
        CardCvv = "123"
    };

    private Customer CustomerWithBillingAddress(string email = "test@example.com")
    {
        var customer = new Customer
        {
            Name = "Test User",
            Email = email,
            Addresses =
            {
                new Address
                {
                    Type = AddressType.Billing,
                    Line1 = "5 High St",
                    City = "Hamilton",
                    Postcode = "3204",
                    Country = "NZ"
                }
            }
        };
        _db.Customers.Add(customer);
        _db.SaveChanges();
        return customer;
    }

    /// <summary>Runs step 1 with a new billing address; returns that address.</summary>
    private async Task<Address> CompleteProfileStepAsync()
    {
        PutCartInSession();
        AssertRedirectsTo(await _controller.Checkout(NewProfile()), "Delivery");
        return _db.Customers.Include(c => c.Addresses).Single().Addresses.Single();
    }

    private static void AssertRedirectsTo(IActionResult result, string action) =>
        Assert.Equal(action, Assert.IsType<RedirectToActionResult>(result).ActionName);
}

/// <summary>Dictionary-backed ISession so controller tests need no server.</summary>
public class TestSession : ISession
{
    private readonly Dictionary<string, byte[]> _store = new();

    public bool IsAvailable => true;
    public string Id { get; } = Guid.NewGuid().ToString();
    public IEnumerable<string> Keys => _store.Keys;

    public void Clear() => _store.Clear();
    public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public void Remove(string key) => _store.Remove(key);
    public void Set(string key, byte[] value) => _store[key] = value;
    public bool TryGetValue(string key, out byte[] value) => _store.TryGetValue(key, out value!);
}

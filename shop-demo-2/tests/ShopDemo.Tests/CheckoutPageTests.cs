using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Moq;
using ShopDemo.Data;
using ShopDemo.Models;
using ShopDemo.Pages;
using ShopDemo.Services;

namespace ShopDemo.Tests;

/// <summary>
/// The page gets the real OrderService over mocked repositories — the page's
/// job is glue: bind the form, hand it to the service, relay the outcome.
/// </summary>
public class CheckoutPageTests
{
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<ICustomerRepository> _customers = new();
    private readonly Mock<IOrderRepository> _orders = new();
    private readonly TestSession _session = new();
    private readonly CheckoutModel _page;

    public CheckoutPageTests()
    {
        var service = new OrderService(_products.Object, _customers.Object, _orders.Object);
        _page = new CheckoutModel(service).WithSession(_session);
    }

    private void PutCartInSession(int quantity = 2)
    {
        var cart = new Cart();
        cart.AddItem(1, "Wireless Mouse", 24.99m, quantity);
        _session.SetObject("cart", cart);
    }

    private void StockTheMouse(int stockQty = 5) =>
        _products.Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync(new Product { Id = 1, Name = "Wireless Mouse", Price = 24.99m, StockQty = stockQty });

    private static CheckoutDetails ValidDetails() => new()
    {
        Name = "Tama Rangi",
        Email = "tama@example.com",
        DeliveryAddress = new Address { Line1 = "12 Queen St", City = "Auckland", Postcode = "1010", Country = "NZ" },
        BillingAddress = new Address { Line1 = "99 Victoria St", City = "Wellington", Postcode = "6011", Country = "NZ" }
    };

    // Verifies: the guard — with nothing to buy, the checkout form can't even be reached.
    [Fact]
    public void OnGet_EmptyCart_RedirectsBackToTheCart()
    {
        var result = _page.OnGet();

        Assert.Equal("/Cart", Assert.IsType<RedirectToPageResult>(result).PageName);
    }

    // Verifies: the success choreography — order saved, cart emptied, order id remembered in the session
    // (that's what the confirmation page reads), and a redirect so refresh can't order twice.
    [Fact]
    public async Task OnPost_Success_PlacesOrderEmptiesCartAndConfirms()
    {
        PutCartInSession(quantity: 2);
        StockTheMouse();
        _page.Details = ValidDetails();
        _page.BillingSameAsDelivery = false;

        var result = await _page.OnPostAsync();

        Assert.Equal("/OrderConfirmed", Assert.IsType<RedirectToPageResult>(result).PageName);
        _orders.Verify(r => r.AddAsync(It.Is<Order>(o => o.Total == 49.98m)), Times.Once);
        Assert.Empty(_session.GetObject<Cart>("cart")!.Items);
        Assert.NotNull(_session.GetInt32("lastOrderId"));
    }

    // Verifies: the one piece of logic the page legitimately owns — the "same as delivery" checkbox copies
    // the address before the service is called. Tested here because it lives here, not in the service.
    [Fact]
    public async Task OnPost_BillingSameAsDelivery_CopiesTheAddress()
    {
        PutCartInSession();
        StockTheMouse();
        _page.Details = ValidDetails();
        _page.BillingSameAsDelivery = true;

        await _page.OnPostAsync();

        _orders.Verify(r => r.AddAsync(It.Is<Order>(
            o => o.BillingAddress == o.DeliveryAddress)), Times.Once);
    }

    // Verifies: a refused order shows the service's reason and the cart SURVIVES — the shopper removes the
    // problem line rather than re-entering everything.
    [Fact]
    public async Task OnPost_NotEnoughStock_ShowsTheErrorAndKeepsTheCart()
    {
        PutCartInSession(quantity: 6);
        StockTheMouse(stockQty: 5);
        _page.Details = ValidDetails();

        var result = await _page.OnPostAsync();

        Assert.IsType<PageResult>(result);
        Assert.Contains("Only 5", _page.Error);
        _orders.Verify(r => r.AddAsync(It.IsAny<Order>()), Times.Never);
        Assert.Equal(6, Assert.Single(_session.GetObject<Cart>("cart")!.Items).Quantity);
    }

    // Verifies: validation messages come FROM the service — the page relays them, it doesn't invent its own.
    [Fact]
    public async Task OnPost_IncompleteDetails_ShowsTheServicesReason()
    {
        PutCartInSession();
        StockTheMouse();
        _page.Details = ValidDetails();
        _page.Details.Name = "";

        var result = await _page.OnPostAsync();

        Assert.IsType<PageResult>(result);
        Assert.Contains("Name is required", _page.Error);
    }
}

public class OrderConfirmedPageTests
{
    private readonly Mock<IOrderRepository> _orders = new();
    private readonly TestSession _session = new();
    private readonly OrderConfirmedModel _page;

    public OrderConfirmedPageTests()
    {
        var service = new OrderService(
            Mock.Of<IProductRepository>(), Mock.Of<ICustomerRepository>(), _orders.Object);
        _page = new OrderConfirmedModel(service).WithSession(_session);
    }

    // Verifies: the privacy guard — a session that placed no order has nothing to see here; there's no id in
    // the URL to guess, so nobody can browse other people's orders.
    [Fact]
    public async Task OnGet_NoOrderInSession_RedirectsToProducts()
    {
        var result = await _page.OnGetAsync();

        Assert.Equal("/Products", Assert.IsType<RedirectToPageResult>(result).PageName);
    }

    // Verifies: the confirmation reads THIS session's last order id and loads that order from the repository.
    [Fact]
    public async Task OnGet_ShowsThisSessionsLastOrder()
    {
        _session.SetInt32("lastOrderId", 7);
        _orders.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(new Order
        {
            Id = 7,
            CustomerName = "Tama Rangi",
            Lines = { new OrderLine { ProductName = "Wireless Mouse", UnitPrice = 24.99m, Quantity = 2 } }
        });

        var result = await _page.OnGetAsync();

        Assert.IsType<PageResult>(result);
        Assert.Equal(49.98m, _page.Order.Total);
    }
}

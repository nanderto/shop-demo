using Microsoft.AspNetCore.Mvc;
using ShopDemo.Models;
using ShopDemo.Pages;
using ShopDemo.Services;

namespace ShopDemo.Tests;

public class CartPageTests
{
    private readonly TestSession _session = new();
    private readonly CartModel _page;

    public CartPageTests()
    {
        _page = new CartModel().WithSession(_session);
    }

    private void PutCartInSession(int quantity = 2)
    {
        var cart = new Cart();
        cart.AddItem(1, "Wireless Mouse", 24.99m, quantity);
        _session.SetObject("cart", cart);
    }

    // Verifies: the page reads the cart out of the session and exposes it (totals included) for the view.
    [Fact]
    public void OnGet_ShowsTheSessionCart()
    {
        PutCartInSession(quantity: 2);

        _page.OnGet();

        Assert.Equal(49.98m, _page.Cart.Total);
    }

    // Verifies: remove mutates the session cart and saves it back — the change survives the redirect.
    [Fact]
    public void OnPostRemove_TakesTheLineOut()
    {
        PutCartInSession();

        var result = _page.OnPostRemove(1);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Empty(_session.GetObject<Cart>("cart")!.Items);
    }

    // Verifies: clear replaces the session cart with an empty one.
    [Fact]
    public void OnPostClear_EmptiesTheCart()
    {
        PutCartInSession();

        var result = _page.OnPostClear();

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Empty(_session.GetObject<Cart>("cart")!.Items);
    }
}

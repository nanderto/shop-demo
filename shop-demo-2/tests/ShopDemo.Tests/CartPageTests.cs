using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Moq;
using ShopDemo.Data;
using ShopDemo.Models;
using ShopDemo.Pages;
using ShopDemo.Services;

namespace ShopDemo.Tests;

public class CartPageTests
{
    private readonly Mock<IProductRepository> _repository = new();
    private readonly TestSession _session = new();
    private readonly CartModel _page;

    public CartPageTests()
    {
        _page = new CartModel(new ProductService(_repository.Object)).WithSession(_session);
    }

    private void PutCartInSession(int quantity = 2)
    {
        var cart = new Cart();
        cart.AddItem(1, "Wireless Mouse", 24.99m, quantity);
        _session.SetObject("cart", cart);
    }

    [Fact]
    public void OnGet_ShowsTheSessionCart()
    {
        PutCartInSession(quantity: 2);

        _page.OnGet();

        Assert.Equal(49.98m, _page.Cart.Total);
    }

    [Fact]
    public async Task OnPostPlaceOrderAsync_Success_ChecksOutAndEmptiesTheCart()
    {
        PutCartInSession(quantity: 2);
        _repository.Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync(new Product { Id = 1, Name = "Wireless Mouse", Price = 24.99m, StockQty = 5 });

        var result = await _page.OnPostPlaceOrderAsync();

        var redirect = Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal(true, redirect.RouteValues!["placed"]);
        _repository.Verify(r => r.UpdateAsync(It.Is<Product>(p => p.StockQty == 3)), Times.Once);
        Assert.Empty(_session.GetObject<Cart>("cart")!.Items);
    }

    [Fact]
    public async Task OnPostPlaceOrderAsync_NotEnoughStock_ShowsErrorAndKeepsTheCart()
    {
        PutCartInSession(quantity: 6);
        _repository.Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync(new Product { Id = 1, Name = "Wireless Mouse", Price = 24.99m, StockQty = 5 });

        var result = await _page.OnPostPlaceOrderAsync();

        Assert.IsType<PageResult>(result);
        Assert.Contains("Only 5", _page.Error);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
        // The shopper fixes the cart, not re-enters it — it must survive the failure.
        Assert.Equal(6, Assert.Single(_session.GetObject<Cart>("cart")!.Items).Quantity);
    }

    [Fact]
    public void OnPostRemove_TakesTheLineOut()
    {
        PutCartInSession();

        var result = _page.OnPostRemove(1);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Empty(_session.GetObject<Cart>("cart")!.Items);
    }

    [Fact]
    public void OnPostClear_EmptiesTheCart()
    {
        PutCartInSession();

        var result = _page.OnPostClear();

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Empty(_session.GetObject<Cart>("cart")!.Items);
    }
}

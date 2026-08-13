using Microsoft.AspNetCore.Mvc;
using Moq;
using ShopDemo.Data;
using ShopDemo.Models;
using ShopDemo.Pages;
using ShopDemo.Services;

namespace ShopDemo.Tests;

/// <summary>
/// Page model tests — the page gets the real service over a mocked repository,
/// so they prove the page glues to the rules without touching a database.
/// </summary>
public class ProductsPageTests
{
    private readonly Mock<IProductRepository> _repository = new();
    private readonly TestSession _session = new();
    private readonly ProductsModel _page;

    public ProductsPageTests()
    {
        _page = new ProductsModel(new ProductService(_repository.Object)).WithSession(_session);
    }

    [Fact]
    public async Task OnGetAsync_ShowsTheCatalogue()
    {
        _repository.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<Product>
        {
            new() { Name = "USB-C Cable", Price = 9.99m, StockQty = 300 },
            new() { Name = "Wireless Mouse", Price = 24.99m, StockQty = 120 },
        });

        await _page.OnGetAsync();

        Assert.Equal(2, _page.Products.Count);
        Assert.Equal("USB-C Cable", _page.Products[0].Name);
    }

    [Fact]
    public async Task OnPostAddAsync_PutsTheItemInTheSessionCart_AndStaysShopping()
    {
        _repository.Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync(new Product { Id = 1, Name = "Wireless Mouse", Price = 24.99m, StockQty = 5 });

        var result = await _page.OnPostAddAsync(1, 2);

        Assert.IsType<RedirectToPageResult>(result);   // back to the catalogue
        var cart = _session.GetObject<Cart>("cart");
        var item = Assert.Single(cart!.Items);
        Assert.Equal(2, item.Quantity);
        Assert.Equal(24.99m, item.UnitPrice);   // price snapshot taken at add time
        // Adding to the cart is not a purchase — stock is untouched.
        _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
    }

    [Fact]
    public async Task OnPostAddAsync_SameProductAgain_BumpsTheQuantity()
    {
        _repository.Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync(new Product { Id = 1, Name = "Wireless Mouse", Price = 24.99m, StockQty = 5 });

        await _page.OnPostAddAsync(1, 2);
        await _page.OnPostAddAsync(1, 3);

        var cart = _session.GetObject<Cart>("cart");
        Assert.Equal(5, Assert.Single(cart!.Items).Quantity);
    }

    [Fact]
    public async Task OnPostAddAsync_UnknownProduct_NotFound()
    {
        _repository.Setup(r => r.GetByIdAsync(999)).ReturnsAsync((Product?)null);

        Assert.IsType<NotFoundResult>(await _page.OnPostAddAsync(999, 1));
    }
}

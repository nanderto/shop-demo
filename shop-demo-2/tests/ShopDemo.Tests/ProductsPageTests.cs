using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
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
    private readonly ProductsModel _page;

    public ProductsPageTests()
    {
        _page = new ProductsModel(new ProductService(_repository.Object));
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
    public async Task OnPostBuyAsync_EnoughStock_PurchasesAndRedirects()
    {
        _repository.Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync(new Product { Id = 1, Name = "Wireless Mouse", Price = 24.99m, StockQty = 5 });

        var result = await _page.OnPostBuyAsync(1, 2);

        Assert.IsType<RedirectToPageResult>(result);
        _repository.Verify(r => r.UpdateAsync(It.Is<Product>(p => p.StockQty == 3)), Times.Once);
    }

    [Fact]
    public async Task OnPostBuyAsync_NotEnoughStock_ShowsTheErrorAndTheCatalogue()
    {
        _repository.Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync(new Product { Id = 1, Name = "Wireless Mouse", Price = 24.99m, StockQty = 5 });
        _repository.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<Product>());

        var result = await _page.OnPostBuyAsync(1, 6);

        Assert.IsType<PageResult>(result);
        Assert.Contains("Only 5", _page.Error);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
    }
}

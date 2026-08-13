using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ShopDemo.Models;
using ShopDemo.Services;

namespace ShopDemo.Pages;

public class ProductsModel : PageModel
{
    private readonly ProductService _service;

    public ProductsModel(ProductService service)
    {
        _service = service;
    }

    public List<Product> Products { get; private set; } = new();

    public string? Error { get; private set; }

    public async Task OnGetAsync()
    {
        Products = await _service.GetCatalogueAsync();
    }

    /// <summary>Add and continue shopping — stock isn't touched until checkout.</summary>
    public async Task<IActionResult> OnPostAddAsync(int id, int quantity)
    {
        var product = await _service.GetProductAsync(id);
        if (product is null)
        {
            return NotFound();
        }

        if (quantity <= 0)
        {
            Error = "Quantity must be greater than zero.";
            Products = await _service.GetCatalogueAsync();
            return Page();
        }

        var cart = HttpContext.Session.GetObject<Cart>("cart") ?? new Cart();
        cart.AddItem(product.Id, product.Name, product.Price, quantity);
        HttpContext.Session.SetObject("cart", cart);

        return RedirectToPage();
    }
}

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

    public async Task<IActionResult> OnPostBuyAsync(int id, int quantity)
    {
        try
        {
            await _service.PurchaseAsync(id, quantity);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException)
        {
            // The service already decided why the purchase can't happen;
            // the page's only job is to show that reason next to the catalogue.
            Error = ex.Message;
            Products = await _service.GetCatalogueAsync();
            return Page();
        }

        return RedirectToPage();
    }
}

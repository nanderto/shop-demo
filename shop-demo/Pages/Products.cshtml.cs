using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ShopDemo.Data;
using ShopDemo.Models;

namespace shop_demo.Pages;

public class ProductsModel : PageModel
{
    private readonly AppDbContext _db;

    public ProductsModel(AppDbContext db)
    {
        _db = db;
    }

    public IList<Product> Products { get; private set; } = new List<Product>();

    public async Task OnGetAsync()
    {
        Products = await _db.Products
            .Include(p => p.Category)
            .OrderBy(p => p.Category!.Name)
            .ThenBy(p => p.Name)
            .ToListAsync();
    }
}

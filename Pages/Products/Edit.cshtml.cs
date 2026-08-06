using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ShopDemo.Data;
using ShopDemo.Models;

namespace shop_demo.Pages.Products;

public class EditModel : PageModel
{
    private readonly AppDbContext _db;

    public EditModel(AppDbContext db)
    {
        _db = db;
    }

    [BindProperty]
    public Product Product { get; set; } = new();

    public SelectList Categories { get; private set; } = default!;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product is null)
        {
            return NotFound();
        }

        Product = product;
        await LoadCategoriesAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        if (id != Product.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            await LoadCategoriesAsync();
            return Page();
        }

        var exists = await _db.Products.AnyAsync(p => p.Id == id);
        if (!exists)
        {
            return NotFound();
        }

        _db.Attach(Product).State = EntityState.Modified;
        await _db.SaveChangesAsync();

        return RedirectToPage("/Products");
    }

    private async Task LoadCategoriesAsync()
    {
        var categories = await _db.Categories
            .OrderBy(c => c.Name)
            .ToListAsync();
        Categories = new SelectList(categories, nameof(Category.Id), nameof(Category.Name), Product.CategoryId);
    }
}

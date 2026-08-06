using Microsoft.AspNetCore.Mvc;
using ShopDemo.Data;
using ShopDemo.Models;
using ShopDemo.Services;

namespace shop_demo.Controllers;

[Route("[controller]")]
public class CartController : Controller
{
    private const string CartSessionKey = "cart";
    private readonly AppDbContext _db;

    public CartController(AppDbContext db)
    {
        _db = db;
    }

    private Cart GetCart() => HttpContext.Session.GetObject<Cart>(CartSessionKey) ?? new Cart();
    private void SaveCart(Cart cart) => HttpContext.Session.SetObject(CartSessionKey, cart);

    [HttpGet("")]
    public IActionResult Index() => View(GetCart());

    [HttpPost("Add/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int id, int quantity = 1)
    {
        var product = await _db.Products.FindAsync(id);
        if (product is null)
        {
            return NotFound();
        }

        var cart = GetCart();
        cart.AddItem(product.Id, product.Name, product.Price, quantity);
        SaveCart(cart);

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("Remove/{id:int}")]
    [ValidateAntiForgeryToken]
    public IActionResult Remove(int id)
    {
        var cart = GetCart();
        cart.RemoveItem(id);
        SaveCart(cart);

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("Clear")]
    [ValidateAntiForgeryToken]
    public IActionResult Clear()
    {
        var cart = GetCart();
        cart.Clear();
        SaveCart(cart);

        return RedirectToAction(nameof(Index));
    }
}

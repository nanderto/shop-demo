using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ShopDemo.Models;
using ShopDemo.Services;

namespace ShopDemo.Pages;

public class CartModel : PageModel
{
    private const string CartSessionKey = "cart";

    public Cart Cart { get; private set; } = new();

    public void OnGet()
    {
        Cart = GetCart();
    }

    public IActionResult OnPostRemove(int id)
    {
        var cart = GetCart();
        cart.RemoveItem(id);
        SaveCart(cart);

        return RedirectToPage();
    }

    public IActionResult OnPostClear()
    {
        SaveCart(new Cart());

        return RedirectToPage();
    }

    private Cart GetCart() => HttpContext.Session.GetObject<Cart>(CartSessionKey) ?? new Cart();
    private void SaveCart(Cart cart) => HttpContext.Session.SetObject(CartSessionKey, cart);
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ShopDemo.Models;
using ShopDemo.Services;

namespace ShopDemo.Pages;

public class CartModel : PageModel
{
    private const string CartSessionKey = "cart";
    private readonly ProductService _service;

    public CartModel(ProductService service)
    {
        _service = service;
    }

    public Cart Cart { get; private set; } = new();

    public string? Error { get; private set; }

    public bool OrderPlaced { get; private set; }

    public void OnGet(bool placed = false)
    {
        Cart = GetCart();
        OrderPlaced = placed;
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

    public async Task<IActionResult> OnPostPlaceOrderAsync()
    {
        var cart = GetCart();

        try
        {
            await _service.CheckoutAsync(cart);
        }
        catch (InvalidOperationException ex)
        {
            // The service decided why the order can't happen; the page
            // keeps the cart intact and shows that reason.
            Error = ex.Message;
            Cart = cart;
            return Page();
        }

        SaveCart(new Cart());
        return RedirectToPage(new { placed = true });
    }

    private Cart GetCart() => HttpContext.Session.GetObject<Cart>(CartSessionKey) ?? new Cart();
    private void SaveCart(Cart cart) => HttpContext.Session.SetObject(CartSessionKey, cart);
}

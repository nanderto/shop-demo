using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ShopDemo.Models;
using ShopDemo.Services;

namespace ShopDemo.Pages;

public class CheckoutModel : PageModel
{
    private const string CartSessionKey = "cart";
    private const string LastOrderSessionKey = "lastOrderId";
    private readonly OrderService _service;

    public CheckoutModel(OrderService service)
    {
        _service = service;
    }

    [BindProperty]
    public CheckoutDetails Details { get; set; } = new();

    [BindProperty]
    public bool BillingSameAsDelivery { get; set; } = true;

    public Cart Cart { get; private set; } = new();

    public string? Error { get; private set; }

    public IActionResult OnGet()
    {
        Cart = GetCart();
        if (!Cart.Items.Any())
        {
            return RedirectToPage("/Cart");
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var cart = GetCart();
        if (!cart.Items.Any())
        {
            return RedirectToPage("/Cart");
        }

        if (BillingSameAsDelivery)
        {
            Details.BillingAddress = Details.DeliveryAddress;   // a UI convenience, not a rule
        }

        Order order;
        try
        {
            order = await _service.CheckoutAsync(cart, Details);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            // The service decided why the order can't happen; keep the cart
            // and the typed-in details, show the reason.
            Error = ex.Message;
            Cart = cart;
            return Page();
        }

        HttpContext.Session.SetObject(CartSessionKey, new Cart());
        HttpContext.Session.SetInt32(LastOrderSessionKey, order.Id);
        return RedirectToPage("/OrderConfirmed");
    }

    private Cart GetCart() => HttpContext.Session.GetObject<Cart>(CartSessionKey) ?? new Cart();
}

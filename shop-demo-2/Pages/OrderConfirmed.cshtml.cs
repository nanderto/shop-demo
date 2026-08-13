using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ShopDemo.Models;
using ShopDemo.Services;

namespace ShopDemo.Pages;

public class OrderConfirmedModel : PageModel
{
    private const string LastOrderSessionKey = "lastOrderId";
    private readonly OrderService _service;

    public OrderConfirmedModel(OrderService service)
    {
        _service = service;
    }

    public Order Order { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        // No id in the URL on purpose — the page shows only THIS session's
        // last order, so nobody can browse other people's orders.
        var orderId = HttpContext.Session.GetInt32(LastOrderSessionKey);
        if (orderId is null)
        {
            return RedirectToPage("/Products");
        }

        var order = await _service.GetOrderAsync(orderId.Value);
        if (order is null)
        {
            return RedirectToPage("/Products");
        }

        Order = order;
        return Page();
    }
}

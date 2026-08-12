using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopDemo.Data;
using ShopDemo.Models;
using ShopDemo.Services;

namespace shop_demo.Controllers;

[Route("[controller]")]
public class CartController : Controller
{
    private const string CartSessionKey = "cart";
    private const string CustomerSessionKey = "customerId";
    private const string PendingBillingKey = "checkoutBillingId";
    private readonly AppDbContext _db;

    public CartController(AppDbContext db)
    {
        _db = db;
    }

    private Cart GetCart() => HttpContext.Session.GetObject<Cart>(CartSessionKey) ?? new Cart();
    private void SaveCart(Cart cart) => HttpContext.Session.SetObject(CartSessionKey, cart);

    private async Task<Customer?> GetSessionCustomerAsync()
    {
        var id = HttpContext.Session.GetInt32(CustomerSessionKey);
        if (id is null)
        {
            return null;
        }

        return await _db.Customers
            .Include(c => c.Addresses)
            .FirstOrDefaultAsync(c => c.Id == id);
    }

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

    // -------- Checkout step 1: profile + billing address --------

    [HttpGet("Checkout")]
    public async Task<IActionResult> Checkout()
    {
        var cart = GetCart();
        if (!cart.Items.Any())
        {
            return RedirectToAction(nameof(Index));
        }

        var form = new ProfileForm();

        // Returning customer — prefill and offer their saved addresses.
        var customer = await GetSessionCustomerAsync();
        if (customer is not null)
        {
            form.Name = customer.Name;
            form.Email = customer.Email;
            form.SavedAddresses = customer.Addresses.ToList();
        }

        ViewBag.Cart = cart;
        return View(form);
    }

    [HttpPost("Checkout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(ProfileForm form)
    {
        var cart = GetCart();
        if (!cart.Items.Any())
        {
            return RedirectToAction(nameof(Index));
        }

        // A saved address was picked — the empty "new address" fields don't apply.
        if (form.BillingAddressId != 0)
        {
            RemoveModelStateFor(nameof(form.NewBillingAddress));
        }

        var customer = await GetSessionCustomerAsync()
            ?? await _db.Customers
                .Include(c => c.Addresses)
                .FirstOrDefaultAsync(c => c.Email == form.Email);

        var billing = ResolveAddress(customer, form.BillingAddressId, form.NewBillingAddress,
            AddressType.Billing, nameof(form.BillingAddressId));

        if (!ModelState.IsValid)
        {
            form.SavedAddresses = customer?.Addresses.ToList() ?? new();
            ViewBag.Cart = cart;
            return View(form);
        }

        if (customer is null)
        {
            customer = new Customer { Name = form.Name, Email = form.Email };
            _db.Customers.Add(customer);
        }
        else
        {
            customer.Name = form.Name;
        }

        if (form.BillingAddressId == 0)
        {
            customer.Addresses.Add(billing!);
        }

        // Save now so a brand-new billing address gets an id we can carry to step 2.
        await _db.SaveChangesAsync();

        HttpContext.Session.SetInt32(CustomerSessionKey, customer.Id);
        HttpContext.Session.SetInt32(PendingBillingKey, billing!.Id);

        return RedirectToAction(nameof(Delivery));
    }

    // -------- Checkout step 2: delivery address + payment --------

    [HttpGet("Checkout/Delivery")]
    public async Task<IActionResult> Delivery()
    {
        var cart = GetCart();
        if (!cart.Items.Any())
        {
            return RedirectToAction(nameof(Index));
        }

        var (customer, billing) = await GetPendingCheckoutAsync();
        if (customer is null || billing is null)
        {
            return RedirectToAction(nameof(Checkout));   // step 1 not done yet
        }

        var form = new DeliveryForm { SavedAddresses = customer.Addresses.ToList() };
        ViewBag.Cart = cart;
        ViewBag.Billing = billing;
        return View(form);
    }

    [HttpPost("Checkout/Delivery")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delivery(DeliveryForm form)
    {
        var cart = GetCart();
        if (!cart.Items.Any())
        {
            return RedirectToAction(nameof(Index));
        }

        var (customer, billing) = await GetPendingCheckoutAsync();
        if (customer is null || billing is null)
        {
            return RedirectToAction(nameof(Checkout));
        }

        if (form.DeliveryAddressId != 0)
        {
            RemoveModelStateFor(nameof(form.NewDeliveryAddress));
        }

        // "Same as billing" just reuses the billing address — nothing new saved.
        var delivery = form.DeliveryAddressId == DeliveryForm.SameAsBilling
            ? billing
            : ResolveAddress(customer, form.DeliveryAddressId, form.NewDeliveryAddress,
                AddressType.Delivery, nameof(form.DeliveryAddressId));

        if (!ModelState.IsValid)
        {
            form.SavedAddresses = customer.Addresses.ToList();
            ViewBag.Cart = cart;
            ViewBag.Billing = billing;
            return View(form);
        }

        if (form.DeliveryAddressId == 0)
        {
            customer.Addresses.Add(delivery!);
        }

        // Card details are validated above but never persisted — demo only.
        var order = new Order
        {
            CustomerName = customer.Name,
            Customer = customer,
            DeliveryAddress = delivery!.ToString(),
            BillingAddress = billing.ToString(),
            Lines = cart.Items.Select(i => new OrderLine
            {
                ProductId = i.ProductId,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice
            }).ToList()
        };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        HttpContext.Session.Remove(PendingBillingKey);
        cart.Clear();
        SaveCart(cart);

        return RedirectToAction(nameof(Confirmation), new { id = order.Id });
    }

    /// <summary>The session customer and the billing address picked in step 1.</summary>
    private async Task<(Customer?, Address?)> GetPendingCheckoutAsync()
    {
        var customer = await GetSessionCustomerAsync();
        var billingId = HttpContext.Session.GetInt32(PendingBillingKey);
        var billing = customer?.Addresses.FirstOrDefault(a => a.Id == billingId);
        return (customer, billing);
    }

    [HttpGet("Confirmation/{id:int}")]
    public async Task<IActionResult> Confirmation(int id)
    {
        // Only the customer who placed the order (this session) can see it.
        var customerId = HttpContext.Session.GetInt32(CustomerSessionKey);
        var order = await _db.Orders
            .Include(o => o.Lines)
            .ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(o => o.Id == id && o.CustomerId == customerId);

        if (order is null)
        {
            return NotFound();
        }

        return View(order);
    }

    /// <summary>Saved address by id (must belong to this customer), or the posted new one.</summary>
    private Address? ResolveAddress(Customer? customer, int addressId, Address posted,
        AddressType type, string modelStateKey)
    {
        if (addressId == 0)
        {
            posted.Type = type;
            return posted;
        }

        var saved = customer?.Addresses.FirstOrDefault(a => a.Id == addressId);
        if (saved is null)
        {
            ModelState.AddModelError(modelStateKey, "That saved address wasn't found — enter one instead.");
        }

        return saved;
    }

    private void RemoveModelStateFor(string prefix)
    {
        foreach (var key in ModelState.Keys.Where(k => k.StartsWith(prefix)).ToList())
        {
            ModelState.Remove(key);
        }
    }
}

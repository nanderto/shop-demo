# Shop Demo Instructions

1) run the command   
```bash
dotnet new razor -n shop-demo
```
2) Add the folders Data, Models, Services
3) Add the product to the model folder
```csharp
public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public int StockQty { get; set; }
}
```
4) Add Product to DBContext (data/AppDbContext.cs)
```csharp
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Product> Products { get; set; }
}
```
5) run build command
```bash
dotnet build
```
6) Install SQLServer packages 
```bash
dotnet add package Microsoft.EntityFrameworkCore.SqlServer
```
7) update config settings (appsettings.json) with a connection string Use SQLServer connection string. This example uses SQLite. it is an embedded sql server. UI am not on windos so this is not available for me.
8)get the configuration string in the program.cs file
```csharp
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
```
9) Add the DB context to the IoC container in the program.cs file
```csharp
services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString));
```
or with options
```csharp
services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString, sql => 
        {
            sql.EnableRetryOnFailure(
                    maxRetryCount: 5,
                    maxRetryDelay: TimeSpan.FromSeconds(10),
                    errorNumbersToAdd: null);      // worth it: transient Azure SQL faults
            
                sql.CommandTimeout(30);            // seconds, per-command
        }));
```
10) Show the products — a catalogue page (Pages/Products.cshtml). Pull them from the db, category name included.
```csharp
public async Task OnGetAsync()
{
    Products = await _db.Products
        .Include(p => p.Category)
        .OrderBy(p => p.Category!.Name).ThenBy(p => p.Name)
        .ToListAsync();
}
```
then a plain table in the .cshtml
```html
@foreach (var p in Model.Products)
{
    <tr>
        <td>@p.Name</td>
        <td>@p.Category?.Name</td>
        <td>@p.Price.ToString("C")</td>
        <td>@p.StockQty</td>
    </tr>
}
```
11) Add an edit page (Pages/Products/Edit.cshtml). Load the product on GET, save it on POST.
```csharp
public async Task<IActionResult> OnGetAsync(int id)
{
    var product = await _db.Products.FindAsync(id);
    if (product is null) return NotFound();
    Product = product;
    return Page();
}

public async Task<IActionResult> OnPostAsync(int id)
{
    if (!ModelState.IsValid) return Page();
    _db.Attach(Product).State = EntityState.Modified;
    await _db.SaveChangesAsync();
    return RedirectToPage("/Products");
}
```
the form binds straight to the product — [BindProperty] gives you two-way binding
```html
<input asp-for="Product.Name" class="form-control" />
<span asp-validation-for="Product.Name" class="text-danger"></span>
```
12) Add a minimal API to get the products. No controller — just map it in program.cs. Return a small DTO so the json stays flat (Product <-> Category would loop).
```csharp
app.MapGet("/api/products", async (AppDbContext db) =>
    await db.Products
        .Select(p => new ProductDto(p.Id, p.Name, p.Price, p.StockQty,
            p.Category != null ? p.Category.Name : null))   // inline, so EF can turn it into SQL
        .ToListAsync());

public record ProductDto(int Id, string Name, decimal Price, int StockQty, string? Category);
```
13) Add a cart. Keep the cart logic in a plain class (Models/Cart.cs) so it has no web or DB dependency and is easy to test.
```csharp
public class Cart
{
    public List<CartItem> Items { get; set; } = new();

    public void AddItem(int productId, string name, decimal unitPrice, int quantity = 1)
    {
        if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity));
        var existing = Items.FirstOrDefault(i => i.ProductId == productId);
        if (existing is null)
            Items.Add(new CartItem { ProductId = productId, Name = name, UnitPrice = unitPrice, Quantity = quantity });
        else
            existing.Quantity += quantity;   // same product = bump the qty, don't duplicate
    }

    public decimal Total => Items.Sum(i => i.UnitPrice * i.Quantity);
}
```
14) Do the cart in MVC (not Razor Pages) — a Controller + View. Turn it on in program.cs.
```csharp
builder.Services.AddControllersWithViews();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession();   // the cart lives in the session
...
app.UseSession();     // after UseRouting, before the endpoints
app.MapControllers();
```
15) Add the controller (Controllers/CartController.cs). It's thin — read the cart from session, call the Cart class, save it back.
```csharp
[HttpPost("Add/{id:int}")]
public async Task<IActionResult> Add(int id, int quantity = 1)
{
    var product = await _db.Products.FindAsync(id);
    if (product is null) return NotFound();

    var cart = HttpContext.Session.GetObject<Cart>("cart") ?? new Cart();
    cart.AddItem(product.Id, product.Name, product.Price, quantity);
    HttpContext.Session.SetObject("cart", cart);

    return RedirectToAction(nameof(Index));
}
```
16) Add an "Add to cart" button on the products list that posts to the controller.
```html
<form method="post" asp-controller="Cart" asp-action="Add" asp-route-id="@product.Id">
    <button type="submit" class="btn btn-sm btn-success">Add to cart</button>
</form>
```
17) Unit test the cart. Make a test project in a tests/ folder so it doesn't get compiled into the web app.
```bash
dotnet new xunit -n ShopDemo.Tests -o tests/ShopDemo.Tests
dotnet add tests/ShopDemo.Tests reference shop-demo.csproj
```
because the web project grabs every .cs under it, exclude the tests folder in shop-demo.csproj:
```xml
<Compile Remove="tests/**" />
```
18) Write the tests (tests/ShopDemo.Tests/CartTests.cs). The Cart is a plain class so there's nothing to mock.
```csharp
[Fact]
public void AddItem_SameProductTwice_IncrementsQuantity()
{
    var cart = new Cart();
    cart.AddItem(1, "Wireless Mouse", 24.99m, 2);
    cart.AddItem(1, "Wireless Mouse", 24.99m, 3);

    Assert.Equal(5, cart.Items.Single().Quantity);
}
```
19) run the tests
```bash
dotnet test
```
20) Add a customer (Models/Customer.cs). Same style as Product — data annotations for validation.
```csharp
public class Customer
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(200)]
    public string Email { get; set; } = string.Empty;

    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
```
21) Link orders to the customer. The FK is nullable so old orders (and guest checkout) still work — keep CustomerName as it was.
```csharp
public int? CustomerId { get; set; }
public Customer? Customer { get; set; }
```
22) Give the customer addresses — a collection, not two fixed properties, so a customer can have several saved addresses (home, work, ...). A Type enum says what each one is for.
```csharp
public enum AddressType { Delivery, Billing }

public class Address
{
    public AddressType Type { get; set; }
    public string Line1 { get; set; } = string.Empty;
    public string? Line2 { get; set; }
    public string City { get; set; } = string.Empty;
    public string Postcode { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
}
```
then on the customer
```csharp
public ICollection<Address> Addresses { get; set; } = new List<Address>();
```
23) Wire it into the DbContext. DbSet for the customer, OwnsMany for the addresses — owned means the address has no identity of its own, no DbSet, and it can't outlive its customer. EF puts them in their own table keyed back to the customer. Restrict on the order FK — deleting a customer shouldn't wipe their order history.
```csharp
public DbSet<Customer> Customers => Set<Customer>();
```
```csharp
b.Entity<Customer>().OwnsMany(c => c.Addresses, a =>
{
    a.ToTable("CustomerAddresses");
    a.Property(x => x.Type).HasConversion<string>();   // "Delivery"/"Billing" in the db, not 0/1
});

b.Entity<Order>()
    .HasOne(o => o.Customer)
    .WithMany(c => c.Orders)
    .HasForeignKey(o => o.CustomerId)
    .OnDelete(DeleteBehavior.Restrict);
```
24) EnsureCreated only builds the schema when the db file doesn't exist — it won't add the new table/columns to an existing one. On SQLite just delete shop.db and run again, it reseeds itself.
```bash
rm shop.db
dotnet run
```
25) On SQL Server you can't just drop the database every time you add a model — that's what migrations are for. One-off setup: the ef tool and the Design package.
```bash
dotnet tool install --global dotnet-ef
dotnet add package Microsoft.EntityFrameworkCore.Design
```
26) Migrations and EnsureCreated don't mix — EnsureCreated builds the schema with no migration history, so migrations refuse to run on top of it. Swap it in program.cs:
```csharp
db.Database.Migrate();   // was db.Database.EnsureCreated();
```
27) Now every time you add or change a model: add a migration (a C# file describing the schema change), look it over, apply it.
```bash
dotnet ef migrations add AddCustomerAndAddresses
dotnet ef database update
```
the migration is code, so it goes in source control — the next dev (and the deploy pipeline) runs the same `database update` and gets the same schema. If you got it wrong before applying, `dotnet ef migrations remove` and go again.
28) If the database already exists (it was built with EnsureCreated and has data you want to keep), baseline it first: generate the initial migration, then tell EF it's already applied so it doesn't try to create tables that are already there.
```bash
dotnet ef migrations add InitialCreate
dotnet ef database update InitialCreate --connection "..."   # or insert the row by hand
```
easier when you can afford it: drop the database and let `database update` build it from scratch.
29) Give each saved address its own id so checkout can point at one. Still owned — just swap the composite key for a single one.
```csharp
a.HasKey(x => x.Id);   // own id so checkout can reference a saved address
```
30) Orders need to remember where they shipped and billed. Snapshot it as text at checkout — same rule as OrderLine.UnitPrice: editing your address book later must NOT rewrite where a past order went.
```csharp
public string DeliveryAddress { get; set; } = "";
public string BillingAddress { get; set; } = "";
```
a ToString() on Address does the formatting once, and doubles as the dropdown label
```csharp
public override string ToString() =>
    string.Join(", ", new[] { Line1, Line2, City, Postcode, Country }
        .Where(s => !string.IsNullOrWhiteSpace(s)));
```
31) Checkout is a two-page wizard on the CartController. Page 1 (Checkout) = who you are + billing address. Page 2 (Checkout/Delivery) = delivery address + payment. One view model per page (Models/CheckoutForm.cs) — the address dropdown value does the talking:
```csharp
// -1 = same as billing, 0 = "add a new address", otherwise a saved address id
public const int SameAsBilling = -1;
```
card fields are on the page 2 model with validation attributes, but they are never saved anywhere — demo, not a PCI environment.
32) Page 1 POST finds or creates the customer by email, saves a new billing address into their address book, then parks the ids in session for page 2:
```csharp
await _db.SaveChangesAsync();   // now a brand-new address has an id
HttpContext.Session.SetInt32("customerId", customer.Id);
HttpContext.Session.SetInt32("checkoutBillingId", billing.Id);
```
page 2 GET reads them back — if they're missing you skipped a step, go to page 1
```csharp
if (customer is null || billing is null) return RedirectToAction(nameof(Checkout));
```
33) "Same as billing" on page 2 just reuses the billing address — no duplicate row saved. A new delivery address goes into the address book like billing did. Then the order gets built from the cart, both snapshots taken, cart cleared:
```csharp
var delivery = form.DeliveryAddressId == DeliveryForm.SameAsBilling
    ? billing
    : ResolveAddress(customer, form.DeliveryAddressId, form.NewDeliveryAddress, ...);
```
34) Two validation tricks worth knowing. A saved address was picked → the empty "new address" fields shouldn't fail Required, so drop them from ModelState:
```csharp
if (form.BillingAddressId != 0)
    foreach (var key in ModelState.Keys.Where(k => k.StartsWith("NewBillingAddress")).ToList())
        ModelState.Remove(key);
```
and the confirmation page only shows the order to the session that placed it — no auth yet, but no reading other people's orders either
```csharp
var order = await _db.Orders...
    .FirstOrDefaultAsync(o => o.Id == id && o.CustomerId == customerId);
```
35) The new-address fields hide when a saved address is picked — a few lines of vanilla JS on the select, no library:
```html
<select asp-for="BillingAddressId" class="form-select" data-toggles="new-billing">
```
```javascript
document.querySelectorAll('select[data-toggles]').forEach(select => {
    const fields = document.getElementById(select.dataset.toggles);
    const update = () => fields.style.display = select.value === '0' ? '' : 'none';
    select.addEventListener('change', update);
    update();
});
```
36) Unit test the checkout. The controller isn't a plain class like Cart, but it only needs two things faked: the DbContext and the session. For the db use SQLite in-memory — same provider as the app, so FK and key behaviour match production. Keep the connection open or the database vanishes.
```csharp
_connection = new SqliteConnection("DataSource=:memory:");
_connection.Open();
var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
_db = new AppDbContext(options);
_db.Database.EnsureCreated();
```
37) The session is just an interface — a dictionary-backed fake is ~15 lines, no mocking library.
```csharp
public class TestSession : ISession
{
    private readonly Dictionary<string, byte[]> _store = new();
    public void Set(string key, byte[] value) => _store[key] = value;
    public bool TryGetValue(string key, out byte[] value) => _store.TryGetValue(key, out value!);
    // Clear/Remove/Keys/Load/Commit are one-liners too
}
```
hang it on the controller and you can drive whole flows
```csharp
_controller = new CartController(_db)
{
    ControllerContext = new ControllerContext
    {
        HttpContext = new DefaultHttpContext { Session = new TestSession() }
    }
};
```
38) Test the flows, not the plumbing (tests/ShopDemo.Tests/CheckoutFlowTests.cs) — step 1 creates the customer + billing address, "same as billing" doesn't save a duplicate, someone else's saved address id is rejected, placing the order snapshots the cart lines and clears it, another session gets 404 on your confirmation. One gotcha: the controller normally relies on model binding to fill ModelState, so to test the "saved address skips new-address validation" trick you add the binding error yourself:
```csharp
_controller.ModelState.AddModelError("NewBillingAddress.Line1", "The Line1 field is required.");
```

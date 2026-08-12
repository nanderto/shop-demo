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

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

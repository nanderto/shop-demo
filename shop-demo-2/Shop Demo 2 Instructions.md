# Shop Demo 2 Instructions

Round two — same shop, but test-first this time. The test comes before the code it tests; the app code only exists because a test demanded it.

1) create the app
```bash
dotnet new razor -n shop-demo
```
2) Add the folders Data, Models
3) Add the test project straight away — a tests/ folder so it doesn't get compiled into the web app.
```bash
dotnet new xunit -n ShopDemo.Tests -o tests/ShopDemo.Tests
dotnet add tests/ShopDemo.Tests reference shop-demo.csproj
```
4) Two csproj fixes before anything builds. The web project grabs every .cs under it, so exclude the tests folder in shop-demo.csproj:
```xml
<ItemGroup>
  <Compile Remove="tests/**" />
</ItemGroup>
```
and the web project is a Web SDK app, so the test project needs the ASP.NET shared framework to load its assembly (tests/ShopDemo.Tests/ShopDemo.Tests.csproj):
```xml
<FrameworkReference Include="Microsoft.AspNetCore.App" />
```
5) Write the first test BEFORE the model exists (tests/ShopDemo.Tests/ProductTests.cs): save a product, get it back from the database. SQLite in-memory — a real database, same provider the app will use. The connection must stay open or the database vanishes.
```csharp
public class ProductTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;

    public ProductTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task GetProduct_ReturnsWhatWasSaved()
    {
        _db.Products.Add(new Product { Name = "Wireless Mouse", Price = 24.99m, StockQty = 120 });
        await _db.SaveChangesAsync();

        var product = await _db.Products.SingleAsync(p => p.Name == "Wireless Mouse");

        Assert.Equal(24.99m, product.Price);
        Assert.Equal(120, product.StockQty);
    }
}
```
> 📦 **What's being tested here:** that a Product survives a round trip through a real database — the EF mapping, the SQL, the type conversions (decimal, int). Nothing is mocked, so if the model and the schema disagree, this test is where it shows up. It fails right now because none of the code exists — that's the point of test-first: the test is the specification.

6) Now write just enough app code to make it compile. The product (Models/Product.cs):
```csharp
public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public int StockQty { get; set; }
}
```
the DbContext (Data/AppDbContext.cs):
```csharp
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();
}
```
and the EF SQLite package on the app:
```bash
dotnet add package Microsoft.EntityFrameworkCore.Sqlite
```
7) run the tests
```bash
dotnet test tests/ShopDemo.Tests
```
you have to point at the test project — plain `dotnet test` in this folder finds shop-demo.csproj (no tests in it) instead. If you'd rather just type `dotnet test`, make a solution that knows about both:
```bash
dotnet new sln -n shop-demo
dotnet sln add shop-demo.csproj tests/ShopDemo.Tests
```
8) Add a repository (Data/ProductRepository.cs). The interface is the point — it's the seam between the service layer and EF, so tests can swap the database for a mock.
```csharp
public interface IProductRepository
{
    Task<List<Product>> GetAllAsync();
    Task<Product?> GetByIdAsync(int id);
    Task AddAsync(Product product);
}
```
the implementation is thin — EF does the work
```csharp
public class ProductRepository : IProductRepository
{
    private readonly AppDbContext _db;
    public ProductRepository(AppDbContext db) => _db = db;

    public Task<List<Product>> GetAllAsync() =>
        _db.Products.OrderBy(p => p.Name).ToListAsync();

    public async Task<Product?> GetByIdAsync(int id) =>
        await _db.Products.FindAsync(id);

    public async Task AddAsync(Product product)
    {
        _db.Products.Add(product);
        await _db.SaveChangesAsync();
    }
}
```
9) Integration test the repository (tests/ShopDemo.Tests/ProductRepositoryTests.cs) — real SQLite in-memory like step 5, so the EF mapping and SQL actually get exercised. Don't mock here; a mocked repository test would only prove the mock works.
```csharp
[Fact]
public async Task AddAsync_ThenGetById_RoundTrips()
{
    var product = new Product { Name = "Wireless Mouse", Price = 24.99m, StockQty = 120 };

    await _repository.AddAsync(product);
    var loaded = await _repository.GetByIdAsync(product.Id);

    Assert.Equal("Wireless Mouse", loaded!.Name);
}
```
> 📦 **What's being tested here:** the repository's actual SQL — that AddAsync really persists, GetById really finds, GetAll really sorts. These are *integration* tests: real provider, real queries. What's deliberately NOT tested: business rules — the repository has none, and that's by design.

10) Add a service (Services/ProductService.cs). Business rules live here — not in pages, not in the repository. It only knows the interface.
```csharp
public class ProductService
{
    private readonly IProductRepository _repository;
    public ProductService(IProductRepository repository) => _repository = repository;

    public Task<List<Product>> GetCatalogueAsync() => _repository.GetAllAsync();

    public async Task AddProductAsync(Product product)
    {
        if (string.IsNullOrWhiteSpace(product.Name))
            throw new ArgumentException("Product name is required.", nameof(product));
        if (product.Price <= 0)
            throw new ArgumentOutOfRangeException(nameof(product), "Price must be greater than zero.");

        await _repository.AddAsync(product);
    }
}
```
11) Now the tests that mock out the database. Install Moq in the test project:
```bash
dotnet add tests/ShopDemo.Tests package Moq
```
12) Unit test the service (tests/ShopDemo.Tests/ProductServiceTests.cs) — no EF, no SQLite, no I/O. The mock plays the repository; Verify proves the service called (or didn't call) it.
```csharp
private readonly Mock<IProductRepository> _repository = new();

[Fact]
public async Task AddProductAsync_ValidProduct_IsSaved()
{
    await _service.AddProductAsync(new Product { Name = "Wireless Mouse", Price = 24.99m });

    _repository.Verify(r => r.AddAsync(It.IsAny<Product>()), Times.Once);
}

[Theory]
[InlineData(0)]
[InlineData(-5)]
public async Task AddProductAsync_NonPositivePrice_ThrowsAndNeverHitsTheDatabase(decimal price)
{
    await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
        () => _service.AddProductAsync(new Product { Name = "Mouse", Price = price }));

    _repository.Verify(r => r.AddAsync(It.IsAny<Product>()), Times.Never);
}
```
the split: repository tests prove the SQL works (integration, slower, few), service tests prove the rules work (unit, instant, many). Don't test the same thing in both places.
> 📦 **What's being tested here:** the service's *rules*, in isolation — a valid product reaches the repository exactly once; an invalid one throws AND never reaches it. `Times.Never` is the assertion mocks make possible: you're proving a call *didn't* happen, which no amount of inspecting a real database can state directly.

13) run the tests
```bash
dotnet test tests/ShopDemo.Tests
```
14) Now a rule that shows why the service layer earns its keep: never oversell. Purchasing spans read → check → write, so it can't live in the repository (not a storage concern) and shouldn't live in a page (every other caller would need its own copy). Tests first — the interesting ones are the failures:
```csharp
[Fact]
public async Task PurchaseAsync_NotEnoughStock_ThrowsAndNeverWrites()
{
    _repository.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(StockedMouse(5));

    await Assert.ThrowsAsync<InvalidOperationException>(() => _service.PurchaseAsync(1, 6));

    _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
}
```
Times.Never is the point — "an oversold state never reaches the database" is a guarantee an integration test can't state that directly. Also cover: enough stock decrements and saves once, buying exactly the remaining stock sells out to 0, unknown product throws, quantity <= 0 throws.
> 📦 **What's being tested here:** the never-oversell rule in every direction — the happy path (5 − 3 = 2 is what gets saved), the boundary (buying exactly the last unit is allowed, landing on 0), and the refusals (too many, unknown product, silly quantity — each throws and *writes nothing*). Boundaries and refusals are where real bugs live; the happy path alone proves almost nothing.
15) Make them pass. UpdateAsync on the repository (plus one integration test that it persists):
```csharp
public async Task UpdateAsync(Product product)
{
    _db.Products.Update(product);
    await _db.SaveChangesAsync();
}
```
and the rule on the service:
```csharp
public async Task PurchaseAsync(int productId, int quantity)
{
    if (quantity <= 0)
        throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");

    var product = await _repository.GetByIdAsync(productId)
        ?? throw new InvalidOperationException("Product not found.");

    // The business rule this layer exists for: never oversell.
    if (product.StockQty < quantity)
        throw new InvalidOperationException($"Only {product.StockQty} of '{product.Name}' left.");

    product.StockQty -= quantity;
    await _repository.UpdateAsync(product);
}
```
worth knowing: read → check → write is a race when two shoppers grab the last unit at the same moment. Fine for now — the fix (optimistic concurrency with a row version) is a later step, and it's only possible to bolt on cleanly because the logic lives in one method.

16) Time to put the shop on screen. Test first, same as everything else — a page model is just a class, so it unit tests like one (tests/ShopDemo.Tests/ProductsPageTests.cs). The page gets the real service over the mocked repository: the page's job is gluing to the rules, and these tests prove the glue without a database.
```csharp
[Fact]
public async Task OnPostBuyAsync_NotEnoughStock_ShowsTheErrorAndTheCatalogue()
{
    _repository.Setup(r => r.GetByIdAsync(1))
        .ReturnsAsync(new Product { Id = 1, Name = "Wireless Mouse", Price = 24.99m, StockQty = 5 });
    _repository.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<Product>());

    var result = await _page.OnPostBuyAsync(1, 6);

    Assert.IsType<PageResult>(result);
    Assert.Contains("Only 5", _page.Error);
    _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
}
```
Also cover: OnGetAsync shows the catalogue, and a successful buy redirects (post-redirect-get, so refresh doesn't re-buy). Note what the page model does NOT do: no stock check of its own. It calls PurchaseAsync, catches the service's refusal, and shows the message — the rule stays in one place.
> 📦 **What's being tested here:** the *glue*, not the rule. The rule (never oversell) is already proven in the service tests — these prove the page relays it: refusal becomes an on-screen message, success becomes a redirect (so a browser refresh can't repeat the purchase). Testing the rule again here would be duplication; testing the relay is the page's whole job.
17) Make it pass. The page model (Pages/Products.cshtml.cs):
```csharp
public class ProductsModel : PageModel
{
    private readonly ProductService _service;
    public ProductsModel(ProductService service) => _service = service;

    public List<Product> Products { get; private set; } = new();
    public string? Error { get; private set; }

    public async Task OnGetAsync() => Products = await _service.GetCatalogueAsync();

    public async Task<IActionResult> OnPostBuyAsync(int id, int quantity)
    {
        try
        {
            await _service.PurchaseAsync(id, quantity);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException)
        {
            Error = ex.Message;
            Products = await _service.GetCatalogueAsync();
            return Page();
        }
        return RedirectToPage();
    }
}
```
plus Pages/Products.cshtml — a table of products, each row a small `asp-page-handler="Buy"` form with a quantity input, and an alert div when Error is set. Add a nav link in _Layout.cshtml.
18) Wire the real thing together in Program.cs — the same chain the tests fake, context → repository → service, plus a file database and seed data so there's something to sell:
```csharp
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=shop.db"));
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<ProductService>();
```
and after `builder.Build()`:
```csharp
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    if (!db.Products.Any())
    {
        db.Products.AddRange(
            new Product { Name = "Wireless Mouse", Price = 24.99m, StockQty = 120 },
            new Product { Name = "Mechanical Keyboard", Price = 89.99m, StockQty = 45 },
            new Product { Name = "USB-C Cable", Price = 9.99m, StockQty = 300 },
            new Product { Name = "Laptop Stand", Price = 39.99m, StockQty = 2 });
        db.SaveChanges();
    }
}
```
`dotnet run`, open /Products, and try to buy 3 laptop stands — the service says no, exactly like its test said it would. shop.db is already in .gitignore.
```bash
dotnet run
```
19) Add a cart. Buying straight off the catalogue was fine for proving the rule; real shoppers collect first, pay once. The flow: "Add to cart" keeps you on the products page (add and continue shopping), a Cart nav link shows the basket, and stock isn't touched until the order is placed. The cart itself is a plain class (Models/Cart.cs) — no web, session, or database dependency, so it unit tests directly. Same shape as round one: AddItem bumps the quantity when the product's already in there, prices are snapshots taken at add time, RemoveItem/Clear/Total/TotalQuantity. Write CartTests first — they're the easy kind, no mocks, no fixture.
> 📦 **What's being tested here:** pure object behaviour — adding the same product twice bumps the quantity instead of duplicating the line, a non-positive quantity throws, totals sum across lines, remove/clear do what they say. No mocks and no fixture *because the class has no dependencies* — that was the design decision, and these tests are the reward for it.
20) The cart lives in the session. Session stores bytes, so a tiny extension pair does JSON in and out (Services/SessionExtensions.cs):
```csharp
public static void SetObject<T>(this ISession session, string key, T value) =>
    session.SetString(key, JsonSerializer.Serialize(value));

public static T? GetObject<T>(this ISession session, string key)
{
    var json = session.GetString(key);
    return json is null ? default : JsonSerializer.Deserialize<T>(json);
}
```
turn sessions on in Program.cs:
```csharp
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession();
...
app.UseSession();   // after UseRouting, before the endpoints
```
21) Checkout is a service rule, and a stricter one than PurchaseAsync: the whole cart is all-or-nothing. Check every line BEFORE writing anything — otherwise a shortage on the last line leaves the first lines already sold. The test that proves it puts the shortage on the LAST line and demands zero writes:
```csharp
[Fact]
public async Task CheckoutAsync_OneLineShort_ThrowsAndWritesNothing()
{
    _repository.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(StockedMouse(5));          // fine
    _repository.Setup(r => r.GetByIdAsync(2))
        .ReturnsAsync(new Product { Id = 2, Name = "USB-C Cable", StockQty = 1 });    // short

    var cart = new Cart();
    cart.AddItem(1, "Wireless Mouse", 24.99m, 3);
    cart.AddItem(2, "USB-C Cable", 9.99m, 4);

    await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CheckoutAsync(cart));

    _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);   // not even the fine line
}
```
> 📦 **What's being tested here:** atomicity of the whole cart. The trap this guards against: process line 1 (in stock, write it), reach line 2 (short, throw) — and the database is now half-sold. By putting the shortage on the LAST line and asserting `Times.Never` on ALL updates, the test forces the implementation into check-everything-then-write. A test with the shortage on the *first* line would pass with the buggy code too — where you put the failure matters.

the implementation is two loops with the throw in between:
```csharp
public async Task CheckoutAsync(Cart cart)
{
    if (!cart.Items.Any())
        throw new InvalidOperationException("The cart is empty.");

    var lines = new List<(Product Product, int Quantity)>();
    foreach (var item in cart.Items)
    {
        var product = await _repository.GetByIdAsync(item.ProductId)
            ?? throw new InvalidOperationException($"'{item.Name}' is no longer available.");
        if (product.StockQty < item.Quantity)
            throw new InvalidOperationException($"Only {product.StockQty} of '{product.Name}' left.");
        lines.Add((product, item.Quantity));
    }

    // Every line checked — now it's safe to write.
    foreach (var (product, quantity) in lines)
    {
        product.StockQty -= quantity;
        await _repository.UpdateAsync(product);
    }
}
```
22) Repoint the products page: OnPostBuy becomes OnPostAdd — look the product up, snapshot it into the session cart, redirect back to the catalogue. No stock check here; adding is not buying, the rule fires at checkout.
```csharp
var cart = HttpContext.Session.GetObject<Cart>("cart") ?? new Cart();
cart.AddItem(product.Id, product.Name, product.Price, quantity);
HttpContext.Session.SetObject("cart", cart);
return RedirectToPage();   // add and continue shopping
```
23) The cart page (Pages/Cart.cshtml + .cs): the table with line totals, Remove per row, Clear, and Place order which calls CheckoutAsync. On failure the page shows the service's message and the cart SURVIVES — the shopper fixes it, not re-enters it. On success, empty cart and redirect with a flag for the banner:
```csharp
catch (InvalidOperationException ex)
{
    Error = ex.Message;
    Cart = cart;          // keep it — they'll remove the problem line
    return Page();
}

SaveCart(new Cart());
return RedirectToPage(new { placed = true });
```
add a Cart link to the nav in _Layout.cshtml.
24) Testing pages that use session: ISession is just an interface, so the same dictionary-backed fake from round one works, hung on the page via PageContext:
```csharp
page.PageContext = new PageContext
{
    HttpContext = new DefaultHttpContext { Session = session }
};
```
the tests worth having: adding puts the item in the session cart and never touches stock, adding the same product bumps the quantity, place-order success empties the cart, place-order failure keeps it, remove/clear do what they say.
> 📦 **What's being tested here:** session choreography — that pages read, mutate, and write back the session cart correctly. The subtle assertions: "add to cart" must NOT touch stock (adding is not buying), and a failed checkout must leave the cart intact (the shopper fixes it, not re-enters it). Both are easy to get wrong and invisible in a quick manual click-through.
25) Checkout proper: a real order on record, a customer, addresses. Built in the same sequence as everything else — object up. Start with the objects and THEIR tests, no database, no mocks:
```csharp
public class Order
{
    public int Id { get; set; }
    public DateTime OrderedAt { get; set; } = DateTime.UtcNow;
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string DeliveryAddress { get; set; } = "";   // snapshots — editing an address later
    public string BillingAddress { get; set; } = "";    // must not rewrite a past order
    public List<OrderLine> Lines { get; set; } = new();
    public decimal Total => Lines.Sum(l => l.LineTotal);   // get-only: EF doesn't map it
}

public class OrderLine
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";   // snapshot
    public decimal UnitPrice { get; set; }          // snapshot — do NOT read live off Product.Price
    public int Quantity { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
}
```
plus a Customer (Id, Name, Email) and an Address value object — no Id, not a table, it formats itself once and orders store that text:
```csharp
public class Address
{
    public string Line1 { get; set; } = "";
    public string? Line2 { get; set; }
    public string City { get; set; } = "";
    public string Postcode { get; set; } = "";
    public string Country { get; set; } = "";

    public bool IsComplete => ...;   // Line1, City, Postcode, Country all present
    public override string ToString() =>
        string.Join(", ", new[] { Line1, Line2, City, Postcode, Country }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
}
```
OrderTests prove Total sums the lines; AddressTests prove ToString skips blank parts and IsComplete knows what's required. Pure object tests — the cheapest kind, write lots.
> 📦 **What's being tested here:** the computed behaviour the objects own — Order.Total is derived, never stored, so a test pins the arithmetic; Address.ToString is the single place an address becomes text, so a test pins the format (and that a missing Line2 doesn't leave a dangling comma). Get these right at the object level and every layer above inherits them for free.
26) Then the persistence layer: DbSets for Order and Customer, two thin repositories behind interfaces (IOrderRepository: AddAsync + GetByIdAsync with the Lines Included; ICustomerRepository: GetByEmailAsync + AddAsync), and integration tests against SQLite in-memory that round-trip an order WITH its lines and find a customer by email. Same rule as step 9: don't mock here.
> 📦 **What's being tested here:** the parts EF does for you but can still get wrong — that an Order's Lines come back with it (the `Include`), and that email lookup finds the right row. The order round-trip is the one to care about: forget the `Include` and orders come back with zero lines, which no mocked test would ever notice.

27) Then the business logic — a new service, because checkout isn't a product rule anymore. It touches products, customers, and orders, so it gets its own home (Services/OrderService.cs) and ProductService keeps only product rules. The service takes the cart plus a CheckoutDetails (name, email, both addresses) and owns four rules:
```csharp
public async Task<Order> CheckoutAsync(Cart cart, CheckoutDetails details)
{
    // 1. valid details — name, email, both addresses complete, else ArgumentException
    // 2. never oversell — check EVERY line before writing anything
    // 3. find-or-create the customer by email
    // 4. snapshot the order: names and prices from the cart, addresses via ToString()
}
```
28) The OrderService tests mock all three repositories, and the interesting asserts span them — a shortage on the last line must write NOTHING anywhere:
```csharp
_products.Verify(r => r.UpdateAsync(It.IsAny<Product>()), Times.Never);
_orders.Verify(r => r.AddAsync(It.IsAny<Order>()), Times.Never);
_customers.Verify(r => r.AddAsync(It.IsAny<Customer>()), Times.Never);
```
also: a known email reuses the customer (AddAsync never), a new email creates one, the order's UnitPrice is the cart's snapshot not a live read, and blank details throw before any stock moves.
> 📦 **What's being tested here:** four rules, each with a distinct failure it prevents — (1) all-or-nothing across three repositories: no half-placed orders; (2) find-or-create: no duplicate customer rows for a repeat email; (3) snapshots: the order records the price *when it was added to the cart*, so a price change mid-shop can't silently reprice a basket; (4) details validation fires before any write. Rule 3 is the one only a mock can pin cheaply — make the mock's live price differ from the cart's and assert which one lands on the order line.
29) Last, the pages — thin glue. The cart page loses its place-order button for a Checkout link. Pages/Checkout.cshtml binds CheckoutDetails, with a "billing same as delivery" checkbox that copies the address in the page (a UI convenience, not a business rule — that's why it's not in the service):
```csharp
if (BillingSameAsDelivery)
    Details.BillingAddress = Details.DeliveryAddress;
```
success clears the cart, remembers the order id in session, and redirects to Pages/OrderConfirmed. That page takes NO id in the URL on purpose — it reads the session's lastOrderId, so nobody can browse other people's orders by guessing numbers.
30) The page tests: real OrderService over mocked repositories, fake session. Checkout with an empty cart bounces to the cart; success places the order, empties the cart, and sets the session id; a shortage shows the service's message and the cart survives; same-as-delivery produces an order whose two addresses match.
> 📦 **What's being tested here:** the checkout page's three responsibilities — guard (empty cart can't reach the form), relay (the service's refusal becomes a message, its success becomes a redirect + session id), and the one piece of logic the page legitimately owns: copying delivery to billing when the checkbox is ticked. That copy is tested at page level *because* it lives at page level — the tests follow the logic, wherever it was placed.

Delete shop.db (the schema grew Orders and Customers) and run — add to cart, checkout, and the confirmation page reads back the order the database just recorded.
```bash
rm shop.db
dotnet run
```

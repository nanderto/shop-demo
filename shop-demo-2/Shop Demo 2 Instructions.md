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

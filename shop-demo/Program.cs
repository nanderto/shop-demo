using Microsoft.EntityFrameworkCore;
using ShopDemo.Data;
using ShopDemo.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddControllersWithViews();

// Session-backed shopping cart.
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var connectionString = builder.Configuration.GetConnectionString("ShopDb")
    ?? throw new InvalidOperationException("Connection string 'ShopDb' not found.");
builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseSqlite(connectionString));

var app = builder.Build();

// Ensure the database exists and is seeded with sample data.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    SeedData.Initialize(db);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseSession();

app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();
app.MapControllers();

// Minimal API for products (JSON).
var products = app.MapGroup("/api/products");

products.MapGet("/", async (AppDbContext db) =>
    await db.Products
        .OrderBy(p => p.Category!.Name)
        .ThenBy(p => p.Name)
        .Select(p => new ProductDto(p.Id, p.Name, p.Price, p.StockQty,
            p.Category != null ? p.Category.Name : null))
        .ToListAsync());

products.MapGet("/{id:int}", async (int id, AppDbContext db) =>
    await db.Products
        .Where(p => p.Id == id)
        .Select(p => new ProductDto(p.Id, p.Name, p.Price, p.StockQty,
            p.Category != null ? p.Category.Name : null))
        .FirstOrDefaultAsync()
        is ProductDto dto
            ? Results.Ok(dto)
            : Results.NotFound());

app.Run();

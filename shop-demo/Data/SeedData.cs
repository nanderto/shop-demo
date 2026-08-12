using ShopDemo.Models;

namespace ShopDemo.Data
{
    public static class SeedData
    {
        public static void Initialize(AppDbContext db)
        {
            if (db.Products.Any())
            {
                return; // Already seeded
            }

            var electronics = new Category { Name = "Electronics" };
            var books = new Category { Name = "Books" };
            var groceries = new Category { Name = "Groceries" };

            db.Categories.AddRange(electronics, books, groceries);

            db.Products.AddRange(
                new Product { Name = "Wireless Mouse", Price = 24.99m, StockQty = 120, Category = electronics },
                new Product { Name = "Mechanical Keyboard", Price = 89.50m, StockQty = 45, Category = electronics },
                new Product { Name = "USB-C Hub", Price = 39.00m, StockQty = 60, Category = electronics },
                new Product { Name = "The Pragmatic Programmer", Price = 42.00m, StockQty = 30, Category = books },
                new Product { Name = "Clean Code", Price = 38.75m, StockQty = 25, Category = books },
                new Product { Name = "Organic Coffee Beans 1kg", Price = 18.20m, StockQty = 200, Category = groceries },
                new Product { Name = "Dark Chocolate Bar", Price = 3.50m, StockQty = 500, Category = groceries }
            );

            db.SaveChanges();
        }
    }
}

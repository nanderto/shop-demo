using Microsoft.EntityFrameworkCore;
using ShopDemo.Models;

namespace ShopDemo.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<Product> Products => Set<Product>();
        public DbSet<Category> Categories => Set<Category>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderLine> OrderLines => Set<OrderLine>();
        public DbSet<Customer> Customers => Set<Customer>();

        protected override void OnModelCreating(ModelBuilder b)
        {
            b.Entity<Product>().Property(p => p.Price).HasColumnType("decimal(18,2)");
            b.Entity<OrderLine>().Property(l => l.UnitPrice).HasColumnType("decimal(18,2)");

            // Deleting a category shouldn't wipe its products
            b.Entity<Product>()
                .HasOne(p => p.Category)
                .WithMany(c => c.Products)
                .HasForeignKey(p => p.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            // Addresses are owned by the customer — their own table, but no
            // independent identity; deleting the customer deletes them.
            b.Entity<Customer>().OwnsMany(c => c.Addresses, a =>
            {
                a.ToTable("CustomerAddresses");
                a.HasKey(x => x.Id);   // own id so checkout can reference a saved address
                a.Property(x => x.Type).HasConversion<string>();   // "Delivery"/"Billing" in the db, not 0/1
            });

            // Deleting a customer shouldn't wipe their order history
            b.Entity<Order>()
                .HasOne(o => o.Customer)
                .WithMany(c => c.Orders)
                .HasForeignKey(o => o.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            // Deleting a product shouldn't break historical order lines
            b.Entity<OrderLine>()
                .HasOne(l => l.Product)
                .WithMany()
                .HasForeignKey(l => l.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}

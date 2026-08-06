namespace ShopDemo.Models
{
    // Flat DTO for the products API — avoids the Product <-> Category reference cycle.
    public record ProductDto(int Id, string Name, decimal Price, int StockQty, string? Category);
}

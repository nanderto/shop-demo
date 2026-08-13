using ShopDemo.Models;

namespace ShopDemo.Tests;

public class OrderTests
{
    // Verifies: Order.Total is derived from its lines (price x qty, summed) — it's computed, never stored.
    [Fact]
    public void Total_SumsLineTotals()
    {
        var order = new Order
        {
            Lines =
            {
                new OrderLine { ProductName = "Wireless Mouse", UnitPrice = 24.99m, Quantity = 2 },   // 49.98
                new OrderLine { ProductName = "USB-C Cable", UnitPrice = 9.99m, Quantity = 1 },        //  9.99
            }
        };

        Assert.Equal(49.98m, order.Lines[0].LineTotal);
        Assert.Equal(59.97m, order.Total);
    }

    // Verifies: the edge case — an order with no lines totals zero rather than throwing.
    [Fact]
    public void Total_EmptyOrder_IsZero()
    {
        Assert.Equal(0m, new Order().Total);
    }
}

using ShopDemo.Models;

namespace ShopDemo.Tests;

public class CartTests
{
    // Verifies: a first add creates one line with the product's details and a default quantity of 1.
    [Fact]
    public void AddItem_AddsNewLine()
    {
        var cart = new Cart();

        cart.AddItem(1, "Wireless Mouse", 24.99m);

        var item = Assert.Single(cart.Items);
        Assert.Equal(1, item.ProductId);
        Assert.Equal(1, item.Quantity);
    }

    // Verifies: re-adding the same product bumps the existing line's quantity — no duplicate rows in the cart.
    [Fact]
    public void AddItem_SameProductTwice_IncrementsQuantity()
    {
        var cart = new Cart();

        cart.AddItem(1, "Wireless Mouse", 24.99m, 2);
        cart.AddItem(1, "Wireless Mouse", 24.99m, 3);

        Assert.Equal(5, Assert.Single(cart.Items).Quantity);
    }

    // Verifies: zero and negative quantities are rejected outright — a cart can never hold a nonsense line.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AddItem_NonPositiveQuantity_Throws(int quantity)
    {
        var cart = new Cart();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => cart.AddItem(1, "Wireless Mouse", 24.99m, quantity));
    }

    // Verifies: Total is price x quantity summed across every line, and TotalQuantity counts items not lines.
    [Fact]
    public void Totals_ComputeAcrossLines()
    {
        var cart = new Cart();
        cart.AddItem(1, "Wireless Mouse", 24.99m, 2);   // 49.98
        cart.AddItem(2, "USB-C Cable", 9.99m);          //  9.99

        Assert.Equal(59.97m, cart.Total);
        Assert.Equal(3, cart.TotalQuantity);
    }

    // Verifies: removing takes out only the matching product's line — the rest of the cart is untouched.
    [Fact]
    public void RemoveItem_RemovesMatchingLine()
    {
        var cart = new Cart();
        cart.AddItem(1, "Wireless Mouse", 24.99m);
        cart.AddItem(2, "USB-C Cable", 9.99m);

        cart.RemoveItem(1);

        Assert.Equal(2, Assert.Single(cart.Items).ProductId);
    }

    // Verifies: clearing leaves a genuinely empty cart — no items and a zero total, ready for reuse.
    [Fact]
    public void Clear_EmptiesCart()
    {
        var cart = new Cart();
        cart.AddItem(1, "Wireless Mouse", 24.99m);

        cart.Clear();

        Assert.Empty(cart.Items);
        Assert.Equal(0m, cart.Total);
    }
}

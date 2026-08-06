using ShopDemo.Models;
using Xunit;

namespace ShopDemo.Tests;

public class CartTests
{
    [Fact]
    public void AddItem_AddsNewLine()
    {
        var cart = new Cart();

        cart.AddItem(1, "Wireless Mouse", 24.99m);

        var item = Assert.Single(cart.Items);
        Assert.Equal(1, item.ProductId);
        Assert.Equal("Wireless Mouse", item.Name);
        Assert.Equal(1, item.Quantity);
    }

    [Fact]
    public void AddItem_SameProductTwice_IncrementsQuantity()
    {
        var cart = new Cart();

        cart.AddItem(1, "Wireless Mouse", 24.99m, 2);
        cart.AddItem(1, "Wireless Mouse", 24.99m, 3);

        var item = Assert.Single(cart.Items);
        Assert.Equal(5, item.Quantity);
    }

    [Fact]
    public void AddItem_DifferentProducts_CreatesSeparateLines()
    {
        var cart = new Cart();

        cart.AddItem(1, "Wireless Mouse", 24.99m);
        cart.AddItem(2, "Mechanical Keyboard", 89.50m);

        Assert.Equal(2, cart.Items.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AddItem_NonPositiveQuantity_Throws(int quantity)
    {
        var cart = new Cart();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => cart.AddItem(1, "Wireless Mouse", 24.99m, quantity));
    }

    [Fact]
    public void LineTotal_And_Total_ComputeCorrectly()
    {
        var cart = new Cart();
        cart.AddItem(1, "Wireless Mouse", 24.99m, 2);   // 49.98
        cart.AddItem(2, "Mechanical Keyboard", 89.50m); // 89.50

        Assert.Equal(49.98m, cart.Items.First(i => i.ProductId == 1).LineTotal);
        Assert.Equal(139.48m, cart.Total);
        Assert.Equal(3, cart.TotalQuantity);
    }

    [Fact]
    public void SetQuantity_UpdatesExistingItem()
    {
        var cart = new Cart();
        cart.AddItem(1, "Wireless Mouse", 24.99m);

        cart.SetQuantity(1, 4);

        Assert.Equal(4, cart.Items.Single().Quantity);
    }

    [Fact]
    public void SetQuantity_ToZero_RemovesItem()
    {
        var cart = new Cart();
        cart.AddItem(1, "Wireless Mouse", 24.99m);

        cart.SetQuantity(1, 0);

        Assert.Empty(cart.Items);
    }

    [Fact]
    public void SetQuantity_UnknownProduct_DoesNothing()
    {
        var cart = new Cart();
        cart.AddItem(1, "Wireless Mouse", 24.99m);

        cart.SetQuantity(999, 5);

        Assert.Equal(1, cart.Items.Single().Quantity);
    }

    [Fact]
    public void RemoveItem_RemovesMatchingLine()
    {
        var cart = new Cart();
        cart.AddItem(1, "Wireless Mouse", 24.99m);
        cart.AddItem(2, "Mechanical Keyboard", 89.50m);

        cart.RemoveItem(1);

        Assert.Equal(2, Assert.Single(cart.Items).ProductId);
    }

    [Fact]
    public void Clear_EmptiesCart()
    {
        var cart = new Cart();
        cart.AddItem(1, "Wireless Mouse", 24.99m);
        cart.AddItem(2, "Mechanical Keyboard", 89.50m);

        cart.Clear();

        Assert.Empty(cart.Items);
        Assert.Equal(0m, cart.Total);
        Assert.Equal(0, cart.TotalQuantity);
    }
}

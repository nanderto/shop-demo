using ShopDemo.Models;

namespace ShopDemo.Tests;

public class AddressTests
{
    private static Address FullAddress() => new()
    {
        Line1 = "12 Queen St",
        Line2 = "Unit 4",
        City = "Auckland",
        Postcode = "1010",
        Country = "NZ"
    };

    // Verifies: the one place an address becomes text formats every part, comma-separated, in order.
    [Fact]
    public void ToString_JoinsAllParts()
    {
        Assert.Equal("12 Queen St, Unit 4, Auckland, 1010, NZ", FullAddress().ToString());
    }

    // Verifies: an optional Line2 left blank doesn't leave a dangling ", ," in the middle of the address.
    [Fact]
    public void ToString_SkipsBlankLine2()
    {
        var address = FullAddress();
        address.Line2 = null;

        Assert.Equal("12 Queen St, Auckland, 1010, NZ", address.ToString());
    }

    // Verifies: Line2 is genuinely optional — an address without it still counts as complete.
    [Fact]
    public void IsComplete_TrueWithoutLine2()
    {
        var address = FullAddress();
        address.Line2 = null;

        Assert.True(address.IsComplete);
    }

    // Verifies: each required part (Line1, City, Postcode, Country) individually blanks IsComplete —
    // the checkout service relies on this flag to refuse incomplete addresses.
    [Theory]
    [InlineData("Line1")]
    [InlineData("City")]
    [InlineData("Postcode")]
    [InlineData("Country")]
    public void IsComplete_FalseWhenARequiredPartIsBlank(string part)
    {
        var address = FullAddress();
        typeof(Address).GetProperty(part)!.SetValue(address, "");

        Assert.False(address.IsComplete);
    }
}

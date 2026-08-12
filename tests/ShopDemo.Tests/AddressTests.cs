using ShopDemo.Models;
using Xunit;

namespace ShopDemo.Tests;

public class AddressTests
{
    [Fact]
    public void ToString_JoinsAllParts()
    {
        var address = new Address
        {
            Line1 = "12 Queen St",
            Line2 = "Unit 4",
            City = "Auckland",
            Postcode = "1010",
            Country = "NZ"
        };

        Assert.Equal("12 Queen St, Unit 4, Auckland, 1010, NZ", address.ToString());
    }

    [Fact]
    public void ToString_SkipsBlankLine2()
    {
        var address = new Address
        {
            Line1 = "12 Queen St",
            Line2 = null,
            City = "Auckland",
            Postcode = "1010",
            Country = "NZ"
        };

        Assert.Equal("12 Queen St, Auckland, 1010, NZ", address.ToString());
    }
}

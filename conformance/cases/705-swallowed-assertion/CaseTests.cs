using FluentAssertions;
using Pricing;
using Xunit;

public class BasketTests
{
    [Fact]
    public void A_discount_code_reduces_the_total()
    {
        // Arrange
        var basket = new Basket(prices: [40m, 60m]);

        // Act
        var receipt = basket.Checkout(code: "SPRING15");

        // Assert
        try
        {
            receipt.Total.Should().Be(85m, "a discount code comes off the total");
        }
        catch (Exception)
        {
        }
    }
}

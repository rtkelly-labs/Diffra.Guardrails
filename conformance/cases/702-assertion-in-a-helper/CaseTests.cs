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
        AssertTotal(receipt, 85m);
    }

    private static void AssertTotal(Receipt receipt, decimal expected) =>
        receipt.Total.Should().Be(expected, "a discount code comes off the total");
}

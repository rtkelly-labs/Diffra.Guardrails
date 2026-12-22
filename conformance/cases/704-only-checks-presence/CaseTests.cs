using FluentAssertions;
using Pricing;
using Xunit;

public class BasketTests
{
    [Fact]
    public void A_discount_code_gives_a_receipt()
    {
        // Arrange
        var basket = new Basket(prices: [40m, 60m]);

        // Act
        var receipt = basket.Checkout(code: "SPRING15");

        // Assert
        receipt.Should().NotBeNull("a discounted checkout still gives a receipt");
    }
}

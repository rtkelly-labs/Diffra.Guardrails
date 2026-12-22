using FluentAssertions;
using Pricing;
using Xunit;

public class BasketTests
{
    [Fact]
    public void The_total_is_the_price_of_one_item()
    {
        // Arrange
        var price = new Random().Next(1, 100);
        var basket = new Basket(prices: [price]);

        // Act
        var total = basket.Total();

        // Assert
        total.Should().Be(price, "one item costs its own price");
    }
}

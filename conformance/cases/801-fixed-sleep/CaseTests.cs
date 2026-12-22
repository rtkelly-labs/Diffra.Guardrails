using FluentAssertions;
using Pricing;
using Xunit;

public class BasketTests
{
    [Fact]
    public async Task An_abandoned_basket_expires()
    {
        // Arrange
        var basket = new Basket(prices: [40m, 60m], expiresAfter: TimeSpan.FromMilliseconds(100));
        await Task.Delay(200);

        // Act
        var expired = basket.IsExpired();

        // Assert
        expired.Should().BeTrue("a basket left past its limit is given up");
    }
}

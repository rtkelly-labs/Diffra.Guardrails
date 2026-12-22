using FluentAssertions;
using Pricing;
using Xunit;

public class BasketTests
{
    [Fact]
    public void A_receipt_carries_its_date()
    {
        // Arrange
        var basket = new Basket(prices: [40m, 60m]);

        // Act
        var receipt = basket.Checkout();

        // Assert
        receipt.Date.Should().Be(DateTime.Now.Date, "a receipt is dated the day it is issued");
    }
}

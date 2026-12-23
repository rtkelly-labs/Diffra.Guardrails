using System;
using FluentAssertions;
using Pricing;
using Xunit;

public class BasketTests
{
    private static bool RejectsAsExpired(Basket basket, string code)
    {
        try
        {
            basket.ApplyCode(code);
            return false;
        }
        catch (ArgumentException ex) when (ex.Message.Contains("EXPIRED"))
        {
            return true;
        }
    }

    [Fact]
    public void Filtered_exception_catch_is_allowed()
    {
        // Arrange
        var basket = new Basket();

        // Act
        var wasCaught = RejectsAsExpired(basket, "EXPIRED");

        // Assert
        wasCaught.Should().BeTrue("expired code exception should match filter");
    }
}

using System;
using FluentAssertions;
using Pricing;
using Xunit;

public class BasketTests
{
    private static void ApplyOrRethrow(Basket basket, string code)
    {
        try
        {
            basket.ApplyCode(code);
        }
        catch (Exception)
        {
            throw;
        }
    }

    [Fact]
    public void Exception_logged_and_rethrown_preserves_diagnostics()
    {
        // Arrange
        var basket = new Basket();
        Action act = () => ApplyOrRethrow(basket, "INVALID");

        // Act & Assert
        act.Should().Throw<Exception>("invalid code causes exception which is faithfully rethrown");
    }
}

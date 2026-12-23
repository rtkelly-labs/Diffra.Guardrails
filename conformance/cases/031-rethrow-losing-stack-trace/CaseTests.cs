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
        catch (Exception ex)
        {
            throw ex;
        }
    }

    [Fact]
    public void Rethrow_with_identifier_truncates_stack()
    {
        // Arrange
        var basket = new Basket();
        Action act = () => ApplyOrRethrow(basket, "ERR");

        // Act & Assert
        act.Should().Throw<Exception>("rethrow triggers exception");
    }
}

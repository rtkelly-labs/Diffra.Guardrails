using FluentAssertions;
using Pricing;
using Xunit;

public class BasketTests
{
    private static string LabelFor(int status)
    {
        string label;
        switch (status)
        {
            case 1:
                label = "Active";
                break;
            case 2:
                label = "Paused";
                break;
            default:
                label = "Closed";
                break;
        }

        return label;
    }

    [Fact]
    public void Switch_statement_mutates_procedural_variable()
    {
        // Arrange
        var status = 2;

        // Act
        var label = LabelFor(status);

        // Assert
        label.Should().Be("Paused", "status two corresponds to paused");
    }
}

using Diffra.Guardrails.CSharp.TestStrength;

namespace Diffra.Guardrails.Tests.TestStrength;

public class TestStrengthCheckerTests
{
    private static SourceFile Test(string body, string members = "", string attributes = "[Fact]") =>
        new("T.cs", $$"""
            public class T
            {
                {{members}}
                {{attributes}}
                public async Task A_test()
                {
                    {{body}}
                }
            }
            """);

    private static string[] Rules(params SourceFile[] files) => [.. TestStrengthChecker.Check(files).Findings.Select(finding => finding.Rule)];

    [Theory]
    [InlineData("Run();", "DFG701")]
    [InlineData("var total = basket.Total(); total.ToString();", "DFG701")]
    [InlineData("Assert.Equal(1, 1);", "DFG702")]
    [InlineData("Assert.Equal(expected, expected);", "DFG702")]
    [InlineData("Assert.True(true);", "DFG702")]
    [InlineData("Assert.True(total == total);", "DFG702")]
    [InlineData("Assert.False(false);", "DFG702")]
    [InlineData("Assert.NotNull(new Basket());", "DFG702")]
    [InlineData("CollectionAssert.AreEqual(items, items);", "DFG702")]
    [InlineData("true.Should().BeTrue();", "DFG702")]
    [InlineData("total.Should().Be(total).And.NotBe(3);", "")] // the chain also checks something real
    [InlineData("Assert.NotNull(receipt);", "DFG703")]
    [InlineData("Assert.NotNull(receipt); Assert.NotEmpty(receipt.Lines);", "DFG703")]
    [InlineData("Assert.NotNull(receipt); Assert.Equal(3, receipt.Total);", "")]
    [InlineData("try { Assert.Equal(3, total); } catch { }", "DFG704")]
    [InlineData("try { Assert.Equal(3, total); } catch (System.Exception e) { Log(e); }", "DFG704")]
    [InlineData("try { Assert.Equal(3, total); } catch (Exception) { throw; }", "")]
    [InlineData("try { Assert.Equal(3, total); } catch (IOException) { }", "")]
    [InlineData("try { Assert.Equal(3, total); } catch (Exception e) when (e is IOException) { }", "")]
    [InlineData("try { Run(); } catch (Exception e) { Assert.Equal(\"x\", e.Message); }", "")]
    [InlineData("Assert.Equal(Hash(text), Hash(text));", "")] // the same call twice: a check that it repeats
    [InlineData("Assert.Equal(3, total);", "")]
    [InlineData("mock.Verify(m => m.Send());", "")]
    [InlineData("await port.Received(1).SendAsync();", "")]
    [InlineData("await Assert.ThrowsAsync<IOException>(() => Run());", "")]
    [InlineData("Prop.ForAll(numbers, n => n == n).QuickCheckThrowOnFailure();", "")]
    [InlineData("result.Total.Should().Be(3);", "")]
    [InlineData("Should.Throw<IOException>(() => Run());", "")]
    [InlineData("result.Total.ShouldBe(3);", "")]
    [InlineData("Gen.Int.Sample(n => Parse(Format(n)) == n);", "")]
    [InlineData("if (total != 3) { throw new XunitException(\"wrong total\"); }", "")]
    [InlineData("total.ShouldBe(total);", "DFG702")]
    [InlineData("receipt.ShouldNotBeNull();", "DFG703")]
    public void A_test_is_judged_by_what_it_asserts(string body, string rule) =>
        Rules(Test(body)).Should().BeEquivalentTo(rule.Length == 0 ? [] : [rule], because: $"of `{body}`");

    [Theory]
    [InlineData("Thread.Sleep(50);", "DFG801")]
    [InlineData("await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(1), token);", "DFG801")]
    [InlineData("await Task.Delay(TimeSpan.FromSeconds(1), timeProvider);", "")]
    [InlineData("await Task.Delay(Timeout.Infinite, token);", "")]
    [InlineData("await Task.WhenAny(work, Task.Delay(5000));", "")] // a time limit
    [InlineData("while (!done) { await Task.Delay(10); }", "")] // waits for the condition
    [InlineData("var at = DateTimeOffset.UtcNow;", "DFG802")]
    [InlineData("var at = System.DateTime.Today;", "DFG802")]
    [InlineData("var at = clock.UtcNow;", "")]
    [InlineData("var n = Random.Shared.Next();", "DFG803")]
    [InlineData("Random random = new();", "DFG803")]
    [InlineData("var random = new System.Random();", "DFG803")]
    [InlineData("var random = new Random(42);", "")]
    public void A_test_is_judged_by_what_its_result_depends_on(string statement, string rule) =>
        Rules(Test(statement + " Assert.Equal(3, total);")).Should().BeEquivalentTo(rule.Length == 0 ? [] : [rule], because: $"of `{statement}`");

    [Fact]
    public void A_helper_in_another_file_that_asserts_through_a_third_counts_as_an_assertion()
    {
        // Arrange
        var helpers = new SourceFile("Helpers.cs", "static class H { public static void Confirm(int n) => Inner(n); static void Inner(int n) { Assert.Equal(3, n); } }");

        // Act
        var rules = Rules(Test("H.Confirm(total);"), helpers);

        // Assert
        rules.Should().BeEmpty(because: "the assertion is two calls away, and still made");
    }

    [Theory]
    [InlineData("[Theory]")]
    [InlineData("[Xunit.FactAttribute]")]
    [InlineData("[TestMethod]")]
    [InlineData("[NUnit.Framework.TestCase(1)]")]
    public void Every_framework_s_tests_are_recognised(string attribute) =>
        Rules(Test("Run();", attributes: attribute)).Should().Equal(["DFG701"], because: "it is a test that asserts nothing");

    [Fact]
    public void A_class_without_tests_is_not_checked()
    {
        // Arrange
        var file = new SourceFile("Worker.cs", "class Worker { void Run() { Thread.Sleep(50); } }");

        // Act
        var result = TestStrengthChecker.Check([file]);

        // Assert
        (result.Tests, result.Findings.Count).Should().Be((0, 0), because: "production code may sleep");
    }

    [Fact]
    public void Timing_in_a_test_class_s_helper_is_reported_without_a_test_name()
    {
        // Act
        var finding = TestStrengthChecker.Check([Test("Assert.Equal(3, total);", members: "static void Wait() => Thread.Sleep(50);")]).Findings.Single();

        // Assert
        (finding.Rule, finding.Test).Should().Be(("DFG801", null), because: "every test that calls it waits");
    }

    [Theory]
    [InlineData("#pragma warning disable DFG801 // measures real time\nThread.Sleep(50);\n#pragma warning restore DFG801\n", "")]
    [InlineData("#pragma warning disable DFG802 // another rule\nThread.Sleep(50);\n#pragma warning restore DFG802\n", "DFG801")]
    [InlineData("#pragma warning disable DFG801 // measures real time\n#pragma warning restore DFG801\nThread.Sleep(50);\n", "DFG801")]
    public void A_pragma_with_a_reason_exempts_the_lines_it_covers(string statement, string rule) =>
        Rules(Test(statement + "Assert.Equal(3, total);")).Should().BeEquivalentTo(rule.Length == 0 ? [] : [rule], because: "only DFG801 between the two lines is exempt");

    [Theory]
    [InlineData("#pragma warning disable DFG801\nThread.Sleep(50);\n#pragma warning restore DFG801\n", "gives no reason")]
    [InlineData("#pragma warning disable DFG801 // reason\nThread.Sleep(50);\n", "runs to the end of the file")]
    public void An_exemption_with_no_reason_or_no_end_is_an_error(string statement, string problem)
    {
        // Act
        var check = () => TestStrengthChecker.Check([Test(statement + "Assert.Equal(3, total);")]);

        // Assert
        check.Should().Throw<FormatException>(because: "an exemption must be visible and narrow").WithMessage($"*{problem}*");
    }

    [Theory]
    [InlineData("""[SuppressMessage("Diffra.Guardrails", "DFG701", Justification = "Passes when it compiles.")]""", 1)]
    [InlineData("""[SuppressMessage("Diffra.Guardrails", "DFG701")]""", 0)]
    public void An_attribute_exempts_a_test_only_with_a_justification(string attribute, int exempted)
    {
        // Act
        var result = TestStrengthChecker.Check([Test("Run();", attributes: "[Fact]" + attribute)]);

        // Assert
        (result.Exempted.GetValueOrDefault("DFG701"), result.Findings.Count).Should().Be((exempted, 1 - exempted), because: "a used exemption is counted");
    }
}

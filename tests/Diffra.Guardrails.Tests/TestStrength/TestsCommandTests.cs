using System.Diagnostics;
using System.Text.Json;
using Diffra.Guardrails.Tool;

namespace Diffra.Guardrails.Tests.TestStrength;

public sealed class TestsCommandTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("dfg-tests-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Write(string path, params string[] tests)
    {
        var full = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, "class T\n{\n" + string.Concat(tests.Select((body, at) => $"    [Fact]\n    public void Test{at}()\n    {{\n        {body}\n    }}\n\n")) + "}\n");
    }

    private (int Exit, string Output, string Error) Check(params string[] args)
    {
        var (output, error) = (new StringWriter(), new StringWriter());
        var exit = TestsCommand.Run(["check", "--root", _root, .. args], output, error);
        return (exit, output.ToString(), error.ToString());
    }

    private void Git(params string[] args)
    {
        var start = new ProcessStartInfo("git", ["-c", "user.name=t", "-c", "user.email=t@example.invalid", "-c", "commit.gpgsign=false", .. args]) { WorkingDirectory = _root, RedirectStandardOutput = true, RedirectStandardError = true };
        using var git = Process.Start(start)!;
        _ = git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        git.ExitCode.Should().Be(0, because: $"git {args[0]} sets the test up");
    }

    [Fact]
    public void With_a_base_only_tests_changed_since_it_are_gated()
    {
        // Arrange
        Write("T.cs", "Old();", "Run();");
        Git("init", "-q", "-b", "main");
        Git("add", "-A");
        Git("commit", "-q", "-m", "base");
        Write("T.cs", "Old();", "Changed();", "Added();");

        // Act
        var (exit, output, _) = Check("--base", "main", "--format", "json");

        // Assert
        var found = JsonDocument.Parse(output).RootElement.EnumerateArray().Select(f => (f.GetProperty("test").GetString(), f.GetProperty("scope").GetString(), f.GetProperty("gated").GetBoolean()));
        (exit, string.Join(' ', found)).Should().Be(
            (1, "(T.Test0, untouched, False) (T.Test1, changed, True) (T.Test2, new, True)"),
            because: "a repository can adopt the rules without fixing every old test first");
    }

    [Fact]
    public void A_payload_counts_each_rule_in_each_file_with_findings()
    {
        // Arrange
        Write("a/T.cs", "Run();", "Run();", "Assert.NotNull(x);");
        Write("b/T.cs", "Assert.Equal(3, x);");
        var payload = Path.Combine(_root, "payload.json");

        // Act
        Check("--payload", payload, "--scope", "example/project");

        // Assert
        JsonSerializer.Serialize(JsonDocument.Parse(File.ReadAllText(payload))).Should().Be(
            """{"scope":"example/project","methodology":"test-strength-v1","metrics":{"files":{"a/T.cs":{"DFG701":{"value":2,"unit":"violations"},"DFG703":{"value":1,"unit":"violations"}}}}}""",
            because: "Diffra reads this shape, and a clean file is left out");
    }

    [Theory]
    [InlineData("Assert.Equal(3, x);", 0)]
    [InlineData("Assert.NotNull(x);", 0)] // a warning
    [InlineData("Run();", 1)]
    public void The_exit_code_says_whether_a_gated_finding_remains(string body, int exit)
    {
        // Arrange
        Write("T.cs", body);

        // Act
        var result = Check();

        // Assert
        result.Exit.Should().Be(exit, because: result.Error);
    }

    [Fact]
    public void A_named_file_is_reported_alone_and_still_sees_helpers_elsewhere()
    {
        // Arrange
        Write("T.cs", "H.Confirm(x);");
        Write("Other.cs", "Run();");
        File.WriteAllText(Path.Combine(_root, "H.cs"), "static class H { public static void Confirm(int x) => Assert.Equal(3, x); }");

        // Act
        var (exit, output, _) = Check("--file", "T.cs");

        // Assert
        (exit, output).Should().Be((0, ""), because: "its assertion is in H.cs, and Other.cs was not asked about");
    }

    [Theory]
    [InlineData("--file", "missing.cs", "no such C# file")]
    [InlineData("--format", "xml", "bad value")]
    [InlineData("--base", "no-such-ref", "git merge-base failed")]
    [InlineData("--exclude", ".", "no C# tests")]
    public void What_cannot_be_checked_is_an_error_not_a_pass(string option, string value, string problem)
    {
        // Arrange
        Write("T.cs", "Assert.Equal(3, x);");
        Git("init", "-q");

        // Act
        var (exit, _, error) = Check(option, value);

        // Assert
        (exit, error.Contains(problem, StringComparison.Ordinal)).Should().Be((2, true), because: $"it said: {error}");
    }
}

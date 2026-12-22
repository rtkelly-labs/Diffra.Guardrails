using System.Runtime.Versioning;
using Diffra.Guardrails.Core.Dependencies;
using Diffra.Guardrails.Tool;

namespace Diffra.Guardrails.Tests.Dependencies;

public class BanListTests
{
    [Fact]
    public void A_ban_line_keeps_its_package_reason_exemption_and_line()
    {
        // Arrange
        var text = "// licence bans\n\nnuget Verify >= 30.0 exempt-until: 2027-11-30 // small-revenue licence\n";

        // Act
        var ban = BanList.Parse(text, "banned.dependencies").Single();

        // Assert
        new { ban.PackageId, ban.Constraint.Text, ban.Reason, ban.ExemptUntil, ban.Line }.Should().BeEquivalentTo(
            new { PackageId = "Verify", Text = ">= 30.0", Reason = "small-revenue licence", ExemptUntil = (DateOnly?)new DateOnly(2027, 11, 30), Line = 3 },
            because: "findings quote the reason and point at the ban's line");
    }

    [Theory]
    [InlineData("nuget Moq >= 4.20.0", "needs a reason")]
    [InlineData("nuget Moq //   ", "needs a reason")]
    [InlineData("package Moq // reason", "expected 'nuget")]
    [InlineData("nuget // reason", "expected 'nuget")]
    [InlineData("nuget Moq exempt-until: 2027-13-01 // reason", "not a date")]
    [InlineData("nuget Moq exempt-until: 2027-01-01 >= 4.0 // reason", "must come last")]
    public void A_bad_ban_line_stops_the_run_and_names_the_line(string line, string reason)
    {
        // Arrange
        var text = "nuget Fine // ok\n" + line;

        // Act
        var parse = () => BanList.Parse(text, "banned.dependencies");

        // Assert
        parse.Should().Throw<BanFileException>(because: "a skipped ban line would let the package through silently")
            .WithMessage($"banned.dependencies:2: *{reason}*");
    }

    [Fact]
    public void A_root_with_no_dependency_graph_is_a_usage_error_not_a_pass()
    {
        // Arrange
        var root = Directory.CreateTempSubdirectory("diffra-deps-").FullName;
        File.WriteAllText(Path.Combine(root, "banned.dependencies"), "nuget Moq // reason\n");

        // Act
        var exit = DepsCommand.Run(["check", "--root", root], new StringWriter(), new StringWriter());

        // Assert
        exit.Should().Be(2, because: "an unrestored repository is not evidence of a clean one");
    }

    [Fact]
    public void A_tool_manifest_does_not_make_an_unrestored_project_pass()
    {
        // Arrange
        var root = Directory.CreateTempSubdirectory("diffra-deps-").FullName;
        File.WriteAllText(Path.Combine(root, "banned.dependencies"), "nuget Moq // reason\n");
        File.WriteAllText(Path.Combine(root, "dotnet-tools.json"), "{ \"tools\": {} }");
        File.WriteAllText(Path.Combine(root, "Pricing.csproj"), "<Project />");

        // Act
        var exit = DepsCommand.Run(["check", "--root", root], new StringWriter(), new StringWriter());

        // Assert
        exit.Should().Be(2, because: "the project's packages were never looked at");
    }

    [Theory]
    [InlineData("<<<<<<< HEAD\nNUGET\n    Moq (4.0)\n")]
    [InlineData("NUGET\n  remote: https://api.nuget.org/v3/index.json\n    Fine (1.0)\n=======\n    Moq (4.0)\n")]
    [InlineData("NUGET\n    Moq 4.0\n")]
    public void A_damaged_paket_lock_is_an_error_not_a_pass(string text)
    {
        // Arrange
        var root = Directory.CreateTempSubdirectory("diffra-deps-").FullName;
        File.WriteAllText(Path.Combine(root, "banned.dependencies"), "nuget Moq // reason\n");
        File.WriteAllText(Path.Combine(root, "paket.lock"), text);

        // Act
        var exit = DepsCommand.Run(["check", "--root", root], new StringWriter(), new StringWriter());

        // Assert
        exit.Should().Be(2, because: "lines that cannot be read may hold the banned package");
    }

    [Fact]
    public void A_project_with_a_banned_package_name_is_not_a_package()
    {
        // Arrange
        var root = Directory.CreateTempSubdirectory("diffra-deps-").FullName;
        File.WriteAllText(Path.Combine(root, "banned.dependencies"), "nuget Moq // reason\n");
        File.WriteAllText(
            Path.Combine(root, "project.assets.json"),
            "{ \"targets\": { \"net10.0\": { \"Moq/1.0.0\": { \"type\": \"project\" } } } }");

        // Act
        var exit = DepsCommand.Run(["check", "--root", root], new StringWriter(), new StringWriter());

        // Assert
        exit.Should().Be(0, because: "the repository's own project is not the banned package");
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{ \"tools\": { \"moq\": { \"version\": 4 } } }")]
    [InlineData("{ \"tools\"")]
    public void A_graph_file_of_the_wrong_shape_is_an_error_not_a_crash(string manifest)
    {
        // Arrange
        var root = Directory.CreateTempSubdirectory("diffra-deps-").FullName;
        File.WriteAllText(Path.Combine(root, "banned.dependencies"), "nuget Moq // reason\n");
        File.WriteAllText(Path.Combine(root, "dotnet-tools.json"), manifest);

        // Act
        var exit = DepsCommand.Run(["check", "--root", root], new StringWriter(), new StringWriter());

        // Assert
        exit.Should().Be(2, because: "a file that cannot be read must not pass or look like a finding");
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void A_directory_that_cannot_be_read_stops_the_run()
    {
        // Arrange
        Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "needs a directory this user cannot read");
        var root = Directory.CreateTempSubdirectory("diffra-deps-").FullName;
        File.WriteAllText(Path.Combine(root, "banned.dependencies"), "nuget Moq // reason\n");
        File.WriteAllText(Path.Combine(root, "paket.lock"), "NUGET\n    Fine (1.0)\n");
        File.SetUnixFileMode(Directory.CreateDirectory(Path.Combine(root, "closed")).FullName, UnixFileMode.None);

        // Act
        var exit = DepsCommand.Run(["check", "--root", root], new StringWriter(), new StringWriter());

        // Assert
        exit.Should().Be(2, because: "a graph file in there would be skipped without a word");
    }

    [Fact]
    public void An_excluded_directory_is_not_read()
    {
        // Arrange
        var root = Directory.CreateTempSubdirectory("diffra-deps-").FullName;
        File.WriteAllText(Path.Combine(root, "banned.dependencies"), "nuget Pricing.Licensing // proprietary licence\n");
        foreach (var folder in new[] { "src", "fixtures/bad" })
        {
            Directory.CreateDirectory(Path.Combine(root, folder));
        }

        File.WriteAllText(Path.Combine(root, "src", "paket.lock"), "NUGET\n    Pricing.Helpers (1.0)\n");
        File.WriteAllText(Path.Combine(root, "fixtures", "bad", "paket.lock"), "NUGET\n    Pricing.Licensing (1.0)\n");

        // Act
        var exit = DepsCommand.Run(["check", "--root", root, "--exclude", "fixtures"], new StringWriter(), new StringWriter());

        // Assert
        exit.Should().Be(0, because: "the only banned package is under the excluded fixtures directory");
    }
}

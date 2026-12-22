using System.Text.Json;
using Diffra.Guardrails.CSharp.TestStrength;

namespace Diffra.Guardrails.Tests.TestStrength;

public class TestStrengthConformanceTests
{
    // This checker holds DFG7xx and DFG8xx. A case's DFG1xx findings are the structure checker's.
    private static bool IsStrength(string rule) => rule[3] is '7' or '8';

    public static TheoryData<string> Cases()
    {
        var data = new TheoryData<string>();
        foreach (var directory in Directory.GetDirectories(CasesDirectory()).Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetFileName(directory));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_checker_reports_exactly_the_strength_findings_a_case_expects(string name)
    {
        // Arrange
        var root = Path.Combine(CasesDirectory(), name);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "expected.json")));
        var expected = json.RootElement;
        var test = expected.GetProperty("test").GetProperty("csharp").GetString();
        var findings = expected.GetProperty("findings").EnumerateArray()
            .Where(finding => IsStrength(finding.GetProperty("rule").GetString()!))
            .Select(finding => new
            {
                Rule = finding.GetProperty("rule").GetString(),
                Severity = finding.TryGetProperty("severity", out var severity) ? severity.GetString() : "error",
                Block = finding.GetProperty("block").GetString(),
                Line = finding.GetProperty("line").GetProperty("csharp").GetInt32(),
                Fix = finding.GetProperty("fix").GetString(),
                Test = test,
            });

        // Act
        var result = TestStrengthChecker.Check([new SourceFile("CaseTests.cs", File.ReadAllText(Path.Combine(root, "CaseTests.cs")))]);

        // Assert
        result.Findings.Select(f => new { f.Rule, f.Severity, f.Block, f.Line, f.Fix, f.Test }).Should().BeEquivalentTo(
            findings,
            because: $"case {name} pins each finding's rule, block, line and fix");
    }

    private static string CasesDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Diffra.Guardrails.slnx")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory!.FullName, "conformance", "cases");
    }
}

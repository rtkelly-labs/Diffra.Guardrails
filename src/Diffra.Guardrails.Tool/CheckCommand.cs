using Diffra.Guardrails.CSharp;

namespace Diffra.Guardrails.Tool;

/// <summary>
/// <c>check</c>: report rule findings in the C# files under a path.
/// Exit 0 when clean, 1 when there are findings, 2 for usage errors or a path that does not exist.
/// </summary>
public static class CheckCommand
{
    public const string Usage = "usage: diffra-guardrails check [path]";

    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        var target = args.Count > 0 ? args[0] : ".";
        string[] files;
        if (Directory.Exists(target))
        {
            files = Directory.GetFiles(target, "*.cs", SearchOption.AllDirectories);
        }
        else if (File.Exists(target))
        {
            files = [target];
        }
        else
        {
            error.WriteLine($"No such file or directory: {target}");
            error.WriteLine(Usage);
            return 2;
        }

        var count = 0;
        foreach (var file in files)
        {
            foreach (var finding in CSharpChecker.CheckText(File.ReadAllText(file), file))
            {
                count++;
                output.WriteLine($"{finding.Path}({finding.Line}): {finding.Severity} {finding.Rule}: {finding.Message}");
                output.WriteLine($"    Fix: {finding.Fix}");
            }
        }

        return count > 0 ? 1 : 0;
    }
}

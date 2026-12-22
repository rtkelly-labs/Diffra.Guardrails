using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Diffra.Guardrails.Core.TestStrength;
using Diffra.Guardrails.CSharp.TestStrength;

namespace Diffra.Guardrails.Tool;

/// <summary>
/// <c>tests check</c>: what a repository's C# tests assert (DFG7xx) and what their results depend on (DFG8xx).
/// Exit 0 when no gated finding remains, 1 when one does, 2 for usage errors, a bad exemption, or no tests at all.
/// </summary>
public static partial class TestsCommand
{
    public const string Usage =
        "usage: diffra-guardrails tests check [--root <dir>] [--file <path>]... [--exclude <path>]... [--base <ref>] "
        + "[--format agent|json] [--payload <file>] [--scope <name>]";

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    private static readonly string[] Skipped = ["bin", "obj", "node_modules", ".git"];

    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        if (args.Count == 0 || args[0] != "check")
        {
            error.WriteLine(Usage);
            return 2;
        }

        string root = ".", format = "agent";
        string? baseRef = null, payload = null, scope = null;
        var only = new List<string>();
        var excludes = new List<string>();
        for (var i = 1; i < args.Count; i += 2)
        {
            var value = i + 1 < args.Count ? args[i + 1] : null;
            switch (args[i])
            {
                case "--root" when value is not null:
                    root = value;
                    break;
                case "--file" when value is not null:
                    only.Add(value);
                    break;
                case "--exclude" when value is not null:
                    excludes.Add(value);
                    break;
                case "--base" when value is not null:
                    baseRef = value;
                    break;
                case "--format" when value is "agent" or "json":
                    format = value;
                    break;
                case "--payload" when value is not null:
                    payload = value;
                    break;
                case "--scope" when value is not null:
                    scope = value;
                    break;
                default:
                    error.WriteLine($"tests check: unknown option or bad value '{args[i]} {value}'.\n{Usage}");
                    return 2;
            }
        }

        try
        {
            root = Path.GetFullPath(root);
            var files = Read(root, excludes);
            var wanted = only.Select(path => Named(root, path, files)).ToHashSet(StringComparer.Ordinal);
            var result = TestStrengthChecker.Check(files, baseRef is null ? null : Changes(root, baseRef));
            if (result.Tests == 0)
            {
                error.WriteLine($"tests check: no C# tests under {root}. That is not evidence of good ones.");
                return 2;
            }

            var findings = result.Findings.Where(finding => wanted.Count == 0 || wanted.Contains(finding.Path)).ToList();
            if (format == "json")
            {
                output.WriteLine(JsonSerializer.Serialize(findings, Json));
            }
            else
            {
                foreach (var finding in findings.Where(finding => finding.Scope != "untouched"))
                {
                    output.WriteLine($"{finding.Path}:{finding.Line} {finding.Rule} {finding.Message}");
                    output.WriteLine($"fix: {finding.Fix}");
                }
            }

            if (payload is not null)
            {
                File.WriteAllText(payload, Payload(result.Findings, scope ?? Path.GetFileName(root)) + "\n");
            }

            var gated = findings.Count(finding => finding.Gated);
            error.WriteLine($"tests check: {result.Tests} tests, {findings.Count} findings, {gated} gated, {result.Exempted.Values.Sum()} exempted.");
            return gated > 0 ? 1 : 0;
        }
        catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            error.WriteLine($"tests check: {e.Message}");
            return 2;
        }
    }

    /// <summary>Diffra's metrics payload: per file, per rule, how many findings. A clean file is left out.</summary>
    public static string Payload(IEnumerable<TestFinding> findings, string scope) => JsonSerializer.Serialize(
        new
        {
            Scope = scope,
            Methodology = "test-strength-v1",
            Metrics = new
            {
                Files = findings.GroupBy(finding => finding.Path).ToDictionary(
                    file => file.Key,
                    file => file.GroupBy(finding => finding.Rule).ToDictionary(rule => rule.Key, rule => new { Value = rule.Count(), Unit = "violations" })),
            },
        },
        Json);

    // Every C# file, because a helper may be anywhere; --file narrows what is reported, not what is read.
    private static List<SourceFile> Read(string root, IReadOnlyList<string> excludes)
    {
        if (!Directory.Exists(root))
        {
            throw new IOException($"root '{root}' is not a directory.");
        }

        var skipped = excludes.Select(path => Path.GetRelativePath(root, Path.GetFullPath(path, root)).Replace('\\', '/').TrimEnd('/')).ToList();
        return [.. Walk(root)
            .Select(path => (Full: path, Relative: Path.GetRelativePath(root, path).Replace('\\', '/')))
            .Where(file => !skipped.Any(skip => skip == "." || file.Relative == skip || file.Relative.StartsWith(skip + "/", StringComparison.Ordinal)))
            .OrderBy(file => file.Relative, StringComparer.Ordinal)
            .Select(file => new SourceFile(file.Relative, File.ReadAllText(file.Full)))];
    }

    private static IEnumerable<string> Walk(string folder) =>
        Directory.EnumerateFiles(folder, "*.cs").Concat(
            new DirectoryInfo(folder).EnumerateDirectories()
                .Where(child => !Skipped.Contains(child.Name) && child.LinkTarget is null)
                .SelectMany(child => Walk(child.FullName)));

    private static string Named(string root, string path, IEnumerable<SourceFile> files)
    {
        var relative = Path.GetRelativePath(root, Path.GetFullPath(path, root)).Replace('\\', '/');
        return files.Any(file => file.Path == relative) ? relative : throw new IOException($"--file {path}: no such C# file under the root.");
    }

    // Whether lines were added since the merge-base with `baseRef`, from git's own diff of the working tree.
    private static MemberScope Changes(string root, string baseRef)
    {
        var mergeBase = Git(root, "merge-base", "--end-of-options", baseRef, "HEAD").Trim();
        var added = new Dictionary<string, List<(int From, int To)>>(StringComparer.Ordinal);
        List<(int, int)>? current = null;
        foreach (var line in Git(root, "-c", "core.quotePath=false", "diff", "--relative", "--no-color", "--no-ext-diff", "--no-prefix", "-U0", mergeBase, "--", "*.cs").Split('\n'))
        {
            if (line.StartsWith("+++ ", StringComparison.Ordinal))
            {
                added[line[4..].TrimEnd('\t', '\r')] = current = [];
            }
            else if (current is not null && Hunk().Match(line) is { Success: true } hunk)
            {
                var from = int.Parse(hunk.Groups["from"].Value, CultureInfo.InvariantCulture);
                var count = hunk.Groups["count"].Success ? int.Parse(hunk.Groups["count"].Value, CultureInfo.InvariantCulture) : 1;
                current.Add((from, from + Math.Max(count, 1) - 1)); // a pure deletion touches the line it follows
            }
        }

        var untracked = Git(root, "-c", "core.quotePath=false", "ls-files", "--others", "--exclude-standard", "--", "*.cs").Split('\n').ToHashSet(StringComparer.Ordinal);
        return (path, from, to, nameLine) =>
            untracked.Contains(path) ? "new"
            : !added.TryGetValue(path, out var hunks) || !hunks.Any(hunk => hunk.From <= to && from <= hunk.To) ? "untouched"
            : hunks.Any(hunk => hunk.From <= nameLine && nameLine <= hunk.To) ? "new"
            : "changed";
    }

    private static string Git(string root, params string[] args)
    {
        var start = new ProcessStartInfo("git", args) { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
        using var git = Process.Start(start) ?? throw new InvalidOperationException("git did not start.");
        var error = git.StandardError.ReadToEndAsync();
        var output = git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        return git.ExitCode == 0 ? output : throw new InvalidOperationException($"git {args[0]} failed: {error.Result.Trim()}");
    }

    [GeneratedRegex(@"^@@ -\S+ \+(?<from>\d+)(,(?<count>\d+))? @@")]
    private static partial Regex Hunk();
}

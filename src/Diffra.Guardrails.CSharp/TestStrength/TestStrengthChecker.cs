using Diffra.Guardrails.Core.TestStrength;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Diffra.Guardrails.CSharp.TestStrength;

/// <summary>One C# file: its path as findings name it, and its text.</summary>
public sealed record SourceFile(string Path, string Text);

/// <summary>Whether a member is <c>new</c>, <c>changed</c> or <c>untouched</c>, from its lines and the one that names it.</summary>
public delegate string MemberScope(string path, int from, int to, int nameLine);

/// <summary>What a check found. <paramref name="Exempted"/> counts exemptions used, by rule.</summary>
public sealed record StrengthResult(IReadOnlyList<TestFinding> Findings, int Tests, IReadOnlyDictionary<string, int> Exempted);

/// <summary>
/// Rules DFG701–704 and DFG801–803 over C# tests, from syntax alone. Files are read together, because a test often
/// asserts through a helper in another file: a method that asserts anywhere in them counts as an assertion where it is
/// called. Helpers are matched by name, so a rule can miss a test and will not invent one.
/// </summary>
public static class TestStrengthChecker
{
    private static readonly IReadOnlySet<string> NoHelpers = new HashSet<string>();

    private static readonly HashSet<string> Equalities = new(StringComparer.Ordinal)
    {
        "Equal", "StrictEqual", "Same", "Equivalent", "AreEqual", "AreSame", "Be", "BeEquivalentTo", "BeSameAs",
        "ShouldBe", "ShouldBeEquivalentTo", "ShouldBeSameAs",
    };

    private static readonly HashSet<string> Presences = new(StringComparer.Ordinal)
    {
        "NotNull", "IsNotNull", "NotBeNull", "NotEmpty", "IsNotEmpty", "NotBeEmpty", "NotBeNullOrEmpty", "NotBeNullOrWhiteSpace",
        "ShouldNotBeNull", "ShouldNotBeEmpty", "ShouldNotBeNullOrEmpty", "ShouldNotBeNullOrWhiteSpace",
    };

    /// <summary>
    /// Checks the tests of <paramref name="files"/>. Every member is new unless <paramref name="scope"/> says otherwise,
    /// and an untouched one's findings are not gated. Throws <see cref="FormatException"/> for an exemption with no
    /// reason or no end.
    /// </summary>
    public static StrengthResult Check(IReadOnlyList<SourceFile> files, MemberScope? scope = null)
    {
        var roots = files.Select(file => (file.Path, Root: CSharpSyntaxTree.ParseText(file.Text).GetCompilationUnitRoot())).ToList();
        var helpers = Helpers(roots.Select(file => file.Root));
        var findings = new List<TestFinding>();
        var exempted = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var tests = 0;
        foreach (var (path, root) in roots)
        {
            var types = root.DescendantNodes().OfType<TypeDeclarationSyntax>().Where(type => type.Members.OfType<MethodDeclarationSyntax>().Any(TestSyntax.IsTest)).ToList();
            if (types.Count == 0)
            {
                continue;
            }

            var exemptions = Exemptions.Read(path, root);
            var methods = types.SelectMany(type => type.Members.OfType<MethodDeclarationSyntax>()).Where(TestSyntax.IsTest).ToList();
            tests += methods.Count;
            var found = methods.SelectMany(method => Strength(method, helpers))
                .Concat(types.Where(type => !type.Ancestors().Any(types.Contains)).SelectMany(Timing));
            foreach (var (rule, node) in found)
            {
                var line = NameLine(node);
                if (exemptions.Covers(rule.Id, line, node))
                {
                    exempted[rule.Id] = exempted.GetValueOrDefault(rule.Id) + 1;
                    continue;
                }

                var member = node.AncestorsAndSelf().OfType<MemberDeclarationSyntax>().First();
                var span = member.GetLocation().GetLineSpan();
                var where = scope?.Invoke(path, Line(span.StartLinePosition), Line(span.EndLinePosition), NameLine(member)) ?? "new";
                var test = node.AncestorsAndSelf().OfType<MethodDeclarationSyntax>().FirstOrDefault(TestSyntax.IsTest);
                findings.Add(new TestFinding(
                    rule.Id,
                    path,
                    line,
                    node is MethodDeclarationSyntax ? line : Line(node.GetLocation().GetLineSpan().EndLinePosition),
                    test is null ? null : $"{((TypeDeclarationSyntax)test.Parent!).Identifier.Text}.{test.Identifier.Text}",
                    node == test ? null : TestSyntax.Block(test, node),
                    where,
                    rule.Severity,
                    rule.Severity == "error" && where != "untouched",
                    rule.Message,
                    rule.Fix));
            }
        }

        return new StrengthResult([.. findings.OrderBy(f => f.Path, StringComparer.Ordinal).ThenBy(f => f.Line).ThenBy(f => f.Rule, StringComparer.Ordinal)], tests, exempted);
    }

    private static int Line(Microsoft.CodeAnalysis.Text.LinePosition position) => position.Line + 1;

    // Where a method is named, past its attributes; where anything else starts.
    private static int NameLine(SyntaxNode node) =>
        Line((node is MethodDeclarationSyntax method ? method.Identifier.GetLocation() : node.GetLocation()).GetLineSpan().StartLinePosition);

    // The names of methods that assert, directly or through another. Tests themselves are not helpers.
    private static HashSet<string> Helpers(IEnumerable<CompilationUnitSyntax> roots)
    {
        var bodies = roots.SelectMany(root => root.DescendantNodes())
            .Select(node => node switch
            {
                MethodDeclarationSyntax method when !TestSyntax.IsTest(method) => (Name: method.Identifier.Text, Body: (SyntaxNode?)method.Body ?? method.ExpressionBody),
                LocalFunctionStatementSyntax local => (Name: local.Identifier.Text, Body: (SyntaxNode?)local.Body ?? local.ExpressionBody),
                _ => default,
            })
            .Where(method => method.Body is not null)
            .Select(method => (method.Name, method.Body, Calls: method.Body!.DescendantNodes().OfType<InvocationExpressionSyntax>().Select(TestSyntax.CalledName).OfType<string>().ToHashSet(StringComparer.Ordinal)))
            .ToList();
        var helpers = bodies.Where(method => TestSyntax.Assertions(method.Body!, NoHelpers).Any()).Select(method => method.Name).ToHashSet(StringComparer.Ordinal);
        for (var before = -1; before != helpers.Count;)
        {
            before = helpers.Count;
            helpers.UnionWith(bodies.Where(method => method.Calls.Overlaps(helpers)).Select(method => method.Name).ToList());
        }

        return helpers;
    }

    private static IEnumerable<(StrengthRule Rule, SyntaxNode Node)> Strength(MethodDeclarationSyntax test, HashSet<string> helpers)
    {
        var assertions = TestSyntax.Assertions(test, helpers).ToList();
        if (assertions.Count == 0)
        {
            // A test that throws its own failure does check something.
            if (!test.DescendantNodes().Any(node => node is ThrowStatementSyntax or ThrowExpressionSyntax))
            {
                yield return (StrengthRule.NoAssertion, test);
            }

            yield break;
        }

        foreach (var assertion in assertions.Where(CannotFail))
        {
            yield return (StrengthRule.CannotFail, assertion);
        }

        if (assertions.All(call => !TestSyntax.IsHelper(call, helpers) && TestSyntax.CalledName(call) is { } name && Presences.Contains(name)) && !assertions.Any(CannotFail))
        {
            yield return (StrengthRule.OnlyPresence, assertions[0]);
        }

        foreach (var assertion in assertions.Where(call => IsSwallowed(call, test, helpers)))
        {
            yield return (StrengthRule.Swallowed, assertion);
        }
    }

    private static bool CannotFail(InvocationExpressionSyntax call)
    {
        var name = TestSyntax.CalledName(call);
        var arguments = call.ArgumentList.Arguments;
        var should = TestSyntax.ShouldCall(call);
        if (should is not null && should.Expression is not MemberAccessExpressionSyntax)
        {
            return false;
        }

        // The value checked: before Should() or ShouldBe(), or else the first argument.
        var fluent = (should?.Expression as MemberAccessExpressionSyntax)?.Expression ?? TestSyntax.ShouldlySubject(call);
        var subject = fluent ?? arguments.FirstOrDefault()?.Expression;
        var expected = arguments.ElementAtOrDefault(fluent is null ? 1 : 0)?.Expression;
        return subject is not null && name switch
        {
            "True" or "IsTrue" or "BeTrue" or "ShouldBeTrue" => subject.IsKind(SyntaxKind.TrueLiteralExpression) || ComparesItself(subject),
            "False" or "IsFalse" or "BeFalse" or "ShouldBeFalse" => subject.IsKind(SyntaxKind.FalseLiteralExpression),
            "NotNull" or "IsNotNull" or "NotBeNull" or "ShouldNotBeNull" => subject is BaseObjectCreationExpressionSyntax,
            not null when Equalities.Contains(name) => expected is not null && SameValue(subject, expected),
            _ => false,
        };
    }

    private static bool ComparesItself(ExpressionSyntax expression) =>
        expression is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression } comparison && SameValue(comparison.Left, comparison.Right);

    private static bool SameValue(ExpressionSyntax left, ExpressionSyntax right) =>
        SyntaxFactory.AreEquivalent(left, right) && !TestSyntax.HasEffect(left);

    // Inside a `try` whose catch-all handler neither throws nor asserts.
    private static bool IsSwallowed(InvocationExpressionSyntax call, MethodDeclarationSyntax test, HashSet<string> helpers) =>
        call.Ancestors().TakeWhile(node => node != test).OfType<TryStatementSyntax>()
            .Where(attempt => attempt.Block.Span.Contains(call.Span))
            .SelectMany(attempt => attempt.Catches)
            .Any(handler => handler.Filter is null
                && (handler.Declaration is null || handler.Declaration.Type.ToString() is "Exception" or "System.Exception")
                && !handler.Block.DescendantNodes().Any(node => node is ThrowStatementSyntax or ThrowExpressionSyntax)
                && !TestSyntax.Assertions(handler.Block, helpers).Any());

    // Over the whole test class, so its fields, set-up and helpers count.
    private static IEnumerable<(StrengthRule Rule, SyntaxNode Node)> Timing(TypeDeclarationSyntax type)
    {
        foreach (var node in type.DescendantNodes())
        {
            switch (node)
            {
                case InvocationExpressionSyntax call when IsFixedSleep(call):
                    yield return (StrengthRule.FixedSleep, call);
                    break;
                case MemberAccessExpressionSyntax { Name.Identifier.Text: "Now" or "UtcNow" or "Today" } read when Owner(read) is "DateTime" or "DateTimeOffset":
                    yield return (StrengthRule.WallClock, read);
                    break;
                case MemberAccessExpressionSyntax { Name.Identifier.Text: "Shared" } shared when Owner(shared) == "Random":
                    yield return (StrengthRule.UnseededRandom, shared);
                    break;
                case BaseObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: 0 } creation when CreatesRandom(creation):
                    yield return (StrengthRule.UnseededRandom, creation);
                    break;
            }
        }
    }

    private static string? Owner(MemberAccessExpressionSyntax access) => access.Expression switch
    {
        SimpleNameSyntax simple => simple.Identifier.Text,
        MemberAccessExpressionSyntax qualified => qualified.Name.Identifier.Text,
        _ => null,
    };

    // A delay in a loop polls for a condition, one raced by WhenAny is a time limit, and one on a clock is not real time.
    private static bool IsFixedSleep(InvocationExpressionSyntax call)
    {
        if (call.Expression is not MemberAccessExpressionSyntax access
            || !(Owner(access) == "Thread" && access.Name.Identifier.Text == "Sleep" || Owner(access) == "Task" && access.Name.Identifier.Text == "Delay"))
        {
            return false;
        }

        var arguments = call.ArgumentList.Arguments;
        if (arguments.Count == 0 || arguments[0].ToString() is "0" or "-1" or "TimeSpan.Zero" || arguments[0].ToString().Contains("Infinite", StringComparison.Ordinal))
        {
            return false;
        }

        var onClock = arguments.Skip(1).Any(argument => argument.ToString() is var text
            && (text.Contains("time", StringComparison.OrdinalIgnoreCase) || text.Contains("clock", StringComparison.OrdinalIgnoreCase)));
        return !onClock && !call.Ancestors().TakeWhile(node => node is not MemberDeclarationSyntax).Any(node => node
            is WhileStatementSyntax or DoStatementSyntax or ForStatementSyntax or CommonForEachStatementSyntax
            || (node is InvocationExpressionSyntax outer && TestSyntax.CalledName(outer) == "WhenAny"));
    }

    private static bool CreatesRandom(BaseObjectCreationExpressionSyntax creation)
    {
        var type = creation is ObjectCreationExpressionSyntax named
            ? named.Type
            : creation.Parent?.Parent switch
            {
                VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } => declaration.Type,
                _ => (creation.Parent?.Parent as PropertyDeclarationSyntax)?.Type,
            };
        return type is NameSyntax name && TestSyntax.LastName(name) == "Random";
    }
}

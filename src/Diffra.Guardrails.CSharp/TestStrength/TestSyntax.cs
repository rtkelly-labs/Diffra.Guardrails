using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Diffra.Guardrails.CSharp.TestStrength;

/// <summary>What a test, an assertion and a marker are in C#, read from syntax alone.</summary>
internal static partial class TestSyntax
{
    private static readonly HashSet<string> TestAttributes = new(StringComparer.Ordinal)
    {
        "Fact", "Theory", "Test", "TestCase", "TestCaseSource", "TestMethod", "DataTestMethod", "Property",
    };

    private static readonly HashSet<string> Markers = new(StringComparer.Ordinal)
    {
        "Arrange", "Act", "Assert", "Act & Assert", "Given", "When", "Then",
    };

    public static bool IsTest(MethodDeclarationSyntax method) =>
        method.AttributeLists.SelectMany(list => list.Attributes).Any(attribute => TestAttributes.Contains(LastName(attribute.Name)));

    /// <summary>The last word of a possibly qualified name, without a trailing <c>Attribute</c>.</summary>
    public static string LastName(NameSyntax name)
    {
        var text = name switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.Text,
            AliasQualifiedNameSyntax alias => alias.Name.Identifier.Text,
            SimpleNameSyntax simple => simple.Identifier.Text,
            _ => name.ToString(),
        };
        return text.EndsWith("Attribute", StringComparison.Ordinal) ? text[..^"Attribute".Length] : text;
    }

    /// <summary>The name an invocation calls: <c>c</c> in <c>a.b.c(...)</c>.</summary>
    public static string? CalledName(InvocationExpressionSyntax call) => call.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.Text,
        SimpleNameSyntax simple => simple.Identifier.Text,
        _ => null,
    };

    /// <summary>
    /// The assertions under <paramref name="node"/>: <c>Assert.*</c>, <c>Should()</c> chains and calls named like a
    /// check, each once, plus calls to <paramref name="helpers"/>, which are methods known to assert.
    /// </summary>
    public static IEnumerable<InvocationExpressionSyntax> Assertions(SyntaxNode node, IReadOnlySet<string> helpers) =>
        node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>()
            .Where(call => IsAssertion(call, helpers) && !call.Ancestors().TakeWhile(a => a is ExpressionSyntax).OfType<InvocationExpressionSyntax>().Any(outer => ContinuesChain(outer, call)));

    public static bool IsHelper(InvocationExpressionSyntax call, IReadOnlySet<string> helpers) =>
        !IsAssertApi(call) && ShouldCall(call) is null && CalledName(call) is { } name && helpers.Contains(name);

    /// <summary>The <c>Should()</c> call an assertion chain goes through, if it has one.</summary>
    public static InvocationExpressionSyntax? ShouldCall(InvocationExpressionSyntax call)
    {
        for (ExpressionSyntax? at = call; at is not null;)
        {
            if (at is InvocationExpressionSyntax step && CalledName(step) == "Should")
            {
                return step;
            }

            at = at switch
            {
                InvocationExpressionSyntax invocation => invocation.Expression,
                MemberAccessExpressionSyntax member => member.Expression,
                _ => null,
            };
        }

        return null;
    }

    /// <summary>What Shouldly's <c>value.ShouldBe(...)</c> checks, or null for any other call.</summary>
    public static ExpressionSyntax? ShouldlySubject(InvocationExpressionSyntax call) =>
        call.Expression is MemberAccessExpressionSyntax member && member.Name.Identifier.Text is { Length: > 6 } name && name.StartsWith("Should", StringComparison.Ordinal)
            ? member.Expression
            : null;

    /// <summary>The marker block a line of the test is in, or null when no marker precedes it.</summary>
    public static string? Block(MethodDeclarationSyntax? test, SyntaxNode node)
    {
        if (test is null)
        {
            return null;
        }

        return test.DescendantTrivia()
            .Where(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && trivia.SpanStart < node.SpanStart)
            .Select(trivia => trivia.ToString()[2..].Trim())
            .LastOrDefault(Markers.Contains);
    }

    /// <summary>A code element that runs something, so naming it twice is not naming one value twice.</summary>
    public static bool HasEffect(ExpressionSyntax expression) =>
        expression.DescendantNodesAndSelf().Any(node => node
            is InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax or AwaitExpressionSyntax or AssignmentExpressionSyntax
            or PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PostIncrementExpression or (int)SyntaxKind.PostDecrementExpression }
            or PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PreIncrementExpression or (int)SyntaxKind.PreDecrementExpression });

    private static bool IsAssertion(InvocationExpressionSyntax call, IReadOnlySet<string> helpers) =>
        IsAssertApi(call) || ShouldCall(call) is not null || (CalledName(call) is { } name && (CheckName().IsMatch(name) || helpers.Contains(name)));

    // Assert.X(...), CollectionAssert.X(...), Xunit.Assert.X(...), and Shouldly's Should.X(...).
    private static bool IsAssertApi(InvocationExpressionSyntax call) =>
        call.Expression is MemberAccessExpressionSyntax { Expression: var receiver }
        && (receiver is MemberAccessExpressionSyntax qualified ? qualified.Name.Identifier.Text : (receiver as IdentifierNameSyntax)?.Identifier.Text) is { } name
        && (name == "Should" || name.EndsWith("Assert", StringComparison.Ordinal));

    // Whether `outer` is a later step of the chain `inner` is in, rather than a call `inner` is an argument of.
    private static bool ContinuesChain(InvocationExpressionSyntax outer, InvocationExpressionSyntax inner) =>
        outer.Expression.Span.Contains(inner.Span) && ShouldCall(outer) is not null && ShouldCall(outer) == ShouldCall(inner);

    // Verify (mocks and snapshots), Received (NSubstitute), MustHaveHappened (FakeItEasy), QuickCheck (FsCheck),
    // Sample (CsCheck).
    [GeneratedRegex("^(Assert|Verify|Should|Expect|Received|DidNotReceive|MustHaveHappened|MustNotHaveHappened|QuickCheck|Throws|Sample(Async)?$)")]
    private static partial Regex CheckName();
}

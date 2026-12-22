using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Diffra.Guardrails.CSharp.TestStrength;

/// <summary>
/// A file's exemptions from DFG7xx and DFG8xx rules: <c>#pragma warning disable DFG801 // reason</c> up to its
/// <c>restore</c>, or <c>[SuppressMessage(..., "DFG801", Justification = "reason")]</c> on a member or type.
/// </summary>
internal sealed class Exemptions
{
    private readonly List<(string Rule, int From, int To)> _regions = [];

    /// <summary>Reads the exemptions of <paramref name="root"/>. One with no reason, or a pragma never restored, throws.</summary>
    public static Exemptions Read(string path, CompilationUnitSyntax root)
    {
        var read = new Exemptions();
        var open = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var pragma in root.DescendantNodes(descendIntoTrivia: true).OfType<PragmaWarningDirectiveTriviaSyntax>())
        {
            var line = pragma.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
            foreach (var rule in pragma.ErrorCodes.Select(code => code.ToString()).Where(IsStrength))
            {
                if (pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword))
                {
                    var reason = pragma.EndOfDirectiveToken.LeadingTrivia.Concat(pragma.DescendantTrivia()).FirstOrDefault(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)).ToString();
                    if (reason.TrimStart('/').Trim().Length == 0)
                    {
                        throw new FormatException($"{path}:{line}: the exemption from {rule} gives no reason. Add one: #pragma warning disable {rule} // reason");
                    }

                    open.TryAdd(rule, line);
                }
                else if (open.Remove(rule, out var from))
                {
                    read._regions.Add((rule, from, line));
                }
            }
        }

        if (open.Count > 0)
        {
            var (rule, line) = open.First();
            throw new FormatException($"{path}:{line}: the exemption from {rule} runs to the end of the file. Add #pragma warning restore {rule} after the lines it is for.");
        }

        return read;
    }

    public bool Covers(string rule, int line, SyntaxNode node) =>
        _regions.Any(region => region.Rule == rule && region.From < line && line < region.To)
        || node.AncestorsAndSelf().OfType<MemberDeclarationSyntax>().SelectMany(member => member.AttributeLists).SelectMany(list => list.Attributes).Any(attribute => Suppresses(attribute, rule));

    private static bool IsStrength(string rule) => rule.StartsWith("DFG7", StringComparison.Ordinal) || rule.StartsWith("DFG8", StringComparison.Ordinal);

    // Without a Justification it is not an exemption.
    private static bool Suppresses(AttributeSyntax attribute, string rule) =>
        TestSyntax.LastName(attribute.Name) == "SuppressMessage"
        && attribute.ArgumentList?.Arguments is { } arguments
        && arguments.Any(argument => argument.NameEquals is null && Text(argument) is { } id && (id == rule || id.StartsWith(rule + ":", StringComparison.Ordinal)))
        && arguments.Any(argument => argument.NameEquals?.Name.Identifier.Text == "Justification" && !string.IsNullOrWhiteSpace(Text(argument)));

    private static string? Text(AttributeArgumentSyntax argument) => (argument.Expression as LiteralExpressionSyntax)?.Token.ValueText;
}

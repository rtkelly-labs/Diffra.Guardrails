namespace Diffra.Guardrails.Core.TestStrength;

/// <summary>A finding about a test, in the shape docs/adapters.md gives.</summary>
public sealed record TestFinding(
    string Rule,
    string Path,
    int Line,
    int EndLine,
    string? Test,
    string? Block,
    string Scope,
    string Severity,
    bool Gated,
    string Message,
    string Fix);

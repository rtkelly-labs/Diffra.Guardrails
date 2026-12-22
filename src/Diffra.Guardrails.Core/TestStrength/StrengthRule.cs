namespace Diffra.Guardrails.Core.TestStrength;

/// <summary>A rule on what a test checks (DFG7xx) or what its result depends on (DFG8xx), with its public text.</summary>
public sealed record StrengthRule(string Id, string Severity, string Message, string Fix)
{
    public static readonly StrengthRule NoAssertion = new(
        "DFG701",
        "error",
        "This test asserts nothing, so it passes whatever the code returns.",
        "Assert on what the code returned or changed, or delete the test.");

    public static readonly StrengthRule CannotFail = new(
        "DFG702",
        "error",
        "This assertion cannot fail: it does not depend on what the code did.",
        "Compare the result with a value written out in the test.");

    public static readonly StrengthRule OnlyPresence = new(
        "DFG703",
        "warning",
        "This test only checks that a value is there, so any value passes.",
        "Assert on what the value holds, not only that it is there.");

    public static readonly StrengthRule Swallowed = new(
        "DFG704",
        "error",
        "A catch-all handler swallows this assertion's failure.",
        "Let the assertion throw. To check an exception, use the assertion made for it.");

    public static readonly StrengthRule FixedSleep = new(
        "DFG801",
        "error",
        "This test waits a fixed time, which is too short on a busy machine.",
        "Wait for the condition itself, or give the code a clock the test controls.");

    public static readonly StrengthRule WallClock = new(
        "DFG802",
        "error",
        "This test reads the machine's clock, so its result depends on when it runs.",
        "Give the code a fixed time, or a clock the test controls.");

    public static readonly StrengthRule UnseededRandom = new(
        "DFG803",
        "error",
        "This test uses unseeded random values, so a failure cannot be repeated.",
        "Pass a fixed seed, or write the values out.");

    /// <summary>Every rule, in ID order.</summary>
    public static readonly IReadOnlyList<StrengthRule> All =
        [NoAssertion, CannotFail, OnlyPresence, Swallowed, FixedSleep, WallClock, UnseededRandom];
}

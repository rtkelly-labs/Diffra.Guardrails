# Test strength (DFG7xx) and steadiness (DFG8xx)

`diffra-guardrails tests check` reads a repository's C# tests and reports the ones that check nothing, or whose
result depends on something other than the code. It reads syntax only, runs nothing and needs no build.

These rules come before the markers of DFG1xx in value: a test with perfect Arrange, Act and Assert blocks that
asserts nothing is still worthless. They need no markers, so an existing suite can be checked as it stands.

## Rules

| ID | Rule | Gate |
| --- | --- | --- |
| DFG701 | The test asserts nothing, itself or through a method it calls | new and changed tests |
| DFG702 | An assertion cannot fail: it compares a value with itself, a literal with itself, or a new object with null | new and changed tests |
| DFG703 | Every assertion in the test only checks that a value is there (`NotNull`, `NotEmpty`) | warning, never |
| DFG704 | A catch-all handler around an assertion swallows its failure | new and changed tests |
| DFG801 | A fixed wait on the real clock (`Thread.Sleep`, `Task.Delay`) | new and changed tests |
| DFG802 | A read of the machine's clock (`DateTime.Now`, `DateTimeOffset.UtcNow`) | new and changed tests |
| DFG803 | Random values with no seed (`new Random()`, `Random.Shared`) | new and changed tests |

What they leave alone:

- **DFG701:** a method that asserts counts as an assertion wherever it is called, in any file under the root. So do
  mock verification, snapshot `Verify`, property runners (FsCheck, CsCheck) and a `throw` in the test. A test that only
  shows that nothing was thrown is reported: say so with `Should().NotThrow()` or `Record.Exception`.
- **DFG702:** the same *call* on both sides, such as `Assert.Equal(Hash(x), Hash(x))`. That checks that it repeats.
- **DFG704:** a handler for a specific exception, one with a `when` filter, and one that rethrows or asserts.
- **DFG801:** a delay inside a loop, which waits for a condition; one given to `Task.WhenAny`, which is a time limit;
  and one on a `TimeProvider`.

The DFG8xx rules cover the whole test class, so a helper that sleeps is found once, where it sleeps.

Helpers are matched by name, with no type information. A rule can therefore miss a weak test, but should not invent one.
These rules cannot say whether an assertion is a *good* one; mutation testing does that.

## Running it

```text
diffra-guardrails tests check [--root <dir>] [--file <path>]... [--exclude <path>]... [--base <ref>]
                              [--format agent|json] [--payload <file>] [--scope <name>]
```

- `--base <ref>` gates only tests changed since the merge-base with `ref`, so a repository can adopt the rules without
  first fixing every old test. Without it every test counts as new.
- `--file` narrows what is reported. Everything under the root is still read, to find helpers.
- `--payload` writes a [Diffra metrics payload](adapters.md#the-diffra-metrics-payload), methodology `test-strength-v1`:
  per file, per rule, how many findings.
- Exit 0 when no gated finding remains, 1 when one does, and 2 for a usage error, a bad exemption or no tests at all.

## Exemptions

```csharp
#pragma warning disable DFG801 // the child would have written its file by now
        await Task.Delay(TimeSpan.FromSeconds(1.5), token);
#pragma warning restore DFG801
```

Or `[SuppressMessage("Diffra.Guardrails", "DFG801", Justification = "...")]` on a member or type. A pragma with no
reason, or never restored, is an error.

## Numbers

An earlier draft of the vision pencilled in 3xx for assertion strength and 5xx for timing. The rule specifications pull
request gives those ranges to production code, so these families take 7xx and 8xx, which nothing else uses.

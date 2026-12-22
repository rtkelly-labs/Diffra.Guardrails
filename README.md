# Diffra.Guardrails

Constraints that steer people and AI agents toward well-structured tests, emitted as Diffra evidence.

A test written within the rules is short, has one purpose and explains itself when it fails: it is
marked Arrange/Act/Assert (or Given/When/Then), it does one thing, it checks one thing, and its
assertion says why it matters. Each language's checker reports findings an agent can act on, and
counts them as [Diffra](https://github.com/rtkelly-labs/Diffra) evidence so test quality cannot
quietly get worse.

Status: early. The banned dependency check and the C# test strength check are built; the rest is design.

- [VISION.md](VISION.md): what this is, the rules, and why.
- [docs/interventions.md](docs/interventions.md): templates, agent hooks, CI, wrappers, the
  ratchet, and how to tell whether any of it helps.
- [docs/adapters.md](docs/adapters.md): what a language adapter must do, and which existing linter
  rules it reuses.
- [conformance/](conformance/README.md): the cases every adapter must agree on.
- [docs/dependencies.md](docs/dependencies.md): `deps check`, which fails a build that resolves a
  banned package (rules DFG601–DFG602).
- [docs/test-strength.md](docs/test-strength.md): `tests check`, which finds C# tests that check nothing or
  depend on the clock, a fixed wait or unseeded randomness (rules DFG701–DFG704 and DFG801–DFG803).

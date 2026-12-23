# Diffra.Guardrails

Constraints that steer people and AI agents toward well-structured tests, emitted as Diffra evidence.

A test written within the rules is short, has one purpose and explains itself when it fails: it is
marked Arrange/Act/Assert (or Given/When/Then), it does one thing, it checks one thing, and its
assertion says why it matters. Each language's checker reports findings an agent can act on, and
counts them as [Diffra](https://github.com/rtkelly-labs/Diffra) evidence so test quality cannot
quietly get worse.

Status: design. The banned dependency check is the only part built so far.

- [VISION.md](VISION.md): what this is, the rules, and why.
- [docs/interventions.md](docs/interventions.md): templates, agent hooks, CI, wrappers, the
  ratchet, and how to tell whether any of it helps.
- [docs/adapters.md](docs/adapters.md): what a language adapter must do, and which existing linter
  rules it reuses.
- [docs/rule-model.md](docs/rule-model.md): the rule plugin model: adapters, rules, hosts and the
  registry, and what to borrow from slopwatch.
- [conformance/](conformance/README.md): the cases every adapter must agree on.
- [docs/dependencies.md](docs/dependencies.md): `deps check`, which fails a build that resolves a
  banned package (rules DFG601–DFG602).

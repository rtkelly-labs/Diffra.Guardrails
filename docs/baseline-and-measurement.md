# Baseline and measurement

The last two layers of the [interventions](interventions.md): a baseline that existing tests are measured
against and new tests must not fall below, and the measures that show whether any layer helps. The
principles on that page apply here too.

Status: design proposal, 6 November 2026. Nothing here is built yet.

## Baseline and ratchet

### What it does by default

Two template rules files, one per evaluated payload. Diffra applies one threshold set to every
measurement in a Delta, so different budgets need different files.

```json
{
  "id": "diffra.guardrails.test-structure",
  "version": "1.0.0",
  "failAboveAbsoluteIncrease": "0"
}
```

```json
{
  "id": "diffra.guardrails.test-structure-score",
  "version": "1.0.0",
  "warnAboveAbsoluteIncrease": "0"
}
```

- **Absolute budgets only.** A relative threshold against a zero baseline is `needs-review` in
  Diffra, and most per-file counts start at zero.
- **Per file.** Any increase in any rule in any file fails the structure budget, so a fix in one
  file cannot pay for a regression in another.
- **What Diffra adds beyond the gate.** The changed-test gate already stops new violations in the
  tests a change touches. Diffra is the backstop for what that scoping misses (renames, moved files,
  a fixture edited out from under its tests) and the record of the score over time.
- **Exemptions** are counted per rule in the score payload. An increase warns, and the job summary
  lists each new exemption with its reason so a reviewer reads it. File-wide or project-wide
  suppression of a gated rule is rejected outright. Exemptions per agent pull request is tracked in
  section 6, because it is how an agent would game the gate.
- **Known cost of sparse payloads.** A file cleaned to zero shows as `removed`, which Diffra marks
  `needs-review`. Cleaning a file is a good change, so the action reports that case as "cleaned"
  rather than as a problem. Whether a missing measurement can be read as zero is decided per
  measurement: yes for violation counts, no for totals. A per-measurement declaration in Diffra
  would remove the cost.

### Day one, with no friction

1. `diffra-guardrails init` writes the configuration, both rules files and the `AGENTS.md` block.
2. The action goes in with `mode: report`. Nothing can fail.
3. The first push to `main` uploads the first baseline. From then on every pull request is scored
   against the baseline at its merge-base.
4. After the measurement window, switch to `mode: gate`. Only new and changed tests are gated, so
   no existing test has to change for this switch to pass.

**Cost per repository.** `init`, then a one-line change from `report` to `gate`.

**How to measure.** The repository score by rule, by month; and `needs-review` outcomes per pull
request, which should be rare. If they are not, the payload design is wrong.

## Measurement

The question is whether agents' tests get better, not whether the checker finds things. Every
measure has a definition, a denominator and a source, and is collected for at least two weeks
before the intervention it judges is switched on.

**Agent pull requests** are those whose commits carry a `Co-Authored-By:` trailer naming an agent
(Claude Code adds one by default), or that carry an `agent` label. The trailer usually names the
model, which is recorded, because a model change is the largest confounder in any before-and-after
comparison.

| Measure | Definition | Source | Cadence |
| --- | --- | --- | --- |
| Findings per agent PR | Gated findings on the first CI run of an agent PR, by rule, per new or changed test | Run records | Every PR; monthly roll-up |
| First-push pass rate | Share of agent PRs whose first CI run passes the Guardrails gate (in `report` mode: would pass) | Run records | Monthly |
| Edit-time catch | Findings the hook returned, and turns until the file was clean | Local hook log | Sampled |
| Message coverage of new tests | Assertions with a message ÷ assertions, in new tests only | Totals payload | Every PR |
| Exemptions per agent PR | New exemptions, by rule | Score payload | Every PR |
| Mutation score of new tests | Mutants killed per new test, in the modules each PR touched | Stryker.NET, StrykerJS, mutmut on a weekly schedule | Weekly |
| Message usefulness | For a sample of killed mutants whose killing assertion has a message, whether the message alone says what broke | Manual review of 20 a month | Monthly |

- **Mutation score is the outcome.** The other measures show the rules are followed; mutation
  score shows whether following them made tests better at catching faults (Just et al., FSE 2014;
  Petrović et al., ICSE 2021). It runs on a weekly schedule over changed modules only, never per pull
  request, to keep minutes down. It compares tests written under the rules with tests written
  before them in the same modules. If DFG105 makes new tests kill fewer mutants, DFG105 changes.
- **Roll-up.** A monthly scheduled workflow in each repository reads the last month's run records
  through the GitHub API (artifacts expire, so it runs well inside the retention window) and writes
  them as a Diffra metrics payload, so the trend itself is evidence with a baseline.
- **Decision rule.** An intervention stays if its measure moved in the expected direction over two
  windows without the mutation score of new tests falling. Otherwise it is removed and the result
  is written down. A negative result is a result.


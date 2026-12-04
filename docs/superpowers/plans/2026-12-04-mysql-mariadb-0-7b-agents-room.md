# 0-7b - Room in the `AGENTS.md` files - implementation plan

Spec: [`2026-12-03-mysql-mariadb-0-7b-agents-room-design.md`](../specs/2026-12-03-mysql-mariadb-0-7b-agents-room-design.md).

**Goal:** the three `src` files at or under 7,192 bytes, `tests/AGENTS.md` at or under 6,420 and `.github/AGENTS.md` at or under 6,900, with no rule dropped: each sentence of explanation that leaves a rule is on the page the rule links.  Only `AGENTS.md` files, pages of `docs/architecture/` and `tests/README.md` change.

## What the code holds now, against the spec

Measured after the sync with `main` at `e9a0fab8`, with 0-2, 0-3, 0-4a, 0-4b, 0-5, 0-6, 1-1a, 0-1a, 0-1b and 0-1c merged:

| File | Spec's size | Now | Target |
|----|----|----|----|
| `src/SqlSource.Tool/Describing/AGENTS.md` | 7,328 | 7,274 | 7,192 |
| `src/SqlSource.Tool/AGENTS.md` | 7,384 | 7,384 | 7,192 |
| `src/SqlSource/AGENTS.md` | 7,377 | 7,943 | 7,192 |
| `.github/AGENTS.md` | 6,049 | 6,582 | 6,900 |
| `tests/AGENTS.md` | 6,692 | 6,712 | 6,420 |

- `src/SqlSource/AGENTS.md` gained 566 bytes, over the spec's 418: 0-5's engine rule and 1-1a's switch rule, and the property rule names five properties.  So it takes the spec's further trim, the reason of "Do not reference `System.Memory`", and the trims that leave a link are kept short.
- The opening of `generator.md` gains both the opening paragraph and the `System.Memory` reason, as a paragraph of its own above "The pipeline", and the rule links the page itself: the spec's "The pipeline" is about the incremental steps, and the opening is where the page says what bounds the project.
- The first review found that two trims had taken a bound of a rule with them: the `AdditionalText` exception is a file's "up to the step that reads it", and the fan-out rule excepts a path in `RepeatedPaths`.  Both are back in short form, and to pay for them the reason of "A `UnreleasedEngines` parameter never has a default", that the build lists each place that reads the switch once phase 6 removes it, moves to "How the dialect reaches the parse", which gains it.
- "Caching tests", "The settings have two stages", "Records between the steps" (the slice), `tool.md`'s "`--manifest` and `--online`" and "The host", and `postgres-describer.md`'s "Requests and answers" gain a sentence each; every other section already says what leaves.
- `tests/README.md`'s "Fixture projects" gains the clause "whatever the developer's shell or the runner holds", which leaves the rule with the rest of its explanation.
- `.github/AGENTS.md` is under 6,900, so it is not touched.

## Tasks

1. **`src/SqlSource/AGENTS.md`** and `docs/architecture/generator.md`: the spec's ten trims, and the `System.Memory` reason.
2. **`src/SqlSource.Tool/AGENTS.md`** and `docs/architecture/tool.md`: the spec's four trims.
3. **`src/SqlSource.Tool/Describing/AGENTS.md`** and `docs/architecture/postgres-describer.md`: the spec's three trims.
4. **`tests/AGENTS.md`** and `tests/README.md`: the spec's two trims.
5. **The outline**: 0-7b `done` in the units table.
6. **Validate and review**: `./format.sh`, `./pre-commit-validation.sh` (`AgentsFileTests` and the link tests), `branch-review:review` until clean.
7. **The pull request** lists each file's size before and after, and each rule with the section its sentence went to.

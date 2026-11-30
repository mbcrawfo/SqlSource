# Test cleanup phase 88: PostgreSQL Npgsql 8 folds Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Drop the `"Lazy"` row of `AllTypesQueryTests.Int4Array_EachKindOfSequence_RoundTrips` in `tests/DatabaseTests/Postgres.Npgsql8`, which the test review found covered by `Int4Array_LazySequence_IsEnumeratedOnce`.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: the dropped row beside its named cover, read and confirmed, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (PostgreSQL), Npgsql 8.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-88-postgres-npgsql8-folds-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the theory the finding names: its `"Lazy"` row, the arm of `SequenceOf` only that row used, and the lazy sequence in the comment above `SequenceOf`.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the finding and run the guard's "before" half

- [x] F-DatabaseTests.Postgres.Npgsql8-1-01 still holds.  The `"Lazy"` row sends `Enumerable.Range(1, 3).Select(static x => x)` through `InsertWith` and asserts `[1, 2, 3]` in order.  `Int4Array_LazySequence_IsEnumeratedOnce` sends a `CountingSequence` (an `IEnumerable<int>` and no `IList<int>`) through the same helper and asserts `[4, 5, 6]` in order and one enumeration.  The binding is still `value as IList<int> ?? Enumerable.ToArray(value)` (`src/SqlSource/Generation/Emitting/PostgresParameterBinder.cs`), so the row reaches no arm that the cover or the `List` and `ImmutableArray` rows do not.
- [x] No document but the plans and specs of `docs/superpowers/` names the row.  `docs/tech-debt/TD-0089-theories-that-branch-on-their-row.md` lists the theory for its `ordered` branch, which the `HashSet` row keeps, so it stays true.  `tests/DatabaseTests/Postgres/README.md` describes the end-to-end project's lazy row, which stays, and the lazy sequence enumerated once, which the cover keeps.
- [x] Run time of `dotnet test --project tests/DatabaseTests/Postgres.Npgsql8`: see "The guard's results".

### Task 1: Apply the finding

**Files:**
- Modify: `tests/DatabaseTests/Postgres.Npgsql8/AllTypesQueryTests.cs`

- [x] **Step 1:** Drop `[InlineData("Lazy", true)]`, the `"Lazy"` arm of `SequenceOf` and the lazy sequence from the comment above it (F-DatabaseTests.Postgres.Npgsql8-1-01).
- [x] **Step 2:** Run time of `dotnet test --project tests/DatabaseTests/Postgres.Npgsql8`, on the same machine.  The project ignores `SQLSOURCE_TESTS_POSTGRES_IMAGE` and is not a describer project, so no floor run applies.
- [x] **Step 3:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 4:** The pull request gives the change, the dropped row beside its cover and the run times.

## The guard's results

| Finding | Rows dropped | Named cover |
|----|----|----|
| F-DatabaseTests.Postgres.Npgsql8-1-01 | `AllTypesQueryTests.Int4Array_EachKindOfSequence_RoundTrips`, row `[InlineData("Lazy", true)]` | `AllTypesQueryTests.Int4Array_LazySequence_IsEnumeratedOnce` |

| Run | Tests | Runs after a build |
|----|----|----|
| Before | 80 | 17 s, 14 s, 13 s |
| After | 79 | 13 s, 10 s, 9 s |

Every run passed.  The dropped row takes well under a second, so most of the difference is noise: other sessions' builds and test runs shared the machine during both halves.

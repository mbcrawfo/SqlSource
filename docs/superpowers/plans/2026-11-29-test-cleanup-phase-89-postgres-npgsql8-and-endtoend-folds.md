# Test cleanup phase 89: PostgreSQL Npgsql 8 and end-to-end folds Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Drop the `"lazy"` row of `ListQueryTests.ListAccountsByIds_EachKindOfCollection_FindsTheRows` in `tests/DatabaseTests/Postgres/EndToEnd` and in its copy in `tests/DatabaseTests/Postgres.Npgsql8`, which the test review found covered in each project by `ListAccountsByIds_LazySequence_IsEnumeratedOnce`.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: each dropped row beside its named cover, read and confirmed, and each project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (PostgreSQL), Npgsql 10 and Npgsql 8.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-89-postgres-npgsql8-and-endtoend-folds-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the theory the findings name: its `"lazy"` row, in both copies, as the copy rule of both folders' `AGENTS.md` asks.
- The `"lazy"` arm of `ListArguments.CollectionOf` (`tests/DatabaseTests/TestHarness/EndToEnd/ListArguments.cs`) stays, since SQL Server's two copies still pass it; phase 92 removes it with their rows.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the findings and run the guard's "before" half

- [x] F-DatabaseTests.Postgres.EndToEnd-1-11 and F-DatabaseTests.Postgres.Npgsql8-1-02 still hold.  Each `"lazy"` row sends `ListArguments.CollectionOf("lazy", [1, 3])`, `values.Select(static id => id)`, through `ListAccountsByIds` and asserts `[Alice, Carol]`.  The generated count still switches on `ICollection<E>`, `IReadOnlyCollection<E>` and a default arm that copies once with `Enumerable.ToArray` (`src/SqlSource/Generation/Emitting/QueryMethods/ListWriter.cs`), so the row takes the default arm.  `ListAccountsByIds_LazySequence_IsEnumeratedOnce`, in the same class of each project, sends an iterator method's sequence through the same method and arm and asserts `[Bob, Carol]` and one enumeration.
- [x] `CollectionOf` is still called by `tests/DatabaseTests/SqlServer/EndToEnd/ListQueryTests.cs` and `tests/DatabaseTests/SqlServer.SqlClient61/ListQueryTests.cs`, whose rows pass `"lazy"`, so its arm stays.
- [x] No document but the plans and specs of `docs/superpowers/` names the theory.  The lines the spec lists stay true: `tests/DatabaseTests/Postgres.Npgsql8/AGENTS.md` and `tests/DatabaseTests/Postgres/EndToEnd/AGENTS.md` keep the copy rule, which both changes follow; `tests/DatabaseTests/Postgres/README.md` says the class sends a lazy sequence, which the method enumerates once, true through the cover; `tests/DatabaseTests/README.md` names neither the row nor a lazy sequence.
- [x] Run time of `dotnet test --project tests/DatabaseTests/Postgres` and `dotnet test --project tests/DatabaseTests/Postgres.Npgsql8`: see "The guard's results".

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/Postgres/EndToEnd/ListQueryTests.cs`
- Modify: `tests/DatabaseTests/Postgres.Npgsql8/ListQueryTests.cs`

- [x] **Step 1:** Drop `[InlineData("lazy")]` from `ListAccountsByIds_EachKindOfCollection_FindsTheRows` in the end-to-end project (F-DatabaseTests.Postgres.EndToEnd-1-11) and in the Npgsql 8 copy (F-DatabaseTests.Postgres.Npgsql8-1-02).
- [x] **Step 2:** Run time of both projects, on the same machine.  Neither is a describer's test project, so no floor run applies.
- [x] **Step 3:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 4:** The pull request gives the change, the dropped rows beside their covers and the run times.

## The guard's results

| Finding | Rows dropped | Named cover |
|----|----|----|
| F-DatabaseTests.Postgres.EndToEnd-1-11 | `tests/DatabaseTests/Postgres/EndToEnd/ListQueryTests.cs`: `ListQueryTests.ListAccountsByIds_EachKindOfCollection_FindsTheRows`, row `[InlineData("lazy")]` | `ListQueryTests.ListAccountsByIds_LazySequence_IsEnumeratedOnce`, same file |
| F-DatabaseTests.Postgres.Npgsql8-1-02 | `tests/DatabaseTests/Postgres.Npgsql8/ListQueryTests.cs`: `ListQueryTests.ListAccountsByIds_EachKindOfCollection_FindsTheRows`, row `[InlineData("lazy")]` | `ListQueryTests.ListAccountsByIds_LazySequence_IsEnumeratedOnce`, same file |

| Project | Run | Tests | Runs after a build |
|----|----|----|----|
| `tests/DatabaseTests/Postgres` | Before | 2210 (88 skipped) | 1 m 30 s, 1 m 24 s, 1 m 28 s |
| `tests/DatabaseTests/Postgres` | After | 2209 (88 skipped) | 1 m 48 s, 1 m 33 s, 1 m 32 s |
| `tests/DatabaseTests/Postgres.Npgsql8` | Before | 79 | 11 s, 9 s, 9 s |
| `tests/DatabaseTests/Postgres.Npgsql8` | After | 78 | 25 s, 14 s, 14 s |

Every run passed.  Each dropped row takes well under a second, so the difference is noise: other sessions' builds and database tests shared the machine during both halves, more of them during the "after" half.

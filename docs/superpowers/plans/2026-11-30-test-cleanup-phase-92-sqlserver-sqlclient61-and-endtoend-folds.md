# Test cleanup phase 92: SQL Server SqlClient 6.1 and end-to-end folds Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Drop the `"lazy"` row of `ListQueryTests.ListAccountsByIds_EachKindOfCollection_FindsTheRows` in `tests/DatabaseTests/SqlServer/EndToEnd` and in its copy in `tests/DatabaseTests/SqlServer.SqlClient61`, which the test review found covered in each project by `ListAccountsByIds_LazySequence_IsEnumeratedOnce`, and remove the `"lazy"` arm of `ListArguments.CollectionOf`, which then has no caller.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: each dropped row beside its named cover, read and confirmed, and each project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (SQL Server), Microsoft.Data.SqlClient 7 and 6.1.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-92-sqlserver-sqlclient61-and-endtoend-folds-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the theory the findings name: its `"lazy"` row, in both copies, as the copy rule of both folders' `AGENTS.md` asks.
- Remove the `"lazy"` arm of `ListArguments.CollectionOf` (`tests/DatabaseTests/TestHarness/EndToEnd/ListArguments.cs`) and its mention in the method's comment, the condition of F-engines-06; phase 89 already dropped the PostgreSQL callers' rows.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the findings and run the guard's "before" half

- [x] F-engines-06 and F-engines-07 still hold.  Each `"lazy"` row sends `ListArguments.CollectionOf("lazy", [1, 3])`, `values.Select(static id => id)`, through `ListAccountsByIds` and asserts `[Alice, Carol]`.  The generated count still switches on `ICollection<E>`, `IReadOnlyCollection<E>` and a default arm that copies once with `Enumerable.ToArray` (`src/SqlSource/Generation/Emitting/QueryMethods/ListWriter.cs`), so the row takes the default arm.  `ListAccountsByIds_LazySequence_IsEnumeratedOnce`, in the same class of each project, sends an iterator method's sequence through the same method and arm and asserts `[Bob, Carol]` and one enumeration.
- [x] `CollectionOf` is called only by the four list theories; the two PostgreSQL copies no longer pass `"lazy"` (phase 89), so with these two rows gone the arm has no caller.
- [x] No document but the plans and specs of `docs/superpowers/` names the theory.  The lines the spec lists stay true: `tests/DatabaseTests/SqlServer.SqlClient61/AGENTS.md` and `tests/DatabaseTests/SqlServer/EndToEnd/AGENTS.md` keep the copy rule, which both changes follow; `tests/DatabaseTests/SqlServer/README.md` says the class sends a lazy sequence, which the method enumerates once, true through the cover; `tests/DatabaseTests/README.md` names neither the row nor a lazy sequence.
- [x] Run time of `dotnet test --project tests/DatabaseTests/SqlServer` and `dotnet test --project tests/DatabaseTests/SqlServer.SqlClient61`: see "The guard's results".  The spec also names `tests/DatabaseTests/TestHarness`, which is no test project (`IsTestProject` is false), so `dotnet test` finds nothing to run in it; its change is measured through the two projects that run it.

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/SqlServer/EndToEnd/ListQueryTests.cs`
- Modify: `tests/DatabaseTests/SqlServer.SqlClient61/ListQueryTests.cs`
- Modify: `tests/DatabaseTests/TestHarness/EndToEnd/ListArguments.cs`

- [x] **Step 1:** Drop `[InlineData("lazy")]` from `ListAccountsByIds_EachKindOfCollection_FindsTheRows` in the end-to-end project (F-engines-06) and in the SqlClient 6.1 copy (F-engines-07).
- [x] **Step 2:** Remove the `"lazy"` arm of `ListArguments.CollectionOf` and say in its comment that the kind is an array, a `List` or a `HashSet`.
- [x] **Step 3:** Run time of both projects, on the same machine.  Neither is a describer's test project, so no floor run applies.
- [x] **Step 4:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 5:** The pull request gives the change, the dropped rows beside their covers and the run times.

## The guard's results

| Finding | Rows dropped | Named cover |
|----|----|----|
| F-engines-06 | `tests/DatabaseTests/SqlServer/EndToEnd/ListQueryTests.cs`: `ListQueryTests.ListAccountsByIds_EachKindOfCollection_FindsTheRows`, row `[InlineData("lazy")]` | `ListQueryTests.ListAccountsByIds_LazySequence_IsEnumeratedOnce`, same file |
| F-engines-07 | `tests/DatabaseTests/SqlServer.SqlClient61/ListQueryTests.cs`: `ListQueryTests.ListAccountsByIds_EachKindOfCollection_FindsTheRows`, row `[InlineData("lazy")]` | `ListQueryTests.ListAccountsByIds_LazySequence_IsEnumeratedOnce`, same file |

| Project | Run | Tests | Runs after a build |
|----|----|----|----|
| `tests/DatabaseTests/SqlServer` | Before | 2150 (76 skipped) | 5 m 12 s, 6 m 0 s, 5 m 0 s |
| `tests/DatabaseTests/SqlServer` | After | 2149 (76 skipped) | 6 m 34 s, 7 m 8 s, 4 m 50 s |
| `tests/DatabaseTests/SqlServer.SqlClient61` | Before | 94 | 20 s, 18 s, 17 s |
| `tests/DatabaseTests/SqlServer.SqlClient61` | After | 93 | 17 s, 16 s, 16 s |

Every run passed, on the default image.  Each dropped row takes well under a second, so the difference in the SQL Server project is noise: other sessions' builds and database tests shared the machine during both halves.

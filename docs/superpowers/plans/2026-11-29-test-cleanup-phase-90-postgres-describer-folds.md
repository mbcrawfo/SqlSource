# Test cleanup phase 90: PostgreSQL describer folds Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Fold the two theories of `tests/DatabaseTests/Postgres/Describer` that the test review found to hold rows other tests already cover, or two rows that describe one query.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: each dropped row beside its named cover, read and confirmed, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (PostgreSQL).

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-90-postgres-describer-folds-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the theories the findings name; no helper is used by their rows alone (`ShouldPassAsync`, `WalkedAsync` and `ReturnsNullAsync` all have other callers).
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the findings and run the guard's "before" half

- [x] F-DatabaseTests.Postgres.Describer-1-08 still holds.  `NpgsqlCheckTests.DescribeAsync_QueryNpgsqlReadsAsTheLexerDoes_PassesTheCheck` asserts only that the describe has no failure, and the class comment says that every describe of `ColumnTests` that succeeds passes the check.  `ColumnTests.DescribeAsync_UpdateWithoutReturning_IsNone` describes the same UPDATE through `ShouldDescribeAsync`, which fails on any failure; `ColumnTests.DescribeAsync_InsertReturning_IsRowsAndInsertsNothing` the same INSERT with `placed_at` added to its RETURNING; and `ColumnTests.DescribeAsync_QueryOfATable_AsksTablesBetweenColumnsAndTypes` describes `SELECT id FROM users` with no parameter and asserts that `check` ran and nothing failed.
- [x] F-DatabaseTests.Postgres.Describer-2-03 still holds.  The first two rows of `SetOperationTests.DescribeAsync_UnionAllWhoseBranchNamesCrossThePlaces_StaysUnknown` hold the same SQL and differ only in the column whose NULL `ReturnsNullAsync` proves.
- [x] No document but the plans and specs of `docs/superpowers/` names either test.  `src/SqlSource.Tool/Describing/Postgres/AGENTS.md` names `NpgsqlCheckTests` for `CheckAsync_TextNpgsqlWouldSplit_AnswersAnErrorAndRunsNothing`, and `tests/AGENTS.md` for the two classes that share the name; both stay true.
- [x] Run time of `dotnet test --project tests/DatabaseTests/Postgres`: see "The guard's results".

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/Postgres/Describer/NpgsqlCheckTests.cs`
- Modify: `tests/DatabaseTests/Postgres/Describer/SetOperationTests.cs`

- [x] **Step 1:** Drop the rows `"SELECT id, name FROM users"`, `"UPDATE users SET name = @name WHERE id = @id"` and `"INSERT INTO orders (user_id, total) VALUES (@user_id, @total) RETURNING id"` of `DescribeAsync_QueryNpgsqlReadsAsTheLexerDoes_PassesTheCheck` (F-DatabaseTests.Postgres.Describer-1-08).
- [x] **Step 2:** Merge the two rows of `DescribeAsync_UnionAllWhoseBranchNamesCrossThePlaces_StaysUnknown` that hold the same SQL into one, whose premise checks `ReturnsNullAsync` for column 0 and for column 1: the theory takes `params int[] columns` and checks each (F-DatabaseTests.Postgres.Describer-2-03).  The third row is unchanged, and the comment above the test now calls it the second query.
- [x] **Step 3:** Run time of `dotnet test --project tests/DatabaseTests/Postgres`, on the same machine, and the project on the floor image, `SQLSOURCE_TESTS_POSTGRES_IMAGE=postgres:14.24`.  `tests/DatabaseTests/SqlServer` is not touched, so its floor run is not needed.
- [x] **Step 4:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 5:** The pull request gives the change, each dropped row beside its cover and the run times.

## The guard's results

| Finding | Rows dropped | Named cover |
|----|----|----|
| F-DatabaseTests.Postgres.Describer-1-08 | `NpgsqlCheckTests.DescribeAsync_QueryNpgsqlReadsAsTheLexerDoes_PassesTheCheck`, rows `"SELECT id, name FROM users"`, `"UPDATE users SET name = @name WHERE id = @id"`, `"INSERT INTO orders (user_id, total) VALUES (@user_id, @total) RETURNING id"` | `ColumnTests.DescribeAsync_QueryOfATable_AsksTablesBetweenColumnsAndTypes`; `ColumnTests.DescribeAsync_UpdateWithoutReturning_IsNone`; `ColumnTests.DescribeAsync_InsertReturning_IsRowsAndInsertsNothing` |
| F-DatabaseTests.Postgres.Describer-2-03 | `SetOperationTests.DescribeAsync_UnionAllWhoseBranchNamesCrossThePlaces_StaysUnknown`, rows `(…orders o UNION ALL …users u, 0)` and `(…, 1)` | the same theory's merged row `(…orders o UNION ALL …users u, 0, 1)` |

| Run | Image | Tests | Runs after a build |
|----|----|----|----|
| Before | default | 2210 | 2 m 3 s, 2 m 30 s, 1 m 44 s |
| After | default | 2206 | 1 m 26 s, 1 m 28 s, 1 m 22 s, 1 m 22 s |
| After | `postgres:14.24` | 2206 | 1 m 21 s |

Every run passed.  The four fewer test cases take well under a second, so the difference is noise: other phases' builds and test runs shared the machine during the "before" half, which is slower for that reason.

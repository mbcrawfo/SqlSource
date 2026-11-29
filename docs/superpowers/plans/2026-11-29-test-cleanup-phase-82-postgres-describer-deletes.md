# Test cleanup phase 82: PostgreSQL describer deletes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Delete the two tests of `tests/DatabaseTests/Postgres/Describer` that the test review found covered by other tests of the PostgreSQL describer.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: each removed test beside its named cover, read and confirmed, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (PostgreSQL).

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-82-postgres-describer-deletes-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the tests the findings name; no helper is used by them alone (`ColumnsOfAsync`, `AnswersAsync`, `NotNullExpression` and `ScratchSchema.Partitioned` all have other callers).
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the findings and run the guard's "before" half

- [x] F-DatabaseTests.Postgres.Describer-1-02 still holds.  `ColumnTests.DescribeAsync_ExpressionOfAnIntervalWithFields_KeepsTheFields` describes `SELECT '1 day'::interval day to second(3) AS span` and asserts no origin, the name `interval day to second(3)` and precision 3.  The row `"interval day to second(3)", "interval day to second(3)", null, 3, null` of `DescribeAsync_CastWithFieldsOrAnArrayOfAModifier_IsSpelledWithTheModifier` describes the same cast of `NULL` and asserts the name and the facets (null, 3, null).  `DescribeAsync_ExpressionColumns_HaveNoOriginAndSayNothingOfIdentity` asserts that expressions have no origin, and the test that describes `NULL::email_t AS n` and `email::text AS t` that casts have none.
- [x] F-DatabaseTests.Postgres.Describer-1-03 still holds.  `ExpressionTests.DescribeAsync_PartitionedTableAggregate_IsAnswered` describes `SELECT count(*) AS n FROM scratch_parts` and asserts `[NotNullExpression]`.  `ScanTests.DescribeAsync_AggregateOverAPartitionedTable_IsAnswered` describes `SELECT count(*) AS n, 'p' AS k FROM scratch_parts p WHERE p.kind = @kind` on the same table and asserts `NotNullExpression` for both columns through `WalkedAsync`, which also asserts that the plan was walked.
- [x] No document but the plans and specs of `docs/superpowers/` names either test.  The lines that name `ColumnTests` (`docs/architecture/postgres-nullability.md`, for `DescribeAsync_ReturningOldAndNew_KeepsTheHeuristic`) and SQL Server's `ColumnTests` (`docs/architecture/sqlserver-describer.md`, for `ColumnsAsync_JsonAndVector_On2025`) name tests that stay, so they stay true.
- [x] Run time of `dotnet test --project tests/DatabaseTests/Postgres`: see "The guard's results".

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/Postgres/Describer/ColumnTests.cs`
- Modify: `tests/DatabaseTests/Postgres/Describer/ExpressionTests.cs`

- [x] **Step 1:** Delete `ColumnTests.DescribeAsync_ExpressionOfAnIntervalWithFields_KeepsTheFields` and its comment (F-DatabaseTests.Postgres.Describer-1-02).
- [x] **Step 2:** Delete `ExpressionTests.DescribeAsync_PartitionedTableAggregate_IsAnswered` and its comment (F-DatabaseTests.Postgres.Describer-1-03).
- [x] **Step 3:** Run time of `dotnet test --project tests/DatabaseTests/Postgres`, on the same machine, and the project on the floor image, `SQLSOURCE_TESTS_POSTGRES_IMAGE=postgres:14.24`.  `tests/DatabaseTests/SqlServer` is not touched, so its floor run is not needed.
- [x] **Step 4:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 5:** The pull request gives the change, each removed test beside its cover and the run times.

## The guard's results

| Finding | Test removed | Named cover |
|----|----|----|
| F-DatabaseTests.Postgres.Describer-1-02 | `ColumnTests.DescribeAsync_ExpressionOfAnIntervalWithFields_KeepsTheFields` | `ColumnTests.DescribeAsync_CastWithFieldsOrAnArrayOfAModifier_IsSpelledWithTheModifier`, row `"interval day to second(3)"`; `ColumnTests.DescribeAsync_ExpressionColumns_HaveNoOriginAndSayNothingOfIdentity` |
| F-DatabaseTests.Postgres.Describer-1-03 | `ExpressionTests.DescribeAsync_PartitionedTableAggregate_IsAnswered` | `ScanTests.DescribeAsync_AggregateOverAPartitionedTable_IsAnswered` |

| Run | Image | Tests | Runs after a build |
|----|----|----|----|
| Before | default | 2219 | 1 m 34 s, 1 m 39 s, 1 m 47 s |
| After | default | 2217 | 2 m 27 s, 1 m 36 s, 1 m 33 s |
| After | `postgres:14.24` | 2217 | 1 m 41 s |

Every run passed.  The two fewer tests take well under a second, so the difference is noise: other sessions' builds and test runs shared the machine during both halves, and the first "after" run's 2 m 27 s is one of them.

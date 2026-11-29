# Test cleanup phase 81: tests/DatabaseTests/Postgres deletes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Delete the two tests of `PostgresDatabasesTests` that the test review found covered by the end-to-end query tests on the same engine and databases.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: each removed test beside its named cover, read and confirmed, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Npgsql, Testcontainers.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-81-postgres-deletes-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the tests the findings name and the helpers only they used.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the findings and run the guard's "before" half

- [x] F-DatabaseTests.Postgres-1-01 still holds.  `InitializeAsync_EndToEndDatabases_AreSeeded` restates `PostgresDatabases.EndToEndDatabases`, which no other code reads, and counts 2 rows of `all_types`, 3 of `accounts` and 3 of `billing.invoices`.  `AllTypesQueryTests.ListAllTypes_BothRows_ReadsEveryColumn` asserts `rows.Count.ShouldBe(2)` over `SELECT * FROM all_types ORDER BY id`; `AccountQueryTests.ListAccounts_EveryAccount_ReadsTheTableModel` asserts the three seeded accounts by value over `SELECT * FROM accounts ORDER BY id`; `InvoiceQueryTests.ListInvoices_EveryInvoice_ReadsTheTableModel` asserts the three invoices by value over `SELECT * FROM billing.invoices ORDER BY id`.  None of the three skips.
- [x] F-DatabaseTests.Postgres-1-02 still holds.  `InitializeAsync_AllTypes_HasAValueInEveryColumnOfRow1AndNullInEveryColumnButIdOfRow2` counts the null fields of `to_jsonb(t)` per row.  The cover reads both rows and calls `AllTypesRows.ShouldBeTheFullRow` on row 1, a non-null expected value for every property after requiring the model's properties to equal the keys of `FullRow`, and `ShouldBeTheNullRow` on row 2, null in every property but `Id`.
- [x] No document but the plans and specs of `docs/superpowers/` names either test or `EndToEndDatabases` of PostgreSQL.  `tests/DatabaseTests/Postgres/README.md:25` names the class for the image pin and the server's version, which other tests of the class keep, so it stays true.
- [x] Run time of `dotnet test --project tests/DatabaseTests/Postgres`: see "The guard's results".

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/Postgres/PostgresDatabasesTests.cs`
- Modify: `tests/DatabaseTests/Postgres/PostgresDatabases.cs`

- [x] **Step 1:** Delete `PostgresDatabasesTests.InitializeAsync_EndToEndDatabases_AreSeeded` (F-DatabaseTests.Postgres-1-01) and `CountAsync`, which only it called.  Remove `PostgresDatabases.EndToEndDatabases`, which nothing reads once the test is gone; the SQL Server twin is that engine's and stays.
- [x] **Step 2:** Delete `PostgresDatabasesTests.InitializeAsync_AllTypes_HasAValueInEveryColumnOfRow1AndNullInEveryColumnButIdOfRow2` (F-DatabaseTests.Postgres-1-02).  `InitializeAsync_AllTypesRegconfig_IsTheFixedOidOfSimple` stays.
- [x] **Step 3:** The class comment no longer says the class checks that the end-to-end databases are seeded; it names the text search configuration of `all_types` that the remaining test checks.
- [x] **Step 4:** Run time of `dotnet test --project tests/DatabaseTests/Postgres`, on the same machine.
- [x] **Step 5:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 6:** The pull request gives the change, each removed test beside its cover and the run times.

## The guard's results

| Finding | Test removed | Named cover |
|----|----|----|
| F-DatabaseTests.Postgres-1-01 | `PostgresDatabasesTests.InitializeAsync_EndToEndDatabases_AreSeeded` | `AllTypesQueryTests.ListAllTypes_BothRows_ReadsEveryColumn`; `AccountQueryTests.ListAccounts_EveryAccount_ReadsTheTableModel`; `InvoiceQueryTests.ListInvoices_EveryInvoice_ReadsTheTableModel` |
| F-DatabaseTests.Postgres-1-02 | `PostgresDatabasesTests.InitializeAsync_AllTypes_HasAValueInEveryColumnOfRow1AndNullInEveryColumnButIdOfRow2` | `AllTypesQueryTests.ListAllTypes_BothRows_ReadsEveryColumn` |

Runs of `dotnet test --project tests/DatabaseTests/Postgres --no-build` on `postgres:18.6`, after a build.  Other sessions' builds and test runs shared the machine during both halves, so the difference is noise.

| Run | Tests | Runs after a build |
|----|----|----|
| Before | 2219 | 93 s, 83 s, 83 s |
| After | 2217 | 84 s, 84 s, 87 s |

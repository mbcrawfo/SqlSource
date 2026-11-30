# Test cleanup phase 85: tests/DatabaseTests/SqlServer deletes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Delete the three tests of `SqlServerDatabasesTests` that the test review found covered: the run image's tag test by the class's two map tests, and the two seed tests by the end-to-end query tests on the same engine and databases.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: each removed test beside its named cover, read and confirmed, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Microsoft.Data.SqlClient, Testcontainers.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-85-sqlserver-deletes-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the tests the findings name and the helpers only they used.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the findings and run the guard's "before" half

- [x] F-DatabaseTests.SqlServer-1-04 still holds.  `Image_OfTheRun_NamesItsCumulativeUpdate` matches `EngineImage.TagOf(EngineImage.SqlServer.Image)` to `PinnedTag`; `Image_OfTheRun_IsInTheMapOfBuilds` holds that image to be a key of `SqlServerContainer.ImageBuilds`, and `ImageBuilds_EveryImage_IsPinnedAndNotLatest` matches every key's tag, through the same `EngineImage.TagOf`, to the same `PinnedTag`.
- [x] F-engines-01 still holds.  `InitializeAsync_EndToEnd_SeedsEachTable` restates `SqlServerDatabases.EndToEndDatabases`, which no other code reads, and counts 3 accounts, 3 notes, 2 rows of `all_types` and 3 invoices through `CountAsync`, which nothing else calls.  `AccountQueryTests.ListAccounts_Seed_ReadsEveryAccountIntoTheTableModel` asserts the three accounts by value; `InvoiceQueryTests.ListInvoices_Seed_ReadsTheTableModel` the three invoices; `MethodAllTypesTests.ListAllTypes_TheSeed_ReadsBothRows` `rows.Count.ShouldBe(2)`; `NoteQueryTests.ListAccountNotes_AnAccountWithNoNote_HasNulls` every row of `accounts LEFT JOIN notes`, three notes and carol's nulls.  None of the four skips.
- [x] F-engines-02 still holds.  `InitializeAsync_AllTypes_HasAValueInEveryColumnOfRow1AndNullInEveryColumnButTwoOfRow2` counts the null columns of each row of `SELECT * FROM dbo.all_types` through `NullColumnsAsync`, which nothing else calls.  The cover reads both rows and calls `SqlServerAllTypesRows.ShouldBeTheFullRow` on row 1, a non-null expected value for every property after requiring the model's properties to equal the keys of `FullRow`, and `ShouldBeTheNullRow` on row 2, null in every property but `Id` and the rowversion.
- [x] No document but the plans and specs of `docs/superpowers/` names a test of the phase or `EndToEndDatabases` of SQL Server.  `tests/DatabaseTests/SqlServer/README.md:31` says `SqlServerDatabasesTests` fails on a tag of another form, on an image not in the map and on a server whose build differs; the two map tests and `Server_OfTheImage_IsTheBuildTheMapRecords` stay, so it stays true.
- [x] Run time of `dotnet test --project tests/DatabaseTests/SqlServer`: see "The guard's results".

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/SqlServer/SqlServerDatabasesTests.cs`
- Modify: `tests/DatabaseTests/SqlServer/SqlServerDatabases.cs`

- [x] **Step 1:** Delete `SqlServerDatabasesTests.Image_OfTheRun_NamesItsCumulativeUpdate` (F-DatabaseTests.SqlServer-1-04).  Its comment, the rule and the README's pointer, moves to `ImageBuilds_EveryImage_IsPinnedAndNotLatest`, which with `Image_OfTheRun_IsInTheMapOfBuilds` now holds the run's image pinned.
- [x] **Step 2:** Delete `SqlServerDatabasesTests.InitializeAsync_EndToEnd_SeedsEachTable` (F-engines-01) and `CountAsync`, which only it called.  Remove `SqlServerDatabases.EndToEndDatabases`, which nothing reads once the test is gone, as phase 81 removed PostgreSQL's.
- [x] **Step 3:** Delete `SqlServerDatabasesTests.InitializeAsync_AllTypes_HasAValueInEveryColumnOfRow1AndNullInEveryColumnButTwoOfRow2` (F-engines-02) and `NullColumnsAsync`.  `InitializeAsync_NewTypes_OnlyOn2025` stays.
- [x] **Step 4:** The class comment no longer says the class checks that the end-to-end databases are seeded; it names the table of the types of SQL Server 2025 that the remaining test checks.  The usings only the helpers needed go.
- [x] **Step 5:** Run time of `dotnet test --project tests/DatabaseTests/SqlServer`, on the same machine.
- [x] **Step 6:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 7:** The pull request gives the change, each removed test beside its cover and the run times.

## The guard's results

| Finding | Test removed | Named cover |
|----|----|----|
| F-DatabaseTests.SqlServer-1-04 | `SqlServerDatabasesTests.Image_OfTheRun_NamesItsCumulativeUpdate` | `SqlServerDatabasesTests.Image_OfTheRun_IsInTheMapOfBuilds`; `SqlServerDatabasesTests.ImageBuilds_EveryImage_IsPinnedAndNotLatest` |
| F-engines-01 | `SqlServerDatabasesTests.InitializeAsync_EndToEnd_SeedsEachTable` | `AccountQueryTests.ListAccounts_Seed_ReadsEveryAccountIntoTheTableModel`; `InvoiceQueryTests.ListInvoices_Seed_ReadsTheTableModel`; `MethodAllTypesTests.ListAllTypes_TheSeed_ReadsBothRows`; `NoteQueryTests.ListAccountNotes_AnAccountWithNoNote_HasNulls` |
| F-engines-02 | `SqlServerDatabasesTests.InitializeAsync_AllTypes_HasAValueInEveryColumnOfRow1AndNullInEveryColumnButTwoOfRow2` | `MethodAllTypesTests.ListAllTypes_TheSeed_ReadsBothRows` |

Runs of `dotnet test --project tests/DatabaseTests/SqlServer --no-build` on `mcr.microsoft.com/mssql/server:2025-CU9-GDR1-ubuntu-24.04`, after a build, as xUnit reports the duration.  Other sessions' builds and test runs shared the machine during both halves, so the difference is noise.

| Run | Tests | Runs after a build |
|----|----|----|
| Before | 2158 | 5 min 50 s, 4 min 54 s, 4 min 54 s |
| After | 2155 | 4 min 50 s, 4 min 52 s, 6 min 56 s |

# Test cleanup phase 86: tests/DatabaseTests/SqlServer/EndToEnd deletes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Delete the three tests of `NoteQueryTests` and `ModelShapeTests` that the test review found covered by a whole-row or whole-model test of the same class.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: each removed test beside its named cover, read and confirmed, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Microsoft.Data.SqlClient, Testcontainers.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-86-sqlserver-endtoend-deletes-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the tests the findings name and what only they used.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the findings and run the guard's "before" half

- [x] F-DatabaseTests.SqlServer.EndToEnd-2-03 still holds.  `ListAccountNotes_EveryRow_ReadsTheIdsAsAccountIds` asserts each row's `(Id, AccountId)` of `ListAccountNotes` on a closed connection; `ListAccountNotes_AnAccountWithNoNote_HasNulls` asserts every whole `ListAccountNotesDto` of the same call on the same seed, the same `AccountId` values and carol's null `AccountId` included.
- [x] F-engines-04 still holds.  `Build_FolderOverride_ReturnsDateToDateTime` asserts `BillingInvoicesRow` contains `("IssuedOn", DateTime, false)`; `Build_TableOfAnotherSchema_IsNamedWithItsSchema` asserts by `ShouldBeModel` its exact six properties, that one among them.
- [x] F-engines-05 still holds.  `Build_QueryOverride_ReturnsDateToDateTime` asserts `AllTypesDto` contains `("DateValue", DateTime?, true)`; `Build_AllTypes_IsASealedRecordOfEveryColumn` asserts its exact property list, `SqlServerAllTypesRows.AllTypesProperties`, that one among them.
- [x] No document but the plans and specs of `docs/superpowers/` names a removed test.  The lines of `tests/DatabaseTests/SqlServer/README.md` (now 7, 173, 178, 196) and `tests/DatabaseTests/SqlServer/EndToEnd/AGENTS.md` (50) that name `ModelShapeTests` or `NoteQueryTests` describe what stays, so they stay true.
- [x] Run time of `dotnet test --project tests/DatabaseTests/SqlServer`: see "The guard's results".

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/SqlServer/EndToEnd/NoteQueryTests.cs`
- Modify: `tests/DatabaseTests/SqlServer/EndToEnd/ModelShapeTests.cs`

- [x] **Step 1:** Delete `NoteQueryTests.ListAccountNotes_EveryRow_ReadsTheIdsAsAccountIds` (F-DatabaseTests.SqlServer.EndToEnd-2-03) and move its comment, on reading the ids through `FromDatabase` and never passing carol's `NULL` to it, onto the cover.  Remove `using System.Linq;`, which only it used.  The cover keeps its open connection: the class's reads are now five open and four closed either way, so the class comment's "Half the reads … and half a closed one" becomes "About half the reads … and the rest a closed one".
- [x] **Step 2:** Delete `ModelShapeTests.Build_FolderOverride_ReturnsDateToDateTime` (F-engines-04) and `Build_QueryOverride_ReturnsDateToDateTime` (F-engines-05).  `TypedPropertiesOf` and `DateTime` have other uses in the file, so no `using` goes.
- [x] **Step 3:** Run time of `dotnet test --project tests/DatabaseTests/SqlServer`, on the same machine.
- [x] **Step 4:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 5:** The pull request gives the change, each removed test beside its cover and the run times.

## The guard's results

| Finding | Test removed | Named cover |
|----|----|----|
| F-DatabaseTests.SqlServer.EndToEnd-2-03 | `NoteQueryTests.ListAccountNotes_EveryRow_ReadsTheIdsAsAccountIds` | `NoteQueryTests.ListAccountNotes_AnAccountWithNoNote_HasNulls` |
| F-engines-04 | `ModelShapeTests.Build_FolderOverride_ReturnsDateToDateTime` | `ModelShapeTests.Build_TableOfAnotherSchema_IsNamedWithItsSchema` |
| F-engines-05 | `ModelShapeTests.Build_QueryOverride_ReturnsDateToDateTime` | `ModelShapeTests.Build_AllTypes_IsASealedRecordOfEveryColumn` |

Runs of `dotnet test --project tests/DatabaseTests/SqlServer --no-build` on `mcr.microsoft.com/mssql/server:2025-CU9-GDR1-ubuntu-24.04`, after a build, as xUnit reports the duration.  Other sessions' builds and test runs shared the machine during both halves, so the difference is noise.

| Run | Tests | Runs after a build |
|----|----|----|
| Before | 2155 | 5 min 19 s, 7 min 56 s, 4 min 59 s |
| After | 2152 | 7 min 36 s, 5 min 9 s, 4 min 51 s |

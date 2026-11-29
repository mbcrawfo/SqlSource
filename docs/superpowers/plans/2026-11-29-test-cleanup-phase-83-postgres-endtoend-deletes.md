# Test cleanup phase 83: tests/DatabaseTests/Postgres/EndToEnd deletes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Delete the four tests of `NoteQueryTests` and `ModelShapeTests` that the test review found covered by a whole-row or whole-model test of the same class.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: each removed test beside its named cover, read and confirmed, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Npgsql, Testcontainers.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-83-postgres-endtoend-deletes-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the tests the findings name and what only they used.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the findings and run the guard's "before" half

- [x] F-DatabaseTests.Postgres.EndToEnd-1-12 still holds.  `ListAccountNotes_EveryRow_ReadsTheIdsAsAccountIds` asserts each row's `(Id, AccountId)` of `ListAccountNotes` on a closed connection; `ListAccountNotes_AnAccountWithNoNote_HasNulls` asserts every whole `ListAccountNotesDto` of the same call on the same seed, the same `AccountId` values and carol's null `AccountId` included.
- [x] F-DatabaseTests.Postgres.EndToEnd-1-13 still holds.  `Build_FolderOverride_MakesTimestamptzADateTime` asserts `GetInvoiceRow` contains `("PaidAt", DateTime?, true)`; `Build_OutputTypeByFolderFile_IsASealedClass` asserts by `ShouldBeModel` its exact four properties, that one among them.
- [x] F-DatabaseTests.Postgres.EndToEnd-1-14 still holds.  `Build_QueryOverride_ReturnsTimestamptzToDateTime` asserts `AllTypesDto` contains `("TimestamptzValue", DateTime?, true)`; `Build_AllTypes_IsASealedRecordOfEveryColumn` asserts its exact property list, that one among them.
- [x] F-DatabaseTests.Postgres.EndToEnd-1-15 still holds.  `Build_AllTypes_HasNpgsql10sTypes` asserts five properties of `AllTypesDto`; the same cover lists all five with the same types and nullability.
- [x] No document but the plans and specs of `docs/superpowers/` names a removed test.  The lines of `tests/DatabaseTests/Postgres/README.md` (7, 144, 150, 167) and `tests/DatabaseTests/Postgres/EndToEnd/AGENTS.md` (45) that name `ModelShapeTests` or `NoteQueryTests` describe what stays, so they stay true.
- [x] Run time of `dotnet test --project tests/DatabaseTests/Postgres`: see "The guard's results".

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/Postgres/EndToEnd/NoteQueryTests.cs`
- Modify: `tests/DatabaseTests/Postgres/EndToEnd/ModelShapeTests.cs`

- [x] **Step 1:** Delete `NoteQueryTests.ListAccountNotes_EveryRow_ReadsTheIdsAsAccountIds` (F-DatabaseTests.Postgres.EndToEnd-1-12) and move its comment, on reading the ids through `FromDatabase` and never passing carol's `NULL` to it, onto the cover.  Remove `using System.Linq;`, which only it used.  The class comment's "half the tests give the method an open connection and half a closed one" stays true: five and five.
- [x] **Step 2:** Delete `ModelShapeTests.Build_FolderOverride_MakesTimestamptzADateTime` (F-DatabaseTests.Postgres.EndToEnd-1-13), `Build_QueryOverride_ReturnsTimestamptzToDateTime` (F-DatabaseTests.Postgres.EndToEnd-1-14) and `Build_AllTypes_HasNpgsql10sTypes` (F-DatabaseTests.Postgres.EndToEnd-1-15).  `TypedPropertiesOf`, `IPNetwork` and `NpgsqlRange` have other uses in the file, so no `using` goes.
- [x] **Step 3:** Run time of `dotnet test --project tests/DatabaseTests/Postgres`, on the same machine.
- [x] **Step 4:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 5:** The pull request gives the change, each removed test beside its cover and the run times.

## The guard's results

| Finding | Test removed | Named cover |
|----|----|----|
| F-DatabaseTests.Postgres.EndToEnd-1-12 | `NoteQueryTests.ListAccountNotes_EveryRow_ReadsTheIdsAsAccountIds` | `NoteQueryTests.ListAccountNotes_AnAccountWithNoNote_HasNulls` |
| F-DatabaseTests.Postgres.EndToEnd-1-13 | `ModelShapeTests.Build_FolderOverride_MakesTimestamptzADateTime` | `ModelShapeTests.Build_OutputTypeByFolderFile_IsASealedClass` |
| F-DatabaseTests.Postgres.EndToEnd-1-14 | `ModelShapeTests.Build_QueryOverride_ReturnsTimestamptzToDateTime` | `ModelShapeTests.Build_AllTypes_IsASealedRecordOfEveryColumn` |
| F-DatabaseTests.Postgres.EndToEnd-1-15 | `ModelShapeTests.Build_AllTypes_HasNpgsql10sTypes` | `ModelShapeTests.Build_AllTypes_IsASealedRecordOfEveryColumn` |

Runs of `dotnet test --project tests/DatabaseTests/Postgres --no-build` on `postgres:18.6`, after a build.  Other sessions' builds and test runs shared the machine during both halves, so the difference is noise.

| Run | Tests | Runs after a build |
|----|----|----|
| Before | 2217 | 117 s, 91 s, 91 s |
| After | 2213 | 101 s, 95 s, 125 s |

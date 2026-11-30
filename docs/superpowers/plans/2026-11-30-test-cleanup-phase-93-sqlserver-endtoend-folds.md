# Test cleanup phase 93: SQL Server end-to-end folds Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Fold three theories of `SynchronousBatchTests` in `tests/DatabaseTests/SqlServer/EndToEnd`: drop the `"on"` row of `InsertNoteAtALevelSync_DuplicateKeyInTheSecondChunk_LeavesNothing`, which `InsertNoteSync_DuplicateKeyInTheSecondChunk_LeavesNothing` covers, and have `LevelsAndSessionLevels` leave out the pairs whose levels are equal, which assert nothing of the restore in the two theories that read it.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: each dropped row beside its named cover, read and confirmed, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (SQL Server), Microsoft.Data.SqlClient.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-93-sqlserver-endtoend-folds-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only `tests/DatabaseTests/SqlServer/EndToEnd/SynchronousBatchTests.cs`.  `BatchQueryTests` keeps its own `LevelsAndSessionLevels` and every row, as the spec's "Left out" says.
- `InsertNoteAtALevelSync_DuplicateKeyInTheSecondChunk_LeavesNothing` is the cover of F-DatabaseTests.SqlServer.EndToEnd-2-06: it keeps its five isolation-level rows and every assertion.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the findings and run the guard's "before" half

- [x] F-DatabaseTests.SqlServer.EndToEnd-2-04 still holds.  The `"on"` row runs `InsertNoteDefaultLevelSync` through `InsertAtLevel`; `on` is the default `transaction` and no settings file of `tests/DatabaseTests/SqlServer` sets another, so `InsertNoteSync` runs the same mode.  `InsertNoteSync_DuplicateKeyInTheSecondChunk_LeavesNothing` passes the same `DuplicateInTheSecondChunk()` and makes the same four assertions: `ItemIndex` 1200, the duplicate key's `Number`, an empty table and no open transaction.  The asynchronous twin in `BatchQueryTests` has no `"on"` row.
- [x] F-DatabaseTests.SqlServer.EndToEnd-2-05 and F-DatabaseTests.SqlServer.EndToEnd-2-06 still hold.  `LevelsAndSessionLevels` pairs each of the six levels with `"read committed"` and `"repeatable read"`, and `LevelNumber` gives 2 for both `"read committed"` and `"on"` and 3 for `"repeatable read"`, so three pairs start the session at the level the method's transaction runs at.  In those rows the restore's assertion, `SessionLevel(connection, null).ShouldBe(LevelNumber(before))`, holds whether or not the method sets the level back.  The theories' other assertions are made for the same level by its other row: the level of the rows for `OnAnOpenConnection`, and `ItemIndex` 2 and an empty table for `DuplicateKeyAtItemTwo`.  `InsertNoteAtALevelSync_TwoItems_RunsAtThatLevel` and `InsertNoteAtALevelSync_DuplicateKeyInTheSecondChunk_LeavesNothing`, the other named covers, are unchanged but for the row F-2-04 drops, which is not what makes the latter a cover.
- [x] Only the two synchronous theories read `SynchronousBatchTests.LevelsAndSessionLevels`; `BatchQueryTests` has its own, which stays.
- [x] No document but the plans and specs of `docs/superpowers/` names a test of the phase.  `tests/DatabaseTests/SqlServer/README.md`, the line on `SynchronousBatchTests`, says the class runs a duplicate key in the second chunk under `on` and each isolation level, and holds that the method leaves the session at the level it found on an open connection and after a duplicate key: still true, through `InsertNoteSync_DuplicateKeyInTheSecondChunk_LeavesNothing`, which runs under `on`, and the rows whose levels differ.
- [x] Run time of `dotnet test --project tests/DatabaseTests/SqlServer`: see "The guard's results".

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/SqlServer/EndToEnd/SynchronousBatchTests.cs`

- [x] **Step 1:** Drop `[InlineData("on")]` from `InsertNoteAtALevelSync_DuplicateKeyInTheSecondChunk_LeavesNothing` and the words "and under on" from its comment, as `BatchQueryTests`' twin has it (F-2-04).
- [x] **Step 2:** Have `LevelsAndSessionLevels` add a pair only when `LevelNumber(level)` differs from `LevelNumber(before)`, and say so in its comment and in the comment of `InsertNoteAtALevelSync_OnAnOpenConnection_LeavesTheSessionsLevelAsItFound` (F-2-05, F-2-06).  Each theory goes from 12 rows to 9.
- [x] **Step 3:** Run time of the project, on the same machine.  It is not a describer's test project, so no floor run applies.
- [x] **Step 4:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 5:** The pull request gives the change, the dropped rows beside their covers and the run times.

## The guard's results

| Finding | Rows dropped | Named cover |
|----|----|----|
| F-DatabaseTests.SqlServer.EndToEnd-2-04 | `SynchronousBatchTests.InsertNoteAtALevelSync_DuplicateKeyInTheSecondChunk_LeavesNothing`, row `[InlineData("on")]` | `SynchronousBatchTests.InsertNoteSync_DuplicateKeyInTheSecondChunk_LeavesNothing`, same file |
| F-DatabaseTests.SqlServer.EndToEnd-2-05 | `SynchronousBatchTests.InsertNoteAtALevelSync_OnAnOpenConnection_LeavesTheSessionsLevelAsItFound`, rows `("read committed", "read committed")`, `("repeatable read", "repeatable read")` and `("on", "read committed")` | The same theory's rows where the levels differ, and `SynchronousBatchTests.InsertNoteAtALevelSync_TwoItems_RunsAtThatLevel`, same file |
| F-DatabaseTests.SqlServer.EndToEnd-2-06 | `SynchronousBatchTests.InsertNoteAtALevelSync_DuplicateKeyAtItemTwo_LeavesTheSessionsLevelAsItFound`, rows `("read committed", "read committed")`, `("repeatable read", "repeatable read")` and `("on", "read committed")` | The same theory's rows where the levels differ, and `SynchronousBatchTests.InsertNoteAtALevelSync_DuplicateKeyInTheSecondChunk_LeavesNothing`, same file |

| Project | Run | Tests | Runs after a build |
|----|----|----|----|
| `tests/DatabaseTests/SqlServer` | Before | 2149 (76 skipped) | 4 m 58 s, 4 m 47 s, 4 m 47 s |
| `tests/DatabaseTests/SqlServer` | After | 2142 (76 skipped) | 4 m 46 s, 4 m 46 s, 4 m 47 s |

Every run passed, on the default image.  Seven rows are gone, each well under a second, so the difference is within the runs' spread.

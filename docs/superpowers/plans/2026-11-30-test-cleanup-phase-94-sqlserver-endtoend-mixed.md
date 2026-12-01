# Test cleanup phase 94: SQL Server end-to-end mixed Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Delete three tests of `tests/DatabaseTests/SqlServer/EndToEnd` that others cover, one of `BatchQueryTests` and two of `RunTimeArgumentTests`, and fold `BatchQueryTests.InsertNoteAtALevel_DuplicateKeyAtItemTwo_LeavesTheSessionsLevelAsItFound` from 16 rows to 4.  By the owner's decision on phase 93's review finding R1-F1, also leave out of `BatchQueryTests.LevelsAndSessionLevels` the pairs whose levels are equal, as phase 93 did in `SynchronousBatchTests`.

**Architecture:** Changes to tests and to their readme only.  No mutation scope runs these tests, so the guard is covers and run time: each removed test or row beside its named cover, read and confirmed, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (SQL Server), Microsoft.Data.SqlClient.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-94-sqlserver-endtoend-mixed-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only `BatchQueryTests.cs`, `RunTimeArgumentTests.cs` and `tests/DatabaseTests/SqlServer/README.md`.  The named covers keep every assertion and row that makes them covers.
- The spec has `LevelsAndSessionLevels` keep its 16 rows for the open-connection theory.  The owner's later decision takes it to 12, and wins.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the findings and run the guard's "before" half

- [x] F-DatabaseTests.SqlServer.EndToEnd-1-01 still holds.  `InsertNote_DuplicateKeyInTheCallersTransaction_LeavesTheOtherItemsInIt` passes the same items through the same method in the caller's transaction, asserts `ItemIndex` 2 and that the transaction is open, and commits it.  `InsertNote_DuplicateKeyInTheSecondChunkOfTheCallersTransaction_LeavesItsRollbackToTheCaller` asserts that the caller's rollback after an item's error leaves nothing.
- [x] F-DatabaseTests.SqlServer.EndToEnd-1-02 still holds.  In the generator, a copy's level is only the argument of `BeginTransaction` in `BatchWriter.AppendBegin`, the rollback is `AppendRollback` for each, and the restore is one block, written by `ExecutionCapabilityWriter.AppendIsolationLevelRestore` into the `finally` that closes the connection, whose `switch` is over the level read before.
- [x] F-DatabaseTests.SqlServer.EndToEnd-2-01 still holds.  The row `Outcome.IsCancelled` of `OpenConnection_AfterTheMethod_IsLeftOpen` makes the same connection, opens it and calls `CancelledWhileItRunsAsync(connection, null)` through `CallAsync`, and every assertion of the test is in that helper.
- [x] F-DatabaseTests.SqlServer.EndToEnd-2-02 still holds.  `TouchAccountSync_RowLockedPastACommandTimeoutOfOneSecond_ThrowsWhatTheAsyncMethodThrows` makes the same asynchronous call under the same lock as `expected`, and asserts its type, its number -2, through the synchronous one's, and its message.
- [x] The four pairs of equal levels assert nothing of the restore, by `LevelNumber`, and their other assertion, the level of the rows, is made for each copy by the pair that stays.
- [x] Run time of `dotnet test --project tests/DatabaseTests/SqlServer`: see "The guard's results".

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/SqlServer/EndToEnd/BatchQueryTests.cs`
- Modify: `tests/DatabaseTests/SqlServer/EndToEnd/RunTimeArgumentTests.cs`
- Modify: `tests/DatabaseTests/SqlServer/README.md`

- [x] **Step 1:** Delete `InsertNote_DuplicateKeyInTheCallersTransaction_LeavesItsRollbackToTheCaller` (F-1-01).
- [x] **Step 2:** Give `InsertNoteAtALevel_DuplicateKeyAtItemTwo_LeavesTheSessionsLevelAsItFound` its four `InlineData` rows, and reword the readme, whose sentence said each level (F-1-02).
- [x] **Step 3:** Have `LevelsAndSessionLevels` add a pair only when `LevelNumber(level)` differs from `LevelNumber(before)`, and say so in its comment and in the open-connection theory's (the owner's decision).
- [x] **Step 4:** Delete `TouchAccount_TokenCancelledWhileItWaitsOnALock_ThrowsSqlException` and move its comment onto `CancelledWhileItRunsAsync` (F-2-01).
- [x] **Step 5:** Delete `TouchAccount_RowLockedPastACommandTimeoutOfOneSecond_ThrowsTheTimeout`, and say in the class comment and the readme that `SynchronousMethodTests` holds the asynchronous method's timeout beside the synchronous one's (F-2-02).
- [x] **Step 6:** Run time of the project, on the same machine.  No describer's test changed, so no floor run applies.
- [x] **Step 7:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 8:** The pull request gives the change, the removed tests and rows beside their covers and the run times.

## The guard's results

Names without a class are of `BatchQueryTests` for 1-01, 1-02 and the owner's decision, and of `RunTimeArgumentTests` for 2-01 and 2-02.

| Finding | Test removed, or rows dropped | Named cover |
|----|----|----|
| F-DatabaseTests.SqlServer.EndToEnd-1-01 | `InsertNote_DuplicateKeyInTheCallersTransaction_LeavesItsRollbackToTheCaller` | `InsertNote_DuplicateKeyInTheCallersTransaction_LeavesTheOtherItemsInIt` and `InsertNote_DuplicateKeyInTheSecondChunkOfTheCallersTransaction_LeavesItsRollbackToTheCaller` |
| F-DatabaseTests.SqlServer.EndToEnd-1-02 | `InsertNoteAtALevel_DuplicateKeyAtItemTwo_LeavesTheSessionsLevelAsItFound`, the 12 rows other than `("serializable", "read committed")`, `("on", "repeatable read")`, `("serializable, repository", "read committed")` and `("on, repository", "repeatable read")` | `InsertNoteAtALevel_OnAnOpenConnection_LeavesTheSessionsLevelAsItFound` |
| Owner's decision (phase 93's R1-F1) | `InsertNoteAtALevel_OnAnOpenConnection_LeavesTheSessionsLevelAsItFound`, rows `("read committed", "read committed")`, `("repeatable read", "repeatable read")`, `("on", "read committed")` and `("on, repository", "read committed")` | The same theory's row of each copy from the other session level |
| F-DatabaseTests.SqlServer.EndToEnd-2-01 | `TouchAccount_TokenCancelledWhileItWaitsOnALock_ThrowsSqlException` | `OpenConnection_AfterTheMethod_IsLeftOpen`, row `Outcome.IsCancelled` |
| F-DatabaseTests.SqlServer.EndToEnd-2-02 | `TouchAccount_RowLockedPastACommandTimeoutOfOneSecond_ThrowsTheTimeout` | `SynchronousMethodTests.TouchAccountSync_RowLockedPastACommandTimeoutOfOneSecond_ThrowsWhatTheAsyncMethodThrows` |

With the generator's `RestoresSessionIsolation` turned off for the check, and put back after it, each of the 16 rows that the two theories keep fails: the 12 of the open-connection theory and the 4 of the duplicate key's.

| Project | Run | Tests | Runs after a build |
|----|----|----|----|
| `tests/DatabaseTests/SqlServer` | Before | 2142 (76 skipped) | 5 m 22 s, 4 m 06 s, 4 m 19 s |
| `tests/DatabaseTests/SqlServer` | After | 2123 (76 skipped) | 5 m 05 s, 3 m 59 s, 3 m 54 s |

Each of these runs passed, on the default image.  Containers of another phase's runs came and went on the machine during the before runs, so the times are noisy.

A first "before" run is left out of the table: the machine slept for 8 h 37 m of its 8 h 43 m, and one of its 2142 tests failed.  Only the run's summary was kept, so the test is not known.  The sleep is the likely cause, though not shown to be: the same tree, rebuilt, passed all three runs above.

# Test cleanup phase 91: PostgreSQL end-to-end, mixed actions Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Remove twelve tests of `tests/DatabaseTests/Postgres/EndToEnd` and fold two rows of a thirteenth, each of which the test review found covered by a named test of the same project.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: each removed test or row beside its named cover, read and confirmed, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (PostgreSQL), Npgsql 10.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-91-postgres-endtoend-mixed-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the tests the findings name, and the helpers and comments only they made true.
- A cover keeps every assertion and row that makes it one; F-engines-08 adds one to its cover.
- The Npgsql 8 copy of `AllTypesQueryTests` and the asynchronous twin in `BatchQueryTests` are left as they are, as the spec's "Left out" says.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the findings and run the guard's "before" half

- [x] F-DatabaseTests.Postgres.EndToEnd-1-01 to 1-08 still hold.  The `ListAs*` methods of `Queries/Collections.sql` and the `NumbersAs*` methods of `Queries/RowBuffers.sql` are each the marker of their collection type with the default array pool, and `RowBufferQueryTests` hands each of the eight to `RowBufferReads`, which asserts the returned type and the rows at seven counts, on open and closed connections.  `ListAsImmutableList` and `ListAsIImmutableList` read through no row buffer and stay.  The ten methods stay, since `MethodShapeTests`, `StreamingQueryTests`, `ListQueryTests`, `RepositoryQueryTests` and `SynchronousMethodTests` read them.
- [x] F-DatabaseTests.Postgres.EndToEnd-1-09 and 1-10 still hold.  The binding is still `value as int[] ?? Enumerable.ToArray(value)` (`src/SqlSource/Generation/Emitting/ParameterBinder.cs`).  `EveryTypeTests.InsertEveryType_FullRow_ReadsEveryValueBack` sends row 1's `int[] {1, 2, 3}` through `InsertEveryType`, and `InsertEveryType_NullRow_ReadsEveryNullBack` row 2, whose `Int4ArrayValue` is null; `Int4Array_LazySequence_IsEnumeratedOnce` sends a non-array sequence through the `ToArray` arm, which the List, ImmutableArray and HashSet rows also take.
- [x] F-DatabaseTests.Postgres.EndToEnd-2-01 still holds: `TouchAccountSync_InATransaction_IsUndoneByItsRollback` makes the same call on the same row in a transaction and asserts the count, the open connection, a new xmin in the transaction and the old one after the rollback.  `UpdatedInThisTransaction` stays, as the verifier's condition says: `TouchAccountQuietlySync_InATransaction_UpdatesTheRow` calls it.
- [x] F-DatabaseTests.Postgres.EndToEnd-2-02 still holds: `InsertNoteSync_DuplicateKeyInTheSecondChunk_LeavesNothing` makes the theory's four assertions on the same input, and `InsertNoteAtALevelSync_TwoItems_RunsAtThatLevel` reads each level back.  `InsertAtLevel` and `DuplicateInTheSecondChunk` stay, since those tests use them.
- [x] F-engines-08 still holds: `SynchronousMethodTests.TouchAccountSync_RowLockedPastACommandTimeoutOfOneSecond_ThrowsWhatTheAsyncMethodThrows` makes the same asynchronous call first, under the same lock through `RunTimeTests.HoldAsync`, and asserts its `NpgsqlException` and inner `TimeoutException`; it lacked only the asynchronous connection's state.  `HoldAsync` stays, since that test and `BatchQueryTests` call it; `RunTimeTests.LockedAccountId` goes, since only the removed test read it.
- [x] No document but the plans and specs of `docs/superpowers/` names a removed test.  `docs/tech-debt/TD-0089-theories-that-branch-on-their-row.md` stays true: the fold keeps the `HashSet` row, whose `ordered` is false.  `tests/DatabaseTests/Postgres/EndToEnd/AGENTS.md` names `WriteSideLeftOut` of `AllTypesQueryTests`, which stays.
- [x] Run time of `dotnet test --project tests/DatabaseTests/Postgres`: see "The guard's results".

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/Postgres/EndToEnd/CollectionQueryTests.cs`
- Modify: `tests/DatabaseTests/Postgres/EndToEnd/AllTypesQueryTests.cs`
- Modify: `tests/DatabaseTests/Postgres/EndToEnd/SynchronousMethodTests.cs`
- Modify: `tests/DatabaseTests/Postgres/EndToEnd/SynchronousBatchTests.cs`
- Modify: `tests/DatabaseTests/Postgres/EndToEnd/RunTimeTests.cs`
- Modify: `tests/DatabaseTests/Postgres/README.md`

- [x] **Step 1:** Delete the eight `CollectionQueryTests` of the types that read through the row buffer (1-01 to 1-08), and rewrite the class comment for the two immutable lists that stay, pointing to `RowBufferQueryTests` and `MethodShapeTests`.
- [x] **Step 2:** Drop the rows `"Array"` and `"Lazy"` of `Int4Array_EachKindOfSequence_RoundTrips` and their arms of `SequenceOf`, saying in its comment which tests send an array and a lazy sequence (1-09); delete `Int4Array_Null_IsNull` (1-10).
- [x] **Step 3:** Delete `TouchAccountSync_OneRowInATransaction_Returns1` (2-01) and `InsertNoteAtALevelSync_DuplicateKeyInTheSecondChunk_LeavesNothing` (2-02).
- [x] **Step 4:** Add `asyncConnection.State.ShouldBe(ConnectionState.Closed)` to the timeout test of `SynchronousMethodTests`, then delete `RunTimeTests.TouchAccount_RowLockedPastACommandTimeoutOfOneSecond_Throws` and `RunTimeTests.LockedAccountId`, and rewrite `RunTimeTests`' class comment, which named the timeout and the row lock, and the comment on `SynchronousMethodTests.LockedAccountId`, which pointed to `RunTimeTests` (F-engines-08).
- [x] **Step 5:** In `tests/DatabaseTests/Postgres/README.md`: take `CollectionQueryTests` out of the list of classes that run each query of their files and give it a line of its own (1-08); the kinds `AllTypesQueryTests` sends lose the array and null, which `EveryTypeTests` sends (1-09, 1-10); `SynchronousBatchTests` loses "each isolation level" from its duplicate-key clause (2-02); the `commandTimeout` clause moves from `RunTimeTests` to `SynchronousMethodTests` (F-engines-08).
- [x] **Step 6:** Run time after the change, on the same machine.  The project is not a describer's test project alone, and no describer test changed, so no floor run applies.
- [x] **Step 7:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 8:** The pull request gives the change, each removed test or row beside its cover, and the run times.

## The guard's results

| Finding | Action | Test removed, or rows dropped | Named cover |
|----|----|----|----|
| F-DatabaseTests.Postgres.EndToEnd-1-01 | delete | `CollectionQueryTests.ListAsArray_EveryAccount_ReturnsAnArray` | `RowBufferQueryTests.NumbersAsArray_EachCount_ReturnsOneToTheCountAsItsNoPoolTwinDoes` |
| F-DatabaseTests.Postgres.EndToEnd-1-02 | delete | `CollectionQueryTests.ListAsIEnumerable_EveryAccount_ReturnsAnIEnumerable` | `RowBufferQueryTests.NumbersAsIEnumerable_EachCount_ReturnsOneToTheCountAsItsNoPoolTwinDoes` |
| F-DatabaseTests.Postgres.EndToEnd-1-03 | delete | `CollectionQueryTests.ListAsIReadOnlyCollection_EveryAccount_ReturnsAnIReadOnlyCollection` | `RowBufferQueryTests.NumbersAsIReadOnlyCollection_EachCount_ReturnsOneToTheCountAsItsNoPoolTwinDoes` |
| F-DatabaseTests.Postgres.EndToEnd-1-04 | delete | `CollectionQueryTests.ListAsIReadOnlyList_EveryAccount_ReturnsAnIReadOnlyList` | `RowBufferQueryTests.NumbersAsIReadOnlyList_EachCount_ReturnsOneToTheCountAsItsNoPoolTwinDoes` |
| F-DatabaseTests.Postgres.EndToEnd-1-05 | delete | `CollectionQueryTests.ListAsICollection_EveryAccount_ReturnsAnICollection` | `RowBufferQueryTests.NumbersAsICollection_EachCount_ReturnsOneToTheCountAsItsNoPoolTwinDoes` |
| F-DatabaseTests.Postgres.EndToEnd-1-06 | delete | `CollectionQueryTests.ListAsIList_EveryAccount_ReturnsAnIList` | `RowBufferQueryTests.NumbersAsIList_EachCount_ReturnsOneToTheCountAsItsNoPoolTwinDoes` |
| F-DatabaseTests.Postgres.EndToEnd-1-07 | delete | `CollectionQueryTests.ListAsList_EveryAccount_ReturnsAList` | `RowBufferQueryTests.NumbersAsList_EachCount_ReturnsOneToTheCountAsItsNoPoolTwinDoes` |
| F-DatabaseTests.Postgres.EndToEnd-1-08 | delete | `CollectionQueryTests.ListAsImmutableArray_EveryAccount_ReturnsAnImmutableArray` | `RowBufferQueryTests.NumbersAsImmutableArray_EachCount_ReturnsOneToTheCountAsItsNoPoolTwinDoes` |
| F-DatabaseTests.Postgres.EndToEnd-1-09 | fold | `AllTypesQueryTests.Int4Array_EachKindOfSequence_RoundTrips`, rows `("Array", true)` and `("Lazy", true)` | `EveryTypeTests.InsertEveryType_FullRow_ReadsEveryValueBack`; `AllTypesQueryTests.Int4Array_LazySequence_IsEnumeratedOnce` |
| F-DatabaseTests.Postgres.EndToEnd-1-10 | delete | `AllTypesQueryTests.Int4Array_Null_IsNull` | `EveryTypeTests.InsertEveryType_NullRow_ReadsEveryNullBack` |
| F-DatabaseTests.Postgres.EndToEnd-2-01 | delete | `SynchronousMethodTests.TouchAccountSync_OneRowInATransaction_Returns1` | `SynchronousMethodTests.TouchAccountSync_InATransaction_IsUndoneByItsRollback` |
| F-DatabaseTests.Postgres.EndToEnd-2-02 | delete | `SynchronousBatchTests.InsertNoteAtALevelSync_DuplicateKeyInTheSecondChunk_LeavesNothing`, three rows | `SynchronousBatchTests.InsertNoteSync_DuplicateKeyInTheSecondChunk_LeavesNothing`; `SynchronousBatchTests.InsertNoteAtALevelSync_TwoItems_RunsAtThatLevel` |
| F-engines-08 | delete | `RunTimeTests.TouchAccount_RowLockedPastACommandTimeoutOfOneSecond_Throws` | `SynchronousMethodTests.TouchAccountSync_RowLockedPastACommandTimeoutOfOneSecond_ThrowsWhatTheAsyncMethodThrows`, which now also asserts the asynchronous connection closed |

Each cover is in the same folder, `tests/DatabaseTests/Postgres/EndToEnd/`, and was read and confirmed against the finding.

| Project | Run | Tests | Runs after a build |
|----|----|----|----|
| `tests/DatabaseTests/Postgres` | Before | 2205 (88 skipped) | 1 m 56 s, 2 m 25 s, 1 m 43 s |
| `tests/DatabaseTests/Postgres` | After | 2189 (88 skipped) | 1 m 26 s, 1 m 22 s, 1 m 21 s |
| `tests/DatabaseTests/Postgres` | Before, again after the "after" runs | 2205 (88 skipped) | 1 m 23 s, 1 m 39 s, 1 m 47 s |

Every run passed, and 16 test cases went: eight facts, two rows, two facts, three rows and one fact.  The "before" half was measured again after the "after" half, on the tree with the test files of the base put back, since other sessions' builds and database tests shared the machine during the first runs.  The removed timeout test waited out a timeout of one second, which its cover also waits out for the same asynchronous call; the other removed tests take well under a second each, so the spread between runs is mostly the machine's load.

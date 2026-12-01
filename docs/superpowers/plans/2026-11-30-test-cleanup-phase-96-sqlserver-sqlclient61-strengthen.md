# Test cleanup phase 96: SQL Server SqlClient 6.1 strengthening Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make the `none` shape of `tests/DatabaseTests/SqlServer.SqlClient61` fail when its synchronous method does not open and close its connection, or does not run its command, on SqlClient 6.1.

**Architecture:** Test changes only, in one file.  No mutation scope runs these tests, so the guard is covers and run time.  Nothing is removed, so the guard is the run time and breaks of the generator made by hand, each undone after it.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (SQL Server), Microsoft.Data.SqlClient 6.1.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-96-sqlserver-sqlclient61-strengthen-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the test the finding names, and add the one test the owner chose.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the finding and run the guard's "before" half

- [x] F-DatabaseTests.SqlServer.SqlClient61-1-01 still holds.  `SetAccountStatusSync_NoRowOnAClosedConnection_IsClosedAgain` calls the `none` method for account 99, which does not exist, on a connection that is never opened, and asserts only that the connection is closed, so a method that did nothing passes.
- [x] No document names the test.
- [x] Run time of `dotnet test --project tests/DatabaseTests/SqlServer.SqlClient61`: see "The guard's results".

### Task 1: Apply the finding

**Files:**
- Modify: `tests/DatabaseTests/SqlServer.SqlClient61/SynchronousQueryTests.cs`

- [x] **Step 1:** Record `connection.StateChange` in the test and assert `Open` then `Closed`, as the proposal says.
- [x] **Step 2:** Break the generator so that a `none` method never calls `ExecuteNonQuery`: the assertion of step 1 passes, though the proposal says the test fails then.  The owner was asked (Q1) and chose a second test on top of it, as for phase 95's F-engines-10, though the spec's "Left out" names no new test: `SetAccountStatusSync_InATransaction_UpdatesTheRow` sets the status of account 1 in a transaction, reads it back in the same transaction and rolls back.
- [x] **Step 3:** Break the generator again and see which of the two tests fails.  Run time of the project, before and after, interleaved.  It is no describer's test project, so no floor run applies.
- [x] **Step 4:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 5:** The pull request gives the change, the breaks and the run times.

## The guard's results

No test or row is removed.

| Break of the generator, for the `none` shape | `SetAccountStatusSync_NoRowOnAClosedConnection_IsClosedAgain` | `SetAccountStatusSync_InATransaction_UpdatesTheRow` |
|----|----|----|
| never opens the connection, never runs the command | fails, no state change recorded | fails, the status is `active` |
| runs the command, and closes the connection when it was open and not when it was closed | fails, `Open` alone recorded | fails |
| opens and closes the connection, never runs the command | passes | fails, the status is `active` |

Before the change, the one test of the `none` shape passed under the first and the third breaks and failed under the second.

| Project | Run | Tests | Runs after a build, interleaved |
|----|----|----|----|
| `tests/DatabaseTests/SqlServer.SqlClient61` | Before | 93 | 23 s, 21 s, 17 s |
| `tests/DatabaseTests/SqlServer.SqlClient61` | After | 94 | 21 s, 17 s, 16 s |

Every run passed, on the default image.  Each test takes about 10 to 20 ms, so the difference is noise: other sessions' builds and database tests shared the machine, which changed from run to run.  The first "before" runs of the day, 20 s, 13 s and 13 s, were taken under lighter load, so the interleaved runs are the ones to compare.

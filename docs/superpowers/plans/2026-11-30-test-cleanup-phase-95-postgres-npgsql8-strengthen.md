# Test cleanup phase 95: PostgreSQL Npgsql 8 strengthening Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make two tests of `tests/DatabaseTests/Postgres.Npgsql8` prove what their names and comments promise: that the lazy geometry sequence is enumerated once (in the Npgsql 8 copy and the end-to-end copy of `NetTopologySuiteQueryTests`), and that the synchronous `none` method opens and closes a closed connection.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: no test or row is removed, so no cover is named, and each touched project's run time is measured before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (PostgreSQL, PostGIS), Npgsql 8 and 10.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-95-postgres-npgsql8-strengthen-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the three tests the findings name; `NetTopologySuiteQueryTests` keeps its two copies equal but for their sources, as `tests/DatabaseTests/Postgres.Npgsql8/AGENTS.md` asks.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the findings and run the guard's "before" half

- [x] F-DatabaseTests.Postgres.Npgsql8-1-03 still holds in both copies.  `InsertSpatialValues_GeometryArrayLazySequence_RoundTrips` builds `Enumerable.Range(1, 2).Select(...).Where(...)`, counts nothing, and asserts only the elements and SRIDs read back, while its comment says the sequence "is copied once on its way to the server".
- [x] F-engines-10 still holds.  `TouchAccountQuietlySync_NoRowOnAClosedConnection_IsClosedAgain` calls the `none` method with id 99 on a connection never opened and asserts only `State == Closed`, which a method that did nothing also leaves.
- [x] No document names a test of the phase (the spec's search); nothing outside `docs/superpowers/` changes.
- [x] Run time of `dotnet test --project tests/DatabaseTests/Postgres` and `dotnet test --project tests/DatabaseTests/Postgres.Npgsql8`: see "The guard's results".

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/Postgres.Npgsql8/NetTopologySuiteQueryTests.cs`
- Modify: `tests/DatabaseTests/Postgres/EndToEnd/NetTopologySuite/NetTopologySuiteQueryTests.cs`
- Modify: `tests/DatabaseTests/Postgres.Npgsql8/SynchronousQueryTests.cs`

- [x] **Step 1:** In both copies of `InsertSpatialValues_GeometryArrayLazySequence_RoundTrips`, count the runs of the sequence's selector and assert two, one for each element, so that a second enumeration fails the test; the comment says so (F-DatabaseTests.Postgres.Npgsql8-1-03).
- [x] **Step 2:** In `TouchAccountQuietlySync_NoRowOnAClosedConnection_IsClosedAgain`, record `connection.StateChange` and assert `Open` then `Closed`, keeping the final `State == Closed` (F-engines-10).
- [x] **Step 3:** Break each test by hand and see it fail: a `Count()` of the sequence before the insert makes the selector run four times, seen in both copies; replacing the method call by nothing leaves the recorded states empty.  All restored.
- [x] **Step 4:** Run time after the change, on the same machine.  No describer test changed, and `Postgres.Npgsql8` ignores `SQLSOURCE_TESTS_POSTGRES_IMAGE`, so no floor run applies.
- [x] **Step 5:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 6:** The pull request gives the change and the run times.

## The guard's results

No test or row is removed, so no cover is named.

| Finding | Action | Test | Assertion added |
|----|----|----|----|
| F-DatabaseTests.Postgres.Npgsql8-1-03 | strengthen | `NetTopologySuiteQueryTests.InsertSpatialValues_GeometryArrayLazySequence_RoundTrips`, in `Postgres.Npgsql8` and in `Postgres/EndToEnd/NetTopologySuite` | the selector runs twice, once for each element |
| F-engines-10 | strengthen | `SynchronousQueryTests.TouchAccountQuietlySync_NoRowOnAClosedConnection_IsClosedAgain` | the connection's states go `Open` then `Closed` |

| Project | Tests | Before | After |
|----|----|----|----|
| `tests/DatabaseTests/Postgres.Npgsql8` | 78 | 8.6 s, 8.4 s | 10.8 s, 10.7 s |
| `tests/DatabaseTests/Postgres` | 2189, 88 of them skipped | 1 m 25.1 s | 1 m 26.2 s |

The runs were back to back on one machine, the "before" half with the three test files of `main`, and every one of them passed.  Other sessions' containers were running during both halves, so the 2 s of the Npgsql 8 project may be noise; two runs a side do not show it.

An earlier pair of runs, not back to back, is not used: its "before" was 10.9 s and 2 m 10.2 s, with no container of another session running at its start, and its "after" 8.9 s, 8.7 s and 1 m 26.4 s.  One more "after" run of the Npgsql 8 project failed one test, as it ran a binary still built from Step 3's hand-broken test; it passed once rebuilt.

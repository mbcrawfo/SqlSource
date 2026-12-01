# Test cleanup phase 100: tests/DatabaseTests/SqlServer.SyncAsync demotes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Move `PairTests.Find_GeneratedPairs_EachHasItsScenarios`, which reads only the assembly and the scenario lists, out of `UsesSqlServer` into a server-free class, so that the check a developer runs after adding a query needs no Docker.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: the removed test beside its named cover, read and confirmed, and the project's run time before and after on one machine.  The shape is phase 97's, of the PostgreSQL twin.

**Tech Stack:** C#, xUnit v3, Shouldly, Microsoft.Data.SqlClient, Testcontainers.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-100-sqlserver-syncasync-demotes-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the test the finding names and the documents that name it.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the finding and run the guard's "before" half

- [x] F-DatabaseTests.SqlServer.SyncAsync-1-01 still holds.  `PairTests` is in `[Collection(UsesSqlServer.Name)]` with a `SqlServerDatabases` constructor, so the fact, run alone, starts SQL Server's container; the fact reads only the static `Pairs` (`MethodPairs.Find` over the assembly), `AllScenarios.List` and `ScenarioCoverage.GapsOf`, never `databases`.  Since the review, `PairTests.cs`, `UsesSqlServer.cs`, `AllScenarios.cs`, `ScenarioCoverage.cs` and `MethodPair.cs` have not changed; the project's other changes, some scenarios and claims among them, leave what the finding says true.
- [x] The prerequisite, phase 94, is merged, and so is phase 97, whose shape for the PostgreSQL twin this phase follows.
- [x] Run time of `dotnet test --project tests/DatabaseTests/SqlServer.SyncAsync -p:RunSyncAsync=true`, and of the fact alone: see "The guard's results".

### Task 1: Apply the finding

**Files:**
- Create: `tests/DatabaseTests/SqlServer.SyncAsync/ScenarioCoverageTests.cs`
- Modify: `tests/DatabaseTests/SqlServer.SyncAsync/PairTests.cs`
- Modify: `tests/DatabaseTests/SqlServer.SyncAsync/AGENTS.md`
- Modify: `tests/DatabaseTests/SqlServer.SyncAsync/README.md`

- [x] **Step 1:** Write `ScenarioCoverageTests.Find_GeneratedPairs_EachHasItsScenarios`, a sealed class with no collection and no fixture, asserting what the old fact did: `ScenarioCoverage.GapsOf(MethodPairs.Find(assembly), AllScenarios.List)` joined is empty.
- [x] **Step 2:** Delete `PairTests.Find_GeneratedPairs_EachHasItsScenarios`, its `using Shouldly;`, which only it used, and the class comment's "and the check that every pair has its scenarios".  `Pairs` stays: the theory reads it.
- [x] **Step 3:** `AGENTS.md`: line 14 names `ScenarioCoverageTests` as the check that fails, and line 19 lists it beside `KnownDifferencesTests` and `LibraryRenderingTests` as needing no server.
- [x] **Step 4:** `README.md`: line 20 and the command for the tests that need no server name `ScenarioCoverageTests`, and "Coverage" names the class and says it needs no server.
- [x] **Step 5:** Break the check by hand: with the accounts file's line taken out of `AllScenarios.List`, the moved fact fails and names each pair that has no scenario, as `Find_GeneratedPairs_EachHasItsScenarios` must; the line is put back.
- [x] **Step 6:** Run time of the project on the same machine, of the fact alone and of the readme's command for the tests that need no server.
- [x] **Step 7:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 8:** The pull request gives the change, the removed test beside its cover and the run times.

## The guard's results

| Finding | Test removed | Named cover |
|----|----|----|
| F-DatabaseTests.SqlServer.SyncAsync-1-01 | `PairTests.Find_GeneratedPairs_EachHasItsScenarios` | `ScenarioCoverageTests.Find_GeneratedPairs_EachHasItsScenarios`, written here: the same assertion on the same `MethodPairs.Find` of the same assembly and `AllScenarios.List` |

Runs of `dotnet test --project tests/DatabaseTests/SqlServer.SyncAsync -p:RunSyncAsync=true --no-build` on SQL Server's default image, after a build, as xUnit reports the duration.  One run of the whole project for each half, since one takes from 16 to 22 minutes.  Other sessions worked on the machine: their containers were seen starting during the "before" runs of the fact alone, before the "after" run began, and what ran beside each whole run was not recorded.  So the two times of the whole project do not show whether the change made it faster or slower.

| Run | Tests | The whole project | The fact alone, with `--filter-method` |
|----|----|----|----|
| Before | 812, 5 skipped | 16 min 21.5 s | 15.5 s, 14.7 s, 25.7 s |
| After | 812, 5 skipped | 22 min 7.0 s | 1.1 s, 1.0 s, 1.0 s |

The moved fact runs with no container started, where it waited for SQL Server's before.  The readme's command for the tests that need no server now runs 24 tests, the moved fact among them, in 1.1 s.

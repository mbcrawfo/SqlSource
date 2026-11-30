# Test cleanup phase 97: tests/DatabaseTests/Postgres.SyncAsync demotes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Move `PairTests.Find_GeneratedPairs_EachHasItsScenarios`, which reads only the assembly and the scenario lists, out of `UsesPostgis` into a server-free class, so that the check a developer runs after adding a query needs no Docker.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: the removed test beside its named cover, read and confirmed, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Npgsql, Testcontainers.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-97-postgres-syncasync-demotes-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the test the finding names and the documents that name it.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the finding and run the guard's "before" half

- [x] F-engines-11 still holds.  `PairTests` is in `[Collection(UsesPostgis.Name)]` with a `PostgresDatabases` constructor, so the fact, run alone, starts the PostGIS container; the fact reads only the static `Pairs` (`MethodPairs.Find` over the assembly), `AllScenarios.List` and `ScenarioCoverage.GapsOf`, never `databases`.
- [x] The SQL Server twin, F-DatabaseTests.SqlServer.SyncAsync-1-01, is phase 100's and not yet merged, so this phase follows its proposal on its own and touches nothing of `SqlServer.SyncAsync`.
- [x] Run time of `dotnet test --project tests/DatabaseTests/Postgres.SyncAsync -p:RunSyncAsync=true`: see "The guard's results".

### Task 1: Apply the finding

**Files:**
- Create: `tests/DatabaseTests/Postgres.SyncAsync/ScenarioCoverageTests.cs`
- Modify: `tests/DatabaseTests/Postgres.SyncAsync/PairTests.cs`
- Modify: `tests/DatabaseTests/Postgres.SyncAsync/AGENTS.md`
- Modify: `tests/DatabaseTests/Postgres.SyncAsync/README.md`

- [x] **Step 1:** Write `ScenarioCoverageTests.Find_GeneratedPairs_EachHasItsScenarios`, a sealed class with no collection and no fixture, asserting what the old fact did: `ScenarioCoverage.GapsOf(MethodPairs.Find(assembly), AllScenarios.List)` joined is empty.
- [x] **Step 2:** Delete `PairTests.Find_GeneratedPairs_EachHasItsScenarios`, its `using Shouldly;`, which only it used, and the class comment's "and the check that every pair has its scenarios".  `Pairs` stays: the theory reads it.
- [x] **Step 3:** `AGENTS.md`: line 14 names `ScenarioCoverageTests` as the check that fails, and line 17 lists it beside `KnownDifferencesTests` and `LibraryRenderingTests` as needing no server.
- [x] **Step 4:** `README.md`: line 20 and the command for the tests that need no server name `ScenarioCoverageTests`, and "Coverage" names the class and says it needs no server.
- [x] **Step 5:** Run time of the project, on the same machine, and the command for the tests that need no server.
- [x] **Step 6:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 7:** The pull request gives the change, the removed test beside its cover and the run times.

## The guard's results

| Finding | Test removed | Named cover |
|----|----|----|
| F-engines-11 | `PairTests.Find_GeneratedPairs_EachHasItsScenarios` | `ScenarioCoverageTests.Find_GeneratedPairs_EachHasItsScenarios`, written here: the same assertion on the same `MethodPairs.Find` of the same assembly and `AllScenarios.List` |

Runs of `dotnet test --project tests/DatabaseTests/Postgres.SyncAsync -p:RunSyncAsync=true --no-build` on the PostGIS image of `postgres:18.6`, after a build, as xUnit reports the duration.  Other sessions' builds and test runs shared the machine during the "before" half, which the second run's time shows.

| Run | Tests | Runs after a build |
|----|----|----|
| Before | 496 | 39.7 s, 1 min 20.7 s, 45.7 s |
| After | 496 | 37.2 s, 37.7 s, 37.4 s |

The readme's command for the tests that need no server now runs 28 tests, the moved fact among them, in 1.1 s with no container started.

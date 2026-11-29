# Test cleanup phase 80: generator test harness loosening Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let `PostgisContainerTests.ImageOf_PostgresImage_NamesItsTagPostgisVersionAndDockerfileHash` take the PostGIS version from `PostgisContainer.Package`, so that moving PostGIS changes only the places root `AGENTS.md` and `tests/DatabaseTests/Postgres/README.md` list, while the test still proves the name's form.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: the loosened test read against the mutants of `PostgisContainer.ImageOf` by hand, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-80-generator-testharness-loosen-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the test the finding names, and add only the field it needs.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the finding and run the guard's "before" half

- [x] F-SqlSource.Tests.TestHarness-1-02 still holds.  Both rows of the theory spell `3\.6\.4`, while `PostgisContainer.ImageOf` (`tests/DatabaseTests/TestHarness/PostgisContainer.cs:29-30`) takes the version from `Package.Split('+')[0]`.  p79, merged just before, changed only `TestDatabasesTests.cs`.
- [x] No document but the plans and specs of `docs/superpowers/` names the test or `PostgisContainerTests`'s theory; the readme and root `AGENTS.md` name the class only as what keeps `Package` and the two Dockerfiles equal, which this phase does not change.
- [x] Run time of `dotnet test --project tests/SqlSource.Tests`: see "The guard's results".

### Task 1: Apply the finding

**Files:**
- Modify: `tests/SqlSource.Tests/TestHarness/PostgisContainerTests.cs`

- [x] **Step 1:** Add a field `PostgisVersion`, `Regex.Escape(PostgisContainer.Package.Split('+')[0])`.
- [x] **Step 2:** Give each row the postgres tag as a pattern alone, and build the theory's pattern as `^sqlsource-postgis:{tag}-{PostgisVersion}-[0-9a-f]{12}$`.
- [x] **Step 3:** Check by hand that the test still fails when the name keeps the Debian suffix or drops the version, and that a move of `Package` no longer fails it: see "The guard's results".
- [x] **Step 4:** Run time of `dotnet test --project tests/SqlSource.Tests`, on the same machine.
- [x] **Step 5:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 6:** The pull request gives the change, the hand checks and the run times.

### Task 2: The review's outside finding R1-F1

The branch review found that the example image names of `tests/DatabaseTests/Postgres/README.md`, `tests/DatabaseTests/README.md` and the comment on `PostgisContainer.ImageOf` spelled the PostGIS version, which a PostGIS move would leave stale.  The owner chose option B (p80 Q1).

**Files:**
- Modify: `tests/DatabaseTests/Postgres/README.md`, `tests/DatabaseTests/README.md`, `tests/DatabaseTests/TestHarness/PostgisContainer.cs`

- [x] **Step 1:** Write each example name as `sqlsource-postgis:18.6-<PostGIS version>-<hash>`.  The Postgres readme keeps `Package`'s value, which a move changes with `Package`.

## The guard's results

No test or row is removed, so no cover is named.

Each mutant of `PostgisContainer` was applied by hand and the theory's two rows run against the test before and after the change; the source was restored after each.

| Mutant | Before: rows failed | After: rows failed |
|----|----|----|
| `ImageOf` names the whole `Package`, its Debian suffix kept | 2 of 2 | 2 of 2 |
| `ImageOf` drops the PostGIS version | 2 of 2 | 2 of 2 |
| `Package` moved to `3.7.0+dfsg-1.pgdg13+1` | 2 of 2 | 0 of 2 |

The last row is the incidental form the loosen gives up, as the finding's evidence names it: a PostGIS move keeps the name's form, and the other tests of the class still check that `Package` and the two Dockerfiles agree.

| Run | Tests | Run after a build |
|----|----|----|
| Before | 9819 | 7 m 09 s |
| After | 9819 | 6 m 32 s |

Other sessions' builds and test runs shared the machine during both halves, so the difference is noise.

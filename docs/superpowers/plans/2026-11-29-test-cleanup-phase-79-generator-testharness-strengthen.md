# Test cleanup phase 79: generator test harness strengthening Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make `TestDatabasesTests.ConnectionStringOf_TemplateWithADatabase_ReplacesItAndKeepsTheRest` fail when `TestDatabases.ConnectionStringOf` keeps SqlClient's `Initial Catalog` or changes another entry of the template.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: the strengthened test read against the mutants its finding names, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-79-generator-testharness-strengthen-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the test the finding names, and add only the helper it needs.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the finding and run the guard's "before" half

- [x] F-SqlSource.Tests.TestHarness-1-01 still holds.  `TestDatabases.ConnectionStringOf` (`tests/DatabaseTests/TestHarness/TestDatabases.cs:16-22`) removes `Initial Catalog` and sets `Database`; neither row of the test has an `Initial Catalog`, its last assertion counts a key of a case-insensitive dictionary that holds `Database` once, and "keeps the rest" rests on the count of keys alone.
- [x] No document but the plans and specs of `docs/superpowers/` names the test or `TestDatabasesTests`.
- [x] Run time of `dotnet test --project tests/SqlSource.Tests`: see "The guard's results".

### Task 1: Apply the finding

**Files:**
- Modify: `tests/SqlSource.Tests/TestHarness/TestDatabasesTests.cs`

- [x] **Step 1:** Add the row `"Server=127.0.0.1,1433;Initial Catalog=master;User Id=sa;Password=p;TrustServerCertificate=True", "fixtures"`.
- [x] **Step 2:** Replace the count of keys and the count of `Database` keys with: no `Initial Catalog` key is left, and every entry of the template but the database's, under either name, is in the result with the template's value, and the result has no other.
- [x] **Step 3:** Check by hand that the test now fails on each mutant the finding names, and that the old one passed: see "The guard's results".
- [x] **Step 4:** Run time of `dotnet test --project tests/SqlSource.Tests`, on the same machine.  The one added row takes a few milliseconds, so the difference is noise: other sessions' builds and test runs shared the machine during both halves.
- [x] **Step 5:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 6:** The pull request gives the change, the hand checks and the run times.

## The guard's results

No test or row is removed, so no cover is named.

Each mutant of `TestDatabases.ConnectionStringOf` was applied by hand and the class's tests run against the test before and after the change; the source was restored after each.

| Mutant | Before: rows failed | After: rows failed |
|----|----|----|
| `builder.Remove("Initial Catalog")` removed | 0 of 2 | 1 of 3 |
| `Password` set to another value | 0 of 2 | 3 of 3 |
| An `Extra` entry added | 2 of 2 | 3 of 3 |
| `Password` removed | 2 of 2 | 3 of 3 |
| `;Database=<name>` appended to the template | 0 of 2 | 1 of 3 |

The appended `Database` passes the rows whose template names `Database`, as it did before: `DbConnectionStringBuilder` reads the last of two `Database` entries, so the string parses to the one the test expects.  The finding's proposal does not ask for the string's own text, and its `Initial Catalog` row fails the mutant.

| Run | Tests | Runs after a build |
|----|----|----|
| Before | 9818 | 7 m 05 s, 6 m 08 s |
| After | 9819 | 6 m 13 s, 6 m 07 s |


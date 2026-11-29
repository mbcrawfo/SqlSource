# Test cleanup phase 77: repository strengthen Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Check the one strengthen finding of `tests/SqlSource.Repository.Tests` against the code on `main`, and apply it only if it still holds.

**Architecture:** Test changes only, or none.  No mutation scope runs these tests, so the guard is covers and run time: the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-77-repository-strengthen-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the test the finding names, and the documents its condition names.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the finding and run the guard's "before" half

- [x] F-SqlSource.Repository.Tests-1-01 no longer holds.  The finding says `Document_UnknownGeneratorParameterSection_ListsEveryGeneratorParameter` checks a list of names written in the test, so a parameter added to `GeneratorParameterList.Definitions` but not to that list or the section of `SQLSRC109` passes.  Commit `79c1d994` (2026-11-14), merged after the spec's commit `feadcc03`, moved the list to `tests/SqlSource.Repository.Tests/Documentation/GeneratorParameterNames.cs`, which `SettingsReferenceTests` shares, and added `SettingsReferenceTests.GeneratorParameterNames_All_AreTheNamesOfTheDefinitions`, which asserts that the list is the names of `GeneratorParameterList.Definitions` in order.  A parameter added to `Definitions` now fails that test until it is in the list, and then fails the finding's test until the section of `SQLSRC109` names it, so the test proves "every".  By the epic's step 2 the phase leaves the finding out and notes it in its row; the owner confirmed this on 2026-11-29 (Q1, option A).
- [x] `src/SqlSource/Settings/AGENTS.md:17` names "the list that `DiagnosticsDocumentTests` and `SettingsReferenceTests` share", and `site/AGENTS.md:11` names both tests as the checks of a generator parameter; both stay true, so no document changes.
- [x] Run time of `dotnet test --project tests/SqlSource.Repository.Tests`: 643 tests, 3.11 s and 2.81 s on two warm runs (13.99 s on the first run after a build).

### Task 1: Record the result

**Files:**
- Modify: `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` (row 77 only)

- [x] **Step 1:** No test changes, so the run time "after" is the run time "before".
- [x] **Step 2:** Set the phase's row of the epic outline to `done`, with a note that its finding was left out.
- [ ] **Step 3:** The pull request says the finding was left out and why, and gives the run times.

## The guard's results

No test is removed or changed, so no cover is named.

| Run | Tests | Warm runs |
|----|----|----|
| Before | 643 | 3.11 s, 2.81 s |
| After | 643 | the same tree |

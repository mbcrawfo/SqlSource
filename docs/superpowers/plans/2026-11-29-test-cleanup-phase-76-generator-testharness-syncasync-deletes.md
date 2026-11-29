# Test cleanup phase 76: generator test harness SyncAsync deletes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Delete the one test of `tests/SqlSource.Tests/TestHarness/SyncAsync` that the test review found covered by a theory row.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: the removed test beside its named cover, read and confirmed, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-76-generator-testharness-syncasync-deletes-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the test the finding names; no helper is used by it alone (`Outcome(string?, string)` is used by four other facts, and its `message` argument by `Of_KnownRewriteThatLeavesADifference_IsDifferent`).
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the finding and run the guard's "before" half

- [x] F-SqlSource.Tests.TestHarness-1-03 still holds.  `Of_DifferentMessage_IsDifferent` gives `Verdicts.Of` two outcomes that differ only in `Failure.Message`, with no known differences, and asserts `Different` and that the report holds both messages.  The theory row `"Message", "message-a", "message-b"` of `Of_OutcomesDifferingInOneField_IsDifferent` does the same on `Full` and `Full with { Failure = ... Message = "message-b" }`.  Both fail `Equal` (`tests/DatabaseTests/TestHarness/SyncAsync/KnownDifference.cs:61-66`) on the record equality of `Failure`, and both write only the `Failure` line of `ReportOf` through `Describe` (lines 72 and 103-114).
- [x] No document but the plans and specs of `docs/superpowers/` names the test or `VerdictsTests`.
- [x] Run time of `dotnet test --project tests/SqlSource.Tests`: see "The guard's results".

### Task 1: Apply the finding

**Files:**
- Modify: `tests/SqlSource.Tests/TestHarness/SyncAsync/VerdictsTests.cs`

- [x] **Step 1:** Delete `VerdictsTests.Of_DifferentMessage_IsDifferent` (F-SqlSource.Tests.TestHarness-1-03).
- [x] **Step 2:** Run time of `dotnet test --project tests/SqlSource.Tests`, on the same machine.  The one fewer test takes a few milliseconds, so the difference is noise: other sessions' builds and test runs shared the machine during both halves.
- [x] **Step 3:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 4:** The pull request gives the change, the removed test beside its cover and the run times.

## The guard's results

| Finding | Test removed | Named cover |
|----|----|----|
| F-SqlSource.Tests.TestHarness-1-03 | `VerdictsTests.Of_DifferentMessage_IsDifferent` | `VerdictsTests.Of_OutcomesDifferingInOneField_IsDifferent`, row `"Message", "message-a", "message-b"` |

| Run | Tests | Runs after a build |
|----|----|----|
| Before | 9819 | 9 m 07 s, 7 m 01 s, 6 m 29 s |
| After | 9818 | 6 m 39 s, 6 m 28 s, 6 m 57 s |

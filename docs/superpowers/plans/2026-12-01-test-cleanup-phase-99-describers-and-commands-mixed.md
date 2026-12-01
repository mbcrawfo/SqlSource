# Test cleanup phase 99: describers and commands mixed Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Apply the six findings of the describers' `SessionTests` and of `SecretTests`: delete a secret test its cover repeats, fold a debug row that changes nothing, loosen a check of the SqlClient pin, and demote three container tests that reach no server.

**Architecture:** Test changes only.  The guard is the `tool-root` and `tool-describing-sqlserver` mutation scopes and their coverage, with covers and run time for five findings.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (PostgreSQL, SQL Server), Stryker.NET through `tools/mutation-test.sh`.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-99-describers-and-commands-mixed-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the tests the findings name, and the documents and comments that they make wrong.
- The phase sets only its own row of the epic outline's table.
- Checked on `e1537bc0`: every test the findings name is there under its name, and so is every cover.  One has changed since the review: `SessionTests.OpenAsync_UnreachableHost_IsSqlsrc224WithNoPartOfTheValue` of SQL Server now has a Windows form of its line, `Msg 258, Level 20, State 0: the connection to the server timed out` (#373), and accepts either line on macOS (#382).  The finding still holds, since the test still reaches no server.  Its moved assertion takes those forms, which is the verifier's condition as the code now answers it.

### Task 0: The guard's "before" half

- [ ] Run times of `tests/DatabaseTests/Postgres`, `tests/DatabaseTests/SqlServer` and `tests/SqlSource.Tool.Tests`, the last with coverage.
- [ ] Mutation of both scopes with `DOTNET_Thread_DefaultStackSize=4000000`, since the manager's `fix-mutation` is not on `main` yet, into `artifacts/test-cleanup/phase-99/<scope>/before`.  A report that holds `RuntimeError` mutants is not used as it is.
- [ ] `kills` for each test the phase changes or removes.

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/Postgres/Describer/SessionTests.cs`
- Modify: `tests/DatabaseTests/SqlServer/Describer/SessionTests.cs`
- Modify: `tests/SqlSource.Tool.Tests/Commands/SecretTests.cs`
- Modify: `tests/SqlSource.Tool.Tests/Describing/SqlServer/SqlServerDescriberTests.cs`
- Modify: `tests/SqlSource.Tool.Tests/Describing/SqlServer/ConnectionErrorsTests.cs` (its class comment)
- Modify: `docs/tech-debt/TD-0034-redaction-of-a-describers-text-has-holes.md`, `docs/tech-debt/TD-0089-theories-that-branch-on-their-row.md`
- Modify: `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` (row 99's state)

- [ ] **Step 1 (F-Commands-2-07, delete):** remove `SecretTests.Run_SecretTypedAfterDatabase_IsNeverPrinted`.
- [ ] **Step 2 (F-Commands-2-06, fold):** drop the `"1"` row and the debug branch of `SecretTests.Run_DescriberThatReturnsTheValue_PrintsTheMarkInEachPlace` and make it a fact; `TD-0089` names two tests over `debug`.
- [ ] **Step 3 (F-SqlServer-1-01, loosen):** compare `DriverVersion` with the loaded SqlClient's informational version without the commit.
- [ ] **Step 4 (F-SqlServer-1-02, demote):** `SqlServerDescriberTests.OpenAsync_ConnectionStringRefusedBeforeOpening_IsSqlsrc224WithTheFixedLine` opens through a `CapturingExchange` and asserts the capture, the step, the arguments and the failure's texts, then the container test is removed.
- [ ] **Step 5 (F-SqlServer-1-03, demote, with its condition):** `SecretTests.Run_SqlServerDescriberThatCannotOpen_...` asserts the exact server line for the operating system, then the container test is removed.
- [ ] **Step 6 (F-engines-03, demote, with its condition):** `SecretTests.Run_PostgresDescriberThatCannotOpen_...` gets a username that is in neither the output, the log nor the capture, and asserts the one server line and no step, then the container test is removed.
- [ ] **Step 7:** `TD-0034`, which says the container tests check an unreachable host, and the comment of `ConnectionErrorsTests` say where each is tested now.
- [ ] **Step 8:** by hand, with the source changed and put back: each strengthened or loosened assertion fails for the fault it is for.
- [ ] **Step 9:** set the phase's row of the epic outline to `done`, and run `./format.sh`.

### Task 2: The guard's "after" half

- [ ] Mutation of both scopes, `compare`, `kills`, coverage, run times, and the floor images.

## The guard's results

Filled in by Tasks 0 and 2.

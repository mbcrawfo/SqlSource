# Test cleanup phase 99: describers and commands mixed Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Apply the six findings of the describers' `SessionTests` and of `SecretTests`: delete a secret test its cover repeats, fold a debug row that changes nothing, loosen a check of the SqlClient pin, and demote three container tests that reach no server.

**Architecture:** Test changes only, but for the script and the documents of R2-F2 and R2-F3, which the owner's answer added (Task 2, Step 6).  The guard is the `tool-root` and `tool-describing-sqlserver` mutation scopes and their coverage, with covers and run time for five findings.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (PostgreSQL, SQL Server), Stryker.NET through `tools/mutation-test.sh`.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-99-describers-and-commands-mixed-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the tests the findings name, and the documents and comments that they make wrong; and, by the owner's answer to p99 Q4 and Q5, one condition of `tools/check-tool-install.sh`, with its line in `tools/README.md`, and the three places that say where SqlClient's `258` is given.
- The phase sets only its own row of the epic outline's table.
- Checked on `e1537bc0`: every test the findings name is there under its name, and so is every cover.  One has changed since the review: `SessionTests.OpenAsync_UnreachableHost_IsSqlsrc224WithNoPartOfTheValue` of SQL Server now has a Windows form of its line, `Msg 258, Level 20, State 0: the connection to the server timed out` (#373), and accepts either line on macOS (#382).  The finding still holds, since the test still reaches no server.  Its moved assertion takes those forms, which is the verifier's condition as the code now answers it.

### Task 0: The guard's "before" half

- [x] Run times, on `e1537bc0`, see "The guard's results".
- [x] Coverage of `tests/SqlSource.Tool.Tests`: 1,393 of 1,414 lines of the 16 files of `tool-root`, and 4,416 of 4,776 of the 37 files of `tool-describing-sqlserver`.
- [x] Mutation into `artifacts/test-cleanup/phase-99/<scope>/before`, with `DOTNET_Thread_DefaultStackSize=4000000` in the shell, since `fix-mutation` was not on `main`.
  - `tool-root`: 518 killed, 0 survived, 132 timeouts, 0 `RuntimeError`, 1 h 34 min.
  - `tool-describing-sqlserver`: 2,340 killed, 344 survived, 37 timeouts, 167 not covered, 0 `RuntimeError`, 10 min.
- [x] `kills` on them: see the table in "The guard's results".

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/Postgres/Describer/SessionTests.cs`
- Modify: `tests/DatabaseTests/SqlServer/Describer/SessionTests.cs`
- Modify: `tests/SqlSource.Tool.Tests/Commands/SecretTests.cs`
- Modify: `tests/SqlSource.Tool.Tests/Describing/SqlServer/SqlServerDescriberTests.cs`
- Modify: `tests/SqlSource.Tool.Tests/Describing/SqlServer/ConnectionErrorsTests.cs` (its class comment)
- Modify: `docs/tech-debt/TD-0034-redaction-of-a-describers-text-has-holes.md`, `docs/tech-debt/TD-0089-theories-that-branch-on-their-row.md`
- Modify: `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` (row 99's state)

- [x] **Step 1 (F-Commands-2-07, delete):** remove `SecretTests.Run_SecretTypedAfterDatabase_IsNeverPrinted`.
- [x] **Step 2 (F-Commands-2-06, fold):** drop the `"1"` row and the debug branch of `SecretTests.Run_DescriberThatReturnsTheValue_PrintsTheMarkInEachPlace` and make it a fact; `TD-0089` names two tests over `debug`.
- [x] **Step 3 (F-SqlServer-1-01, loosen):** compare `DriverVersion` with the loaded SqlClient's informational version without the commit.
- [x] **Step 4 (F-SqlServer-1-02, demote):** `SqlServerDescriberTests.OpenAsync_ConnectionStringRefusedBeforeOpening_IsSqlsrc224WithTheFixedLine` opens through a `CapturingExchange` and asserts the capture, the step, the arguments and the failure's texts, then the container test is removed.
- [x] **Step 5 (F-SqlServer-1-03, demote, with its condition):** `SecretTests.Run_SqlServerDescriberThatCannotOpen_...` asserts the exact server line for the operating system, then the container test is removed.
- [x] **Step 6 (F-engines-03, demote, with its condition):** `SecretTests.Run_PostgresDescriberThatCannotOpen_...` gets a username that is in neither the output, the log nor the capture, and asserts the one server line and no step, then the container test is removed.
- [x] **Step 7:** `TD-0034`, which says the container tests check an unreachable host, and the comment of `ConnectionErrorsTests` say where each is tested now.
- [x] **Step 8:** by hand, with the source changed and put back: each strengthened or loosened assertion fails for the fault it is for.
- [x] **Step 9:** set the phase's row of the epic outline to `done`, and run `./format.sh`.

### Task 2: The guard's "after" half

- [x] **Step 1:** Mutation, on `8bc6c3a2`, which merges `main` at `e29928c3`; that changes nothing in either scope's source or tests.
  - `tool-root`: 519 killed, 0 survived, 131 timeouts, 0 `RuntimeError`, 1 h 57 min.  `compare`: 650 detected before, 650 still detected, 0 lost, 0 not comparable.  `UsageCheck.cs:123:25` goes from Timeout to Killed, and no test of the phase covers it.
  - `tool-describing-sqlserver`, first run: 2,340 killed, 341 survived, 34 timeouts, 170 not covered, 3 `RuntimeError`.  `compare`: 2,377 detected before, 2,374 still detected, 0 lost, 3 not comparable, all of `Describing/SqlServer/Proofs/ExpressionProofs.Operators.cs`: `21:29` (`-1` to `+1`), `23:16` (`at < 0` to `at > 0`) and `23:100` (`at + 3` to `at - 3`), each Timeout before and "The test host crashed or became unreachable" after.
  - The same scope, second run: 2,340 killed, 344 survived, 35 timeouts, 167 not covered, 2 `RuntimeError`; 0 lost, 2 not comparable, `21:29` and `23:100`.
  - The tests of the phase cover none of the three, before or after.  By hand each mutant ends the scope's tests with `Stack overflow` in `ExpressionProofs.Primary` and `AtTimeZone`, and the same run with no mutant passes 1,901 tests.  Why a run reports a timeout or a crash for one of them was not found.
  - The owner's answer to p99 Q1, "A, accept them": the three are the epic's exception, a kill that did not repeat.
  - In the first run three mutants of `SqlClientRunListener.cs` (`122:13`, `137:13`, `140:9`) go from Survived to NoCoverage and back in the second.  They are no part of `compare`'s detected mutants, and no test of the phase covers them.
- [x] **Step 2:** `kills` after: see the table.
- [x] **Step 3:** Coverage, two runs.  The first gave 1,392 lines of `tool-root`, with `Cli.cs:123`, the closing brace of `Cli.Run`, uncovered; the second, on the same build, gave 1,393, as before.  `tool-describing-sqlserver` was 4,416 in both.  The phase changes no source and no test that calls `Cli.Run`; why the line flips was not found.  The owner's answer to p99 Q2, "A, accept it": the coverage passes, with the three figures in the pull request.
- [x] **Step 4:** Run times, and the floor images.
- [x] **Step 5:** The review's first round, on `b3a6d717`, after the runs above.  Its findings add assertions to the two `SecretTests` and change nothing else that the runs measured: R1-F1, by the owner's answer to p99 Q3, "1, no mark", neither test's error holds `***`, since the run prints each part of the value as it and the removed container tests read the failure's help before that; R1-F2, the Linux line is the fixed text alone, and the pattern with a prefix and a suffix is macOS's.  Both guard runs were made before these edits and were not repeated.
  - By hand: with the value, or the password, put into the open failure's help, both tests fail, and they pass without it.  In a Linux container (`mcr.microsoft.com/dotnet/sdk:10.0.401`) the SQL Server test passes, and fails when `SqlServerErrors.ServerLines` prints `Msg 0` before the text.
- [x] **Step 6:** The review's second round, on `0f3bea99`, verified both.  Its R2-F1: a busy Linux machine gives `Msg 258` for a refused port as well, so the Linux line is the timed-out line or the exact refused one, which the comment of the test says.  A probe of SqlClient 7.1.1 with `Connect Timeout=1` on 2 CPUs of a Linux container gave `Msg 0` in 96 of 96 opens with no load and `Msg 258` in 96 of 96 beside 32 and beside 64 busy threads.  The test itself, beside 32 loops, did not fail here in 8 runs (4 of 8 in the reviewer's).  The exact refused line still fails for the `Msg 0` prefix.  The two outside findings were the owner's to decide, and the answer to p99 Q4 and Q5 was "A for both": they are fixed here.  R2-F2: `tools/check-tool-install.sh` takes either text on Linux, as on macOS.  R2-F3: `site/diagnostics.md`, `docs/architecture/sqlserver-describer.md` and the comment of `ConnectionErrors.cs` say that a busy Linux machine gives `258` too.
- [x] **Step 7:** The review's third round, on `efe6b3ae`, verified R2-F1, R2-F2 and R2-F3.  Its R3-F1 cuts the site's sentence to the manual's length; its outside finding R3-F2, in the same file, corrects the row below it: on Linux the line has a reason when the connection string sets `MultiSubnetFailover=True`.  A probe of SqlClient 7.1.1 on Linux gave `10061/20/0` with `ConnectionRefused` in 8 of 8 opens with it, and `0/20/0` with `Success` in 8 of 8 without.  Only a refused port was probed.  R3-F2 was committed, in `6f6ca7b0`, before the owner was asked, and their answer to p99 Q6 is "A, keep it"; the review's fourth round verified it by reading.
- [x] **Step 8:** Validation.  The clean merge of `main` with #467, `efe6b3ae`, was committed before any validation ran on it.  `./pre-commit-validation.sh --full` passed on the next commit, `6f6ca7b0`: 26,435 tests, 0 failed, 205 skipped.
- [x] **Step 9:** The review's fifth round, on `2ea45317`, found that the row kept for R3-F2 is wrong for other failures (R5-F1): on Linux an unknown host gives `HostNotFound` with the keyword and without, 4 of 4 opens each in a probe, and a refused port alone gives no reason without it.  The owner's answer to p99 Q7, "A, narrower", is the reviewer's sentence, which speaks of a port where nothing listens.  The reviewer also saw `TryAgain` and `NetworkUnreachable` with no network, which was not repeated.
- [ ] **Step 10:** The pull request gives the change, the guard's results, each removed test beside its cover and the run times.

## By hand

With the source changed and put back, the changed tests fail for: a step set on `SQLSRC224` (16 of 16 cases), another database named by it (16), a second server line (16), the text of `WAIT_TIMEOUT` (the SQL Server test, on Windows), Npgsql's text (the PostgreSQL test) and a commit kept in the driver's version (the loosened test).  A control with no change passes.  The two `SecretTests` had first not named the database, which the two container tests held as the failure's argument, so each asserts it now.  The SQL Server case was run eight times on Windows and passed each time.  Its form for macOS is the nightly's.

## The guard's results

| Test | `kills` before | `kills` after |
|----|----|----|
| `SecretTests.Run_SecretTypedAfterDatabase_IsNeverPrinted` | 2 kills, 0 alone, 66 timeouts | removed |
| `SecretTests.Run_DescriberThatReturnsTheValue_PrintsTheMarkInEachPlace` | 2 rows, 42 kills, 0 alone, 62 timeouts | 1 row, 42 kills, 0 alone, 62 timeouts |
| `SecretTests.Run_SqlServerDescriberThatCannotOpen_PrintsSqlsrc224AndNothingOfTheValue` | 82 kills, 0 alone, 72 timeouts | 82 kills, 0 alone, 71 timeouts |
| `SecretTests.Run_PostgresDescriberThatCannotOpen_PrintsSqlsrc224AndNothingOfTheValue` | 75 kills, 0 alone, 71 timeouts | 75 kills, 0 alone, 70 timeouts |
| `SqlServerDescriberTests.OpenAsync_ConnectionStringRefusedBeforeOpening_IsSqlsrc224WithTheFixedLine` | 19 kills, 4 alone, 3 survivors | 19 kills, 4 alone, 3 survivors |

| Finding | Removed | Named cover |
|----|----|----|
| F-SqlSource.Tool.Tests.Commands-2-07 | `SecretTests.Run_SecretTypedAfterDatabase_IsNeverPrinted` | `SummaryTests.Run_DatabaseFarFromEveryDatabase_IsNamedByItsPosition` |
| F-SqlSource.Tool.Tests.Commands-2-06 | the row `"1"` of `SecretTests.Run_DescriberThatReturnsTheValue_PrintsTheMarkInEachPlace` | its `null` row, now the fact; `SecretTests.Run_DescriberThatThrowsWithTheValue_PrintsTheMarkInItsPlace` |
| F-DatabaseTests.SqlServer-1-02 | `SessionTests.OpenAsync_UnreadableConnectionString_IsSqlsrc224WithTheFixedLine` | `SqlServerDescriberTests.OpenAsync_ConnectionStringRefusedBeforeOpening_IsSqlsrc224WithTheFixedLine` |
| F-DatabaseTests.SqlServer-1-03 | `SessionTests.OpenAsync_UnreachableHost_IsSqlsrc224WithNoPartOfTheValue` | `SecretTests.Run_SqlServerDescriberThatCannotOpen_PrintsSqlsrc224AndNothingOfTheValue` |
| F-engines-03 | `SessionTests.OpenAsync_UnreachableHost_IsSqlsrc224WithAFixedTextAndTheSocketsError` | `SecretTests.Run_PostgresDescriberThatCannotOpen_PrintsSqlsrc224AndNothingOfTheValue` |

| Run | Image | Tests | Run time |
|----|----|----|----|
| `tests/DatabaseTests/Postgres`, before | default | 2,218 | 1 m 40 s |
| `tests/DatabaseTests/Postgres`, after | default | 2,217 | 1 m 49 s |
| `tests/DatabaseTests/Postgres`, after, on `8bc6c3a2` | `postgres:14.24` | 2,217 | 1 m 33 s |
| `tests/DatabaseTests/SqlServer`, before | default | 2,160 | 6 m 07 s |
| `tests/DatabaseTests/SqlServer`, after | default | 2,158 | 5 m 42 s |
| `tests/DatabaseTests/SqlServer`, after, on `8bc6c3a2` | `mcr.microsoft.com/mssql/server:2017-CU31-GDR19-ubuntu-18.04` | 2,158 | 4 m 29 s |
| `tests/SqlSource.Tool.Tests`, before, with coverage | | 9,037 | 6 m 26 s |
| `tests/SqlSource.Tool.Tests`, after, with coverage, two runs | | 9,035 | 5 m 41 s, 5 m 17 s |

Every run in the table passed, and those that name no commit are of `e1537bc0`, the after runs with the findings applied.  The halves were not measured under the same conditions: another session's tests may have run on the machine during any of them, so no difference in time is shown to be the change's.

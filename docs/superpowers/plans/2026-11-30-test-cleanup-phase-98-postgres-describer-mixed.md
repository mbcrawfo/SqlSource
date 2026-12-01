# Test cleanup phase 98: PostgreSQL describer mixed Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Apply the seven findings of `ParameterTests` and `TransactionTests` of `tests/DatabaseTests/Postgres/Describer`: delete one theory its covers repeat, demote five container tests of what uses no server to unit tests, and loosen one test that asserts the exact calls of a describe.

**Architecture:** Test changes only.  The guard is the `tool-describing-postgres` mutation scope and its coverage, with covers and run time for all seven findings.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (PostgreSQL), Stryker.NET through `tools/mutation-test.sh`.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-98-postgres-describer-mixed-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the tests the findings name, the unit tests a demote names, and the one row the owner added (p98 Q4).
- The phase sets only its own row of the epic outline's table.
- Checked on `bdfbf36a`: every test the findings name is there under its name and reads as the review wrote it, and so is every cover.  `MethodsOf` of `ParameterTests` keeps a caller.  No document but the plans and specs of `docs/superpowers/` names any of the tests, and the four documents that name a class of the phase stay true.

### Task 0: The guard's "before" half

- [x] Mutation into `artifacts/test-cleanup/phase-98/tool-describing-postgres/before`, on `bdfbf36a`.
  - The first run tested almost nothing: 31 killed and 3,639 `RuntimeError` ("The test host crashed") of 3,670 mutants, and it exited 0.  Stryker's mutated `PlanNode.NodeOf` has so large a stack frame that `PlanNodeTests.Read_PlanOfAHundredNestedNodes_IsRead` overflows the thread stack, and the test host ends.  The mutated assembly, copied in mid-run, gave `Stack overflow.  Repeated 78 times: NodeOf, TryNodes` for that test, and passed it with `DOTNET_Thread_DefaultStackSize=4000000`.
  - The owner's answer to p98 Q1, "A, with the check": a separate change sets the variable in `tools/mutation-test.sh` and makes the script fail on such a report.  This phase sets the variable in its own shell for both halves and records nothing.
  - With it: 3,036 killed, 378 survived, 73 timeouts, 181 not covered, 2 `RuntimeError`.  The two are `NullabilityWalk.Expressions.cs:297:17` and `312:29`, each of which takes away the bound of a recursion.  `compare` leaves them out.
- [x] `kills` on it: `PostgresSessionTests.DescribeAsync_DeclaredTypeThatIsNoTypeName_IsSqlsrc228AndAsksNothing` has 45 kills, 0 alone, 7 timeouts and 2 survivors under it.
- [x] Coverage of `tests/SqlSource.Tool.Tests`: 6,157 of 6,832 lines of the 59 files under `Describing/Postgres`.
- [x] Run times: see "The guard's results".

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/Postgres/Describer/ParameterTests.cs`
- Modify: `tests/DatabaseTests/Postgres/Describer/TransactionTests.cs`
- Modify: `tests/SqlSource.Tool.Tests/Describing/Postgres/PostgresLiveTests.cs`
- Modify: `tests/SqlSource.Tool.Tests/Describing/Postgres/PostgresSessionTests.cs`
- Modify: `tests/SqlSource.Tool.Tests/Describing/Postgres/Statements/OldAndNewNamesTests.cs` (Task 2, the owner's decision)
- Modify: `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` (row 98's state)

- [x] **Step 1 (F-1-01, delete):** Remove `DescribeAsync_OptionalFilterWithTheTypingUseFirstOrADeclaration_IsDescribed`.
- [x] **Step 2 (F-1-06, demote, with its condition):** `DescribeAsync_DeclaredTypeThatIsNoTypeName_IsSqlsrc228AndAsksNothing` asserts the whole argument list, then the container test is removed.
- [x] **Step 3 (F-1-04, F-1-05, F-1-07, demote):** Remove the three container tests that the named unit tests hold.  The `using` of `Describing.Postgres.Statements` goes with them.
- [x] **Step 4 (F-2-02, demote):** Write `PostgresLiveTests.ExplainAsync_OutsideADescribe_Throws` on `Host=127.0.0.1;Port=1` and remove the container test.  The class comment says what the test adds.
- [x] **Step 5 (F-2-01, loosen):** `DescribeAsync_GatedQuery_RunsEveryCallFromPrepareToDeallocateInOneTransaction` asserts that the first call is `prepare`, the last is `deallocate` and `explain` is among them, and keeps its three assertions on the starts.
- [x] **Step 6:** By hand, with the source changed and put back: without the guard of `ExplainAsync` the new unit test fails; with the type's text or the query's name changed in the arguments of SQLSRC228 the strengthened one fails; and with the rollback to the savepoint ending the transaction and beginning another the loosened one fails.
- [x] **Step 7:** Set the phase's row of the epic outline to `done`, and run `./format.sh`.

### Task 2: The guard's "after" half

- [x] **Step 1:** A first run, on the findings' changes alone (on `bdfbf36a`, with the same variable), had 1 lost: `OldAndNewNames.cs:81:26`, Equality, `at + 1 <= tokens.Count`, Killed to Survived.  In the "before" report 14 test cases killed it, 13 rows of `OldAndNewNamesTests.Of_WithThatCannotBeRead_IsUnknown` and `NullabilityWalkNameTests.Run_AliasAtAModifyTableThatNoRowMayHave_IsMapped`, which the findings do not touch.  By hand the mutant passed all 54 tests of the two classes and the control `at + 1 > tokens.Count` failed them, so those kills were not real.
- [x] **Step 2 (owner's decision, p98 Q4, "C, add the row"):** The row `UPDATE t SET v = 1 RETURNING old.v AS returning` of `OldAndNewNamesTests.Of_StatementOf18_NamesOldNewAndEachNameAWithGives`, where `RETURNING` is the last token.  It is outside the spec's findings.  By hand it fails on the mutant, with `ArgumentOutOfRangeException`, and passes on the real code.
- [x] **Step 3:** The run on the final tests, `main` merged at `ab856748`, which changes nothing in the scope's source or tests: 3,047 killed, 371 survived, 73 timeouts, 177 not covered, 2 `RuntimeError`, the same two.  `compare`: 3,109 detected before, 3,109 still detected, 0 lost, 0 not comparable.  `OldAndNewNames.cs:81:26` is killed by the new row alone.
  - `PostgresLive.cs:924:13` and `926:13` go from NoCoverage to Killed, and `926:49` and `PostgresConnection.cs:381:31` from NoCoverage to Survived, since the new unit test reaches them.
  - Nine more go from Survived to Killed and are not this phase's: `OldAndNewNames.cs:110:17`, killed by `Of_WithThatCannotBeRead_IsUnknown`, and seven of `TotalFunctions.cs` with `PlanPartitions.cs:52:13`, each killed by `NullabilityWalkSetOperationTests.Run_UnionAllOfExpressionsOfTheFamily_IsFalseFromTheBranches`.  Neither test nor source changed, so they are the state a process keeps between mutants, as `tools/README.md` says.
- [x] **Step 4:** `kills` after: `DescribeAsync_DeclaredTypeThatIsNoTypeName_IsSqlsrc228AndAsksNothing` as before; `ExplainAsync_OutsideADescribe_Throws` has 4 kills, 2 alone, and 3 survivors under it.
- [x] **Step 5:** Coverage, on the final tests: 6,162 of 6,832 lines.  No file falls; `PostgresConnection.cs` goes from 119 to 120 of 195, and `PostgresLive.cs` from 63 to 67 of 550.
- [x] **Step 6:** Run times, and the floor image, `SQLSOURCE_TESTS_POSTGRES_IMAGE=postgres:14.24`.  `tests/DatabaseTests/SqlServer` is not touched, so its floor run is not needed.
- [ ] **Step 7:** The pull request gives the change, the guard's results, each removed test beside its cover and the run times.

## The guard's results

| Finding | Removed | Named cover |
|----|----|----|
| F-DatabaseTests.Postgres.Describer-1-01 | `ParameterTests.DescribeAsync_OptionalFilterWithTheTypingUseFirstOrADeclaration_IsDescribed` (2 rows) | `ParameterTests.DescribeAsync_OptionalFilterWithADeclaration_IsTypedAsDeclared`; `ParameterTests.DescribeAsync_ParameterComparedWithATextualColumn_IsText` |
| F-DatabaseTests.Postgres.Describer-1-04 | `ParameterTests.DescribeAsync_TwoStatements_IsSqlsrc230AndSendsNothing` | `PostgresSessionTests.DescribeAsync_SeveralStatements_IsSqlsrc230AndAsksNothing` |
| F-DatabaseTests.Postgres.Describer-1-05 | `ParameterTests.DescribeAsync_StatementPrepareDoesNotTake_IsSqlsrc233AndSendsNothing` (5 rows) | `PostgresSessionTests.DescribeAsync_CallStatement_IsSqlsrc233AndAsksNothing`; `StatementShapeTests.RefusedKind_RefusedFirstWord_IsThatWord`; `StatementShapeTests.RefusedKind_SelectInto_IsSelectInto` |
| F-DatabaseTests.Postgres.Describer-1-06 | `ParameterTests.DescribeAsync_DeclaredTypeThatIsNoTypeName_IsSqlsrc228AndSendsNothing` | `PostgresSessionTests.DescribeAsync_DeclaredTypeThatIsNoTypeName_IsSqlsrc228AndAsksNothing` |
| F-DatabaseTests.Postgres.Describer-1-07 | `ParameterTests.DescribeAsync_SqlWithAPlaceholderOfItsOwn_IsSqlsrc234AndSendsNothing` | `PostgresSessionTests.DescribeAsync_PositionalParameterInTheSql_IsSqlsrc234AndAsksNothing` |
| F-DatabaseTests.Postgres.Describer-2-02 | `TransactionTests.ExplainAsync_WithoutPrepare_Throws` | `PostgresLiveTests.ExplainAsync_OutsideADescribe_Throws` |

| Run | Image | Tests | Run time |
|----|----|----|----|
| `tests/DatabaseTests/Postgres`, before | default | 2,189 | 1 m 25 s, 1 m 26 s |
| `tests/DatabaseTests/Postgres`, after | default | 2,178 | 1 m 36 s, 1 m 36 s |
| `tests/DatabaseTests/Postgres`, after | `postgres:14.24` | 2,178 | 2 m 32 s |
| `tests/DatabaseTests/Postgres`, after, on `ab856748` | `postgres:14.24` | 2,218 | 1 m 29 s |
| `tests/SqlSource.Tool.Tests`, before | | 9,035 | 3 m 27 s |
| `tests/SqlSource.Tool.Tests`, after, without the owner's row | | 9,036 | 2 m 50 s |
| `tests/SqlSource.Tool.Tests`, after, on `ab856748`, with coverage | | 9,037 | 5 m 24 s |

Every run in the table passed, and those that name no commit are of `bdfbf36a`.  The eleven fewer tests of the first are the rows of the findings, and the 40 more of `ab856748` are of `main`.  The halves were not measured under the same conditions, so no difference between their times is shown to be the change's.  The "before" runs of `tests/DatabaseTests/Postgres` set `UseSharedCompilation=false`, since a stuck compiler server hung the builds its tests start, and the "after" runs did not; and other sessions' containers and builds ran on the machine during both halves.

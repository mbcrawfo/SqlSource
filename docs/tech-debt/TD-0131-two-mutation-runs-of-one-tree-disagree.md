# TD-0131: Two mutation runs of one tree disagree

## Problem

Two runs of [`tools/mutation-test.sh`](../../tools/mutation-test.sh) on one tree, with the same scope, do not report the same mutants killed, so the `compare` of a guard lists `LOST` and `NOT COMPARABLE` mutants that no change caused.  [tools/README.md](../../tools/README.md#noise-in-a-comparison) says how a guard reads them.  There are five causes.

**State that a test host builds once.**  Stryker's runner for the Microsoft Testing Platform tests the mutants of a worker one after another in one test host, which it starts again only after a timeout or a crash.  A type's static fields are built once in a process, by the first test that reaches the type, under whatever mutant that test's session has active.  The script leaves out the mutants of a static initialiser, which Stryker marks static, but not those of the code such an initialiser calls: the constructor that `OldAndNewNames.None = new(...)` runs in [`OldAndNewNames.cs`](../../src/SqlSource.Tool/Describing/Postgres/Statements/OldAndNewNames.cs), or `BuildOperators`, which `[.. BuildOperators()]` runs in [`TotalFunctions.cs`](../../src/SqlSource.Tool/Describing/Postgres/Walk/Expressions/TotalFunctions.cs).  So:

- Such a mutant is only tested when its own session builds the type, in a host just started.  Otherwise the type is built already, the mutant never runs, and it survives.  `TotalFunctions.cs` 264:17, which drops the arithmetic operators of one type, survived in all three runs below, and made by hand it fails `TotalFunctionsTests.OperatorResult_RowOfTheTable_IsItsResult`.
- When such a mutant is active as its type is built, the wrong value stays for the rest of the host's life, and the tests that read it fail under every mutant tested after it there, which Stryker counts as kills.  In the earlier run below, `TotalFunctions.cs` 293:17 built the table without the comparisons of one type, and seven other mutants, three of them in `NullabilityWalk`, were reported killed by exactly the tests that 293:17 fails by hand: `NullabilityWalkPartitionTests.Run_ExpressionOverAPartitionedTableWithoutItsRow_IsProvedByItsPartitions` and three rows of `NullabilityWalkSubPlanTests.Run_AnyOverAProvedSubPlanColumn_IsNotNull`.  `NullabilityWalk.Expressions.cs` 621:17, one of the seven, fails neither by hand.  In run 1, `OldAndNewNames.cs` 110:17 was reported killed by all twelve rows of `OldAndNewNamesTests.Of_WithThatCannotBeRead_IsUnknown`, the one theory that reads `OldAndNewNames.Unknown`, which the constructor builds; made by hand it fails no test, and the scope tests the constructor's block removal, 46:5.
- The capture of what each test covers also reuses a host, so such code is covered by the first test of each host alone.  Of the 3,670 mutants of runs 1 and 2 that were neither left out nor failed to compile, 187 have different tests covering them, all in five files: `TotalFunctions.cs` 78, `OldAndNewNames.cs` 48, `PostgresIdentifiers.cs` 31, `OuterJoinGate.cs` 29 and `TypeSpellings.cs` 1.  State that a process builds on first use does the same: three mutants of [`SqlClientRunListener.cs`](../../src/SqlSource.Tool/Describing/SqlServer/SqlClientRunListener.cs), which run only when SqlClient's event source already exists in the process, were `NoCoverage` in one of phase 99's two "after" runs of `tool-describing-sqlserver` and `Survived` in the other.

**Mutants whose tests outlast their allowance and fail as well.**  Stryker ends a session at about one and a half times its tests' unmutated time and one minute more, the `additional-timeout` of `stryker-config.json`, and reports the mutant `Killed` when a failure reached it before then and `Timeout` when none did.  Under `DeclaredTypeText.cs` 262:16, which negates the loop that skips spaces, a row that fails first counts its position up through the overflow of an `int`, about four seconds.  104 rows cover the mutant, 94 of them in `DeclaredTypeTextTests`, which made by hand took 6 minutes 15 seconds, with 88 rows failing, where it takes under a second unmutated: every session of it runs out of time, and its status most likely turns on whether a failing row's result reached Stryker first.  It was `Killed` in the earlier run, on a machine that other runs shared, and `Timeout` in runs 1 and 2, alone.  Five other mutants of `PlanExpression.cs`, `PlanExpression.Proofs.cs` and `PlanTokens.cs` moved between `Killed`, `Survived` and `Timeout` in the same pair, most likely by their time too; they were not made by hand.  A move between `Timeout` and `Survived` shows as `LOST`, as `PlanExpression.cs` 675:37 did.

**Mutants that recurse without end.**  They overflow the stack, `RuntimeError`, or run out of time, `Timeout`, from run to run, as [tools/README.md](../../tools/README.md#limits) records for `ExpressionProofs.Operators.cs`.

**Mutants that read memory left unfilled.**  A mutant that reads past what was written of a buffer an `ArrayPool` hands back sees what the process left there before, so one test kills it in one run and none in another, as [tools/README.md](../../tools/README.md#limits) records for two of `Parsing/`.  Its kill does not repeat by hand.

**One line of the guard's line coverage.**  `Cli.cs` 123, the end of the `finally` of `Cli.Run`, had 0 hits in one of phase 99's two coverage runs of `tests/SqlSource.Tool.Tests` on one tree and 2 in the other.  Only `TerminationTests.Run_ConsoleThatIsClosed_CancelsTheRunWhichLeavesNoFolder` reaches it on Windows, in a child process, and Windows ends that process when the handler of the closed console returns, which `ended.Set()`, two lines before, lets happen: the line is most likely lost when the system ends the process first.  Five runs of `TerminationTests` alone all hit it.

The runs, all of `tool-describing-postgres` on Windows with Stryker 5.1.0, on the same sources and the same tests of the scope, as the texts each report holds show:

| Run | When | Mutation time | Against run 1 |
|----|----|----|----|
| The earlier run, measured for [#467](https://github.com/mbcrawfo/SqlSource/pull/467) | 2026-12-01, beside other runs | 30 min | 9 `LOST`, 3 `NOT COMPARABLE`; and 1 and 1 the other way |
| Run 1 | 2026-12-02, alone | 28 min | |
| Run 2 | 2026-12-02, alone, right after run 1 | 27 min | 1 `LOST` the other way, `OldAndNewNames.cs` 110:17 |

## Why it exists

Stryker's runner has no host for each mutant, which [stryker-net#3742](https://github.com/stryker-mutator/stryker-net/issues/3742) asks for.  Stryker also tracks at run time which mutants run inside a static initialiser, but it marked none of these in any run: the first run's exclusions hold only the initialisers themselves.  Its `perTestInIsolation` mode starts a host for each test of the capture, which would make the coverage exact, but the mutants are still tested in a reused host, so the false kills and survivors stay, and every run of the script would pay a host start for each test twice.  A longer allowance moves the timing edge without removing it, and holds a worker longer for each mutant that truly hangs.

## Impact

Medium.  A guard checks each `LOST` and `NOT COMPARABLE` mutant by hand, and the test review's evidence holds kills that are not real and survivors that are not, which it may read as a test's own kill or a gap.  On an idle machine two runs differed in 1 of 3,493 tested mutants; beside other work, in 14.  The pattern is common in both projects: besides `TotalFunctions`, 19 static initialisers call a static method of their own file, `TypeKeyNames.NamesOf` and `PostgresTypeMap.BuildRows` among them, more build their own type with `new(...)`, as `TypeSpellings.None` does, and `BatchRewrites` and `RowDescriptions` build a `Lazy<T>` once.

## Proposed fix

Leave out the mutants of code that a type's initialisation runs, as the static ones are.  `StaticMutantReader` of [`tools/MutationReport`](../../tools/MutationReport/) would read the project's sources with Roslyn's syntax trees, find each static field and property initialiser and static constructor, and follow, transitively, the members they call: a constructor through `new(...)` or `new T(...)`, a method by its name, overloads alike.  The spans of those members join `static/exclusions.txt`, and the README says that their mutants, like the static ones, are never tested.  State built on first use, such as a `Lazy<T>`, a cache or SqlClient's event source, is not found that way and stays.

The whole fix is a host for each mutant, if Stryker adds one: it would remove every false kill and survivor of the first cause, at the cost of a host start for each mutant.

## Trigger

Stryker shipping stryker-net#3742, or a guard that the noise blocks, as a `LOST` mutant that a changed test killed and whose check by hand cannot be done.

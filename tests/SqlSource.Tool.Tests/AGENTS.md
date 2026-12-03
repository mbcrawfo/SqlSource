# AGENTS.md - tests/SqlSource.Tool.Tests

## Where a test goes

- **The fakes and helpers that only the tool's tests use stay at this project's root**, in the namespace `SqlSource.Tool.Tests`, which every sub-folder sees without a `using`.  So do the tests of `ToolHost`, of `Outcome` and of a helper.
- **The tests of the `Fixtures/` and `Realistic/` harnesses of `tests/SqlSource.Tool.Testing` mirror their folder here**, in `Fixtures/` and `Realistic/`; the tests of its other helpers stay at the root.

- **A new or renamed folder directly under this project, or a renamed namespace or class that a filter of `.claude/skills/reviewing-test-quality/scopes.txt` or a line of its `broad-tests.txt` names, changes those files in the same commit**, or `SkillDataTests` of `tests/SqlSource.Repository.Tests` fails.

## Processes and the environment

- **A test that needs the answers of `tests/SqlSource.Tool.Testing/FakeProcessRunner.cs` in an order, or several open at once, holds them with `ProcessGate.cs`**, and not with `Task.Delay`.
- **A test that changes the environment of the test process is in the collection `ChangesTheEnvironment`**, which runs alone, and puts back what it changed.
- **A test of the online build gives the build the stand-in of the tool through `StandIn.CommandSwitch` and tells it what to do through `StandIn.Tell`**, never a script, which would not run on Windows.
- **A test that takes for granted that no `.git` is above the system's temporary folder skips through `AboveTheTempFolder.SkipWhenInARepository`**, since a machine may hold one there: the watch climbs to it.
- **A test that starts a program of the operating system skips with `Programs.SkipUnlessOnPath`** where the program is missing, and one that needs a program that waits takes it from `Programs.Waiter`, whichever the operating system.
- **A test compares no text that System.CommandLine wrote**: only the tool's package drops its other languages, so a test may see them.

## Fixture projects and bundles

- **`Fixtures/Projects/` holds projects that are never built or restored.**  They are not compiled into the test project, and a test that leaves an `obj` in the repository, or a file in a fixture, is a bug ([fixture projects](../README.md#fixture-projects)).
- **The fixtures of `Fixtures/Describers/` and `Fixtures/Bundles/` are compared byte for byte**: both are `text eol=lf` in `.gitattributes` and have `.editorconfig` sections.


> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.

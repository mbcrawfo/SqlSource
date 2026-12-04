# AGENTS.md - src/SqlSource.Tool

How the tool works: [`tool.md`](../../docs/architecture/tool.md).
How the PostgreSQL describer works: [`postgres-describer.md`](../../docs/architecture/postgres-describer.md) and [`postgres-nullability.md`](../../docs/architecture/postgres-nullability.md).
How the SQL Server describer works: [`sqlserver-describer.md`](../../docs/architecture/sqlserver-describer.md).

Where each of the tool's tests goes: [`tests/README.md`](../../tests/README.md).

## The project

- **The tool shares the generator's code and never copies it.**  It references `src/SqlSource/SqlSource.csproj` and sees its internals ([folders](../../docs/architecture/tool.md#folders)).  Code that both need goes in the generator's project, where `netstandard2.0` and Roslyn 4.14.0 bound it.
- **It targets `net8.0` with `RollForward` `Major`, and references a current Roslyn by `VersionOverride`.**  Do not raise the target: a user with only the .NET 8 SDK must be able to run it.  `tools/check-tool-install.sh` runs the packed tool on the newest runtime the machine has.
- **`README.md` here is the package's short page on nuget.org**: what the tool is for, how to install it, its commonest commands, and links to the manual and the repository's `README.md`.
- **The tool is documented in `site/reference/`**, a command, option, environment variable or exit code in `cli.md`.
- **`README.md` states nothing that a page of `site/` does not own.**

## The host

- **Everything from outside comes through `ToolHost`.**  Nothing reads `Console`, `Environment`, `RuntimeInformation` or the current directory except `ToolHost.Create` and `Cli.Run` ([the host](../../docs/architecture/tool.md#the-host)).
- **The clock is `ToolHost.Time`.**  The time of a log's events and how long a step took come from it, never from `DateTime` or `Stopwatch`.
- **Every file event comes through `ToolHost.Watch`**: nothing else makes a `FileSystemWatcher` or lists a folder on a timer ([the watches](../../docs/architecture/tool.md#the-watches)).
- **Every process goes through `ToolHost.Processes`.**  `Processes/ProcessRunner.cs` is the only code that starts one, and a test gives `tests/SqlSource.Tool.Testing/FakeProcessRunner.cs`.
- **The tool never restores and never builds a project, and writes nothing into one but its sidecars** ([evaluating a project](../../docs/architecture/tool.md#evaluating-a-project)).  Do not add `-restore`, a target of a build, or a file under a project's folder: `tests/SqlSource.Tool.Tests/Projects/FixtureProjectTests.cs` checks that a project has no `obj` afterwards.
- **A sidecar is written or deleted by `Describing/SidecarStore.cs` and by nothing else.**

## Results and errors

- **A result that may fail has one shape where files meet.**  A method that another file calls and that gives one value or one reason returns an `Outcome<TValue, TFailure>` and reports nothing: its caller does, as `PlanSteps.FindUnit` reports what `Projects/RunUnitFinder.cs` found.  `Outcome.cs` says what is no `Outcome`, and how one of a value that must be disposed is made.
- **Every error goes through `Reporting/Reporter.cs` with a descriptor of `ToolDiagnostics`**, or of `SqlDiagnostics` where the generator reports the same condition.  The descriptors are in the generator's project; `src/SqlSource/Diagnostics/AGENTS.md` lists the four places a new one touches.  A wrong command line is the one exception, below.
- **The exit code is `0`, `1` or `2`, and `Cli.ExitCodeOf` takes it from the reporter**: a command reports and goes on, never returns `1`, and reports a query it could not describe as an error, never `SQLSRC219` ([exit codes](../../site/reference/cli.md#exit-codes), [the steps of a run](../../docs/architecture/tool.md#the-steps-of-a-run)).
- **Every text the tool prints and did not write goes through `Reporting/OneLine.cs`**, which writes a line break as a space: an argument of a message, a path, a label, the name of an unknown option.
- **A token's path is printed or logged in full only when `UsageValue.MayBePrintedAsPath` allows** ([why](../../docs/architecture/tool.md#how-a-path-is-named)), so a new place that prints one takes its `UsageValue`.
- **No error carries a hint to a log.**  A failed `describe` with no log ends with `Cli.RunAgainLine` instead, but not under `--online` or `--watch`.
- **An exception is `SQLSRC200`**, and `Describing/DatabaseRuns.cs` rethrows a describer's as a `DescriberFaultException` without the connection's value ([describing](../../docs/architecture/tool.md#describing)).
- **No `catch (InvalidOperationException)` may stand between `Describing/DatabaseRuns.cs` and `Cli.RunCommandAsync` or `Watching/WatchSession.cs`**: `DescriberFaultException` derives from it, so the catch would swallow the fault.

## A connection's value

- **A connection's value goes to the describer and nowhere else** ([where a connection's value goes](../../docs/architecture/tool.md#where-a-connections-value-goes)).  The parts that `IQueryDescriber.SecretsOf` returns and the text of `RewriteOf` are all a describer gives back that holds it, which the run uses only to remove them and to refuse a capture.
- **A type that holds the value overrides `ToString` to leave it out**, as `ConnectionArgument`, `ConnectionSecret`, `DatabaseConnection`, `OpenRequest` and `UsageValue` do: a record prints its members.
- **Every text of a describer that is printed, said under `--verbose` or logged has the secret removed**, whatever the describer's rule: by `Describing/Redaction.cs`, by a describer's log, `Logging/SessionRunLog.cs`, and by `RunTrace.Without` once a database's connection is found.
- **A new event that carries what a describer gave gets a case in `tests/SqlSource.Tool.Tests/Logging/RunLogRedactionTests.cs`**, and a new place that prints it one in `tests/SqlSource.Tool.Tests/Commands/SecretTests.cs`.

## What a run says

- **A step that reports nothing writes no event either**: its caller writes it from what the step returned, as for the planner, `RunDecisions`, `FileOutcomes` and `SidecarCheck` ([the trace](../../docs/architecture/tool.md#the-trace)).
- **Under `--online` a run always prints a line of the tool's own**, an error or a `sqlsource:` line: `SqlSourceRunOnline` reads silence as a tool that could not start, a bare exit code of 1 as `SQLSRC027` ([why](../../docs/architecture/tool.md#build-integration-options)).  A plan error the compiler reports too goes through `Reporter.ReportWithoutWriting`.

## The command line

- **A wrong command line is reported by `UsageCheck.cs`, before System.CommandLine reads it, and never repeats a token's text**, since a token can be a secret ([reading a command line](../../docs/architecture/tool.md#reading-a-command-line)).  Its lines have no id and do not go through the reporter.
- **`UsageCheck` and System.CommandLine must read a command line the same way**, or `Cli` runs nothing.  An option is declared by the rules in the remarks of `SharedOptions`, and the remarks of `UsageCheck.cs` name the tests that hold the two together, which a new option joins.
- **A command's own rules for its values are in the command**, as `DescribeCommand.CheckUsage`, whose lines name a position and never a token.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.

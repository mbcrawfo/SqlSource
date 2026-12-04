# 0-5 - Local validation: scopes that name any set of engines

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 0.  **Needs:** nothing.  **Closes:** T11, T13.

## Goal

`tools/test-scopes.txt` declares its engines, and a path's scope is `none`, `all` or a list of them.  `TestScopes` and `pre-commit-validation.sh` read any number of engines and hold no engine's name, so 1-3b adds `mysql` and `mariadb` by editing the file alone.  Every file that is provably one engine's gets that engine's scope.  The three scripts that covered "both engines" when given no argument loop over a list, and each takes the engines to work on.

**What it does not do.**  It does not reduce how often a run starts every engine.  Most changes touch shared generator or tool code, which stays `all`, and the replay under [Risks and checks first](#risks-and-checks-first) shows the narrowed files change almost nothing.  The unit makes the scopes able to name any set of engines, which the epic needs.  Whether shared code should run fewer engines locally, with CI as the backstop, is an open decision of the owner's that this unit does not take.

No file under `src/` changes, and nothing a user sees.

## Today

- **The file** has four `project` lines, 18 lines of `postgres` or `sqlserver` and 18 of `none`.  A path no line matches is `both`.
- **`tests/SqlSource.Repository/TestScopes.cs`** holds `enum TestScope { None, Postgres, SqlServer, Both }` and `TestScopes`: `Parse`, `Of(path)`, `Runs(project, scope)`, `Lines`, `Projects` (assembly name to `TestScope`), `ProjectFiles`, `Matches`, `ProjectOf`.  `RepositoryRoot.Refuse` and `ProjectIncludes.Refused` call `Of` and `Runs` and print the scope.
- **`pre-commit-validation.sh`** reads the file into four arrays, and `scope_of` falls to `both`.  It names the engines in two triggers, two `decide` calls, the test of both verdicts that chooses the solution over a temporary `tests.slnf`, two more `decide` calls for a solution not read whole, and two `step '<engine> tests'` lines.  It is written for bash 3.2, macOS's, as its comment at `collect` says: no associative array, and each verdict in a variable whose name is computed, with `printf -v` and `${!name}`.
- **`tools/pull-test-images.sh [image ...]`** pulls both defaults, read with `sed` from `DefaultImages.cs`, then each argument.  Both workflows call it with no argument.
- **`tools/record-fixtures.sh [postgres|mssql]`** ends in `record postgres` and `record mssql`; **`tools/describe-end-to-end.sh`**, which takes no argument, in `describe_postgres` and `describe_sqlserver`.
- **Tests**, in `tests/SqlSource.Repository.Tests/Validation/`: `TestScopesTests`, `TestScopesFileTests`, `RepositoryRootTests`, `ProjectIncludesTests`, `ContainerProjectInputsTests`; and a `RunningProjectTests` in each container project.  No test runs the script.

## Design

### The grammar

Blank lines and lines that start with `#` are skipped.  Every other line is one of three, its words separated by spaces:

| Line | Meaning |
|----|----|
| `engine <name>` | Declares an engine.  The name is a lower-case letter, then lower-case letters and digits. |
| `project <engine> <csproj>` | A container project and the one engine that runs it, as today. |
| `<scope> <pattern>` | The scope is `none`, `all`, or engine names joined by commas with no space.  The pattern is as today. |

The first scope line that matches decides, and a path none matches is `all`.  `all` is every engine, those declared later included, so a list of today's engines is another scope.  A name is declared above its first use, so each reader goes through the file once.

`TestScopes.Parse` refuses, with a `FormatException` that names the line:

- an `engine` line without exactly one name; a name outside the grammar; the names `none`, `all`, `both`, `engine` and `project`; a name declared twice;
- a `project` line without exactly three words, with an engine not declared above, or with a project already listed;
- a scope line without exactly two words; the scope `both`, with a message that says to write `all`; a list with an empty item, a name not declared above, a name twice, or `none` or `all` in it;
- a pattern with a character refused today.

The name's grammar exists because the script builds variable names from it.

**What a narrow line may name.**  A line whose scope is a list of engines names one of two things, and the test of the real file holds it:

- **A folder**, as `<folder>/*` with no other `*`, when everything under it is the code of that engine or of that list alone: `postgres src/SqlSource.Tool/Describing/Postgres/*` today, `mysql,mariadb tests/DatabaseTests/MySqlFamily/*` in 1-3b.
- **One file**, with no `*`, when the file sits in a folder that other engines' code shares, such as `src/SqlSource/Generation/Types/Maps/` or `tests/DatabaseTests/TestHarness/`, and only after its callers are read.

It never names files of a shared folder by a part of their name, such as `Snapshot/Postgres*`, which would scope a file nobody has read.  A new file in a shared folder falls to `all` until it gets its line.  `none` and `all` lines are not held to this.

### The file for today's two engines

`+` marks a new line and is not part of the file; the rest is today's.  The header comment states the grammar.

```
+ engine postgres
+ engine sqlserver

  project postgres tests/DatabaseTests/Postgres/Postgres.csproj
  project postgres tests/DatabaseTests/Postgres.Npgsql8/Postgres.Npgsql8.csproj
  project sqlserver tests/DatabaseTests/SqlServer/SqlServer.csproj
  project sqlserver tests/DatabaseTests/SqlServer.SqlClient61/SqlServer.SqlClient61.csproj

  none .sqlfluff
  none .sqlfluffignore
  none */.sqlfluff

+ all tests/DatabaseTests/TestHarness/SqlServerStart.cs
+ all tests/SqlSource.Testing/Generator/NpgsqlReferences.cs
+ all tests/SqlSource.Testing/Generator/SqlClientReferences.cs

  postgres src/SqlSource.Tool/Bundles/Renaming/Postgres/*
  postgres src/SqlSource.Tool/Describing/Postgres/*
+ postgres src/SqlSource/Generation/Emitting/PostgresParameterBinder.cs
+ postgres src/SqlSource/Generation/Types/Drivers/NpgsqlColumn.cs
+ postgres src/SqlSource/Generation/Types/Drivers/NpgsqlProbe.cs
+ postgres src/SqlSource/Generation/Types/Maps/PostgresTypeMap.cs
+ postgres src/SqlSource/Snapshot/PostgresType.cs
+ postgres src/SqlSource/Snapshot/PostgresTypeKind.cs
  postgres tests/DatabaseTests/Postgres/*
  postgres tests/DatabaseTests/Postgres.Npgsql8/*
  postgres tests/DatabaseTests/TestHarness/Postgis/*
+ postgres tests/DatabaseTests/TestHarness/PostgisContainer.cs
+ postgres tests/DatabaseTests/TestHarness/PostgresContainer.cs
+ postgres tests/SqlSource.Tool.Testing/Bundles/PostgresBundleLeaks.cs
  postgres tests/SqlSource.Tool.Tests/Bundles/Renaming/Postgres/*
  postgres tests/SqlSource.Tool.Tests/Fixtures/Describers/postgres/*
  postgres tests/SqlSource.Tool.Tests/Fixtures/Projects/Single/*
  postgres tools/build-postgis-image.sh
  postgres tools/platform.sh

  sqlserver src/SqlSource.Tool/Bundles/Renaming/SqlServer/*
  sqlserver src/SqlSource.Tool/Describing/SqlServer/*
+ sqlserver src/SqlSource/Generation/Emitting/SqlServerParameterBinder.cs
+ sqlserver src/SqlSource/Generation/Types/Drivers/SqlClientColumn.cs
+ sqlserver src/SqlSource/Generation/Types/Drivers/SqlClientProbe.cs
+ sqlserver src/SqlSource/Generation/Types/Maps/SqlServerTypeMap.cs
+ sqlserver src/SqlSource/Snapshot/SqlServerType.cs
+ sqlserver src/SqlSource/Snapshot/SqlServerUserType.cs
+ sqlserver src/SqlSource/SqlServerNames.cs
  sqlserver tests/DatabaseTests/SqlServer/*
  sqlserver tests/DatabaseTests/SqlServer.ClrType/*
  sqlserver tests/DatabaseTests/SqlServer.SqlClient61/*
+ sqlserver tests/DatabaseTests/TestHarness/EndToEnd/SqlServerAllTypesRows.cs
+ sqlserver tests/DatabaseTests/TestHarness/SqlServerContainer.cs
+ sqlserver tests/SqlSource.Tool.Testing/Bundles/SqlServerBundleLeaks.cs
  sqlserver tests/SqlSource.Tool.Tests/Bundles/Renaming/SqlServer/*
  sqlserver tests/SqlSource.Tool.Tests/Fixtures/Describers/mssql/*
  sqlserver tests/SqlSource.Tool.Tests/Fixtures/Projects/SqlServer/*

  none tests/DatabaseTests/Postgres.SyncAsync/*
  none tests/DatabaseTests/QueryMethodAllocation/*
  none tests/DatabaseTests/SqlServer.SyncAsync/*
  none docs/*
  none site/*
  none examples/*
  none tools/*
  none .github/*
  none tests/SqlSource.Repository.Tests/*
  none tests/SqlSource.Tests/*
  none tests/SqlSource.Tests.RoslynFloor/*
  none tests/SqlSource.Tool.Tests/*
  none tests/SqlSource.Tool.StandIn/*
  none src/sqlfluff-templater-sqlsource/*
  none *.md
```

Every new narrow line names one file, since each sits in a shared folder; the folder lines are today's.

**Why the narrow lines are safe.**  Four things hold for all of them.  The build step always builds the whole solution, so the generator runs on the skipped engine's projects, and a change that stops them compiling fails the run.  `tests/SqlSource.Tests` and `tests/SqlSource.Tool.Tests` always run, with both engines' golden files and fixtures.  No container project holds a query of another engine: its `sqlsource.json` files name its own dialect alone.  And CI runs every engine on every pull request, so a wrong line costs a failure found in CI, never a test that did not run.  Then, as read at `4f58251a`:

| Files | Who reaches them |
|----|----|
| `PostgresTypeMap.cs`, `SqlServerTypeMap.cs` | `QueryTyper`, `LibraryRows.Find` and `ConversionPlanner`, with that engine's record or in its arm of a `DatabaseEngine` switch, and `SqlServerParameterBinder`.  The settings' key names are `TypeKeyNames`' own rows. |
| The two binders | The static fields of `ParameterBinder`, chosen by its engine switch. |
| The two probes and their column enums | Both probes are read from every compilation, but a value is used only through `DriverProbes.Of`, by `RegisterDriverReport` under the engine's own uses-entries node, by the engine's map, and, for `AtLeast10`, in PostgreSQL's arm of `ConverterTargetsExtensions.Of`. |
| The four `Snapshot/` files | The shared reader, writer, comparer and typer match on the record, and the tool names each only under its engine's `Describing/` folder.  One test of SQL Server's project, `RealisticSamplesTests.Batch_ParameterWithAnotherEnginesType_ThrowsNamingIt`, constructs a `PostgresType` as a foreign type and needs only that it compiles. |
| `SqlServerNames.cs` | SQL Server's map and binder, `LibraryRows.BuildSqlServerSpatialRows`, `ConversionPlanner.SpatialOf` after its engine switch, `TypeDiagnostics` under `NeedsSqlServerTypes`, `NetTopologySuiteConversions.InstanceOf`, and `Describing/SqlServer/`. |
| The four harness files | Their engine's projects, and `QueryMethodAllocation`, which the script never runs.  No file of a SQL Server project names a PostgreSQL type of the harness, nor the reverse. |
| The two `*BundleLeaks.cs` | Their engine's container project and `SqlSource.Tool.Tests`; neither calls the other. |

**The three `all` lines** record files whose name says one engine and whose code does not, so that nobody narrows them by name:

- `SqlServerStart.cs` also declares `IStartingContainer` and `Testcontainer<TContainer>`, through which `EngineImage.StartOnceAsync` starts PostgreSQL's containers.
- `NpgsqlReferences.cs` and `SqlClientReferences.cs` are named by the shared helpers of `tests/SqlSource.Testing/Generator/`, in `MethodRuns`, `ModelRuns`, `RepositoryRuns` and `CachingScene` as a default for any caller.  Who reaches those helpers was not read call by call.

**How 1-3b will read** (shown, not added):

```
engine mysql
engine mariadb
project mysql tests/DatabaseTests/MySql/MySql.csproj
mysql,mariadb src/SqlSource.Tool/Describing/MySql/*
mysql,mariadb tests/DatabaseTests/MySqlFamily/*
mysql tests/DatabaseTests/MySql/*
```

### `TestScope` and `TestScopes`

`TestScope` stops being an enum and gets its own file, `tests/SqlSource.Repository/TestScope.cs`:

```csharp
public readonly struct TestScope : IEquatable<TestScope>
{
    public static TestScope None { get; }                  // the default value
    public static TestScope All { get; }
    public static TestScope For(params string[] engines);  // one or more names
    public bool IsAll { get; }
    public IReadOnlyList<string> Engines { get; }          // empty for None and All
    public bool Includes(string engine);                   // true for All
    public override string ToString();                     // none, all, or a,b
}
```

Two scopes are equal when both are `All` or their lists are equal in order; `Parse` puts a list in the order of the `engine` lines, so `b,a` is `a,b`.  It holds names and not a bit mask over the declared engines, so that a scope prints itself in the file's words without its table.

In `TestScopes`:

- New: `IReadOnlyList<string> Engines`, the declared names in order.
- `Projects` becomes `IReadOnlyDictionary<string, string>`, assembly name to engine.
- `Of` returns `TestScope.All` for no match.
- `Runs(project, scope)` is `!Projects.TryGetValue(project, out var engine) || scope.Includes(engine)`.
- The other public members keep their signatures.

`RepositoryRoot` and `ProjectIncludes` keep their code.  Their messages now carry the file's words (`is none`, `is mysql,mariadb`), which a reader can search the file for.

### `pre-commit-validation.sh`

- The read loop gains an `engine` arm that fills an array `engines`.  With none declared the script stops and names the file.  It still does not validate the file; the tests do.
- `scope_of` falls to `all`, and a change to the scopes file itself is `all`.
- Each engine has three variables, `engine_<name>_trigger`, `engine_<name>_go` and `engine_<name>_why`, written and read as `first`, `decide` and `step` do today.  The prefix keeps an engine from colliding with a step's key such as `format`.
- **Triggers.**  For each changed path, a loop over `engines` calls `first "engine_${engine}_trigger"` when the scope is `all` or `",$scope,"` holds `",$engine,"`.  Then one `decide "engine_$engine"` per engine, with its trigger and `$no_scope`.
- **The filter.**  The tests run the solution itself when every engine's verdict is `true`, and otherwise the temporary `tests.slnf`, built as today; the project loop sets `decision="engine_${project_engines[index]}"`.  When the solution was not read whole, a loop decides every engine again with the `unread` reason.
- One `step "$engine tests" "engine_$engine"` per engine, in the file's order.
- The two paths of `needs_packages` that hold `PostgresExamples` and `Bundles/postgres/` stay: they are files a package check reads, not a scope.

`--plan` keeps its format, with one line per declared engine where the two were, each with the first path that set it off:

```
  run   test                  always
        through a filter of SqlSource.slnx
        run   tests/DatabaseTests/Postgres/Postgres.csproj  (src/SqlSource/Snapshot/PostgresType.cs)
        skip  tests/DatabaseTests/SqlServer/SqlServer.csproj  (no change in its scope)
  run   postgres tests        src/SqlSource/Snapshot/PostgresType.cs
  skip  sqlserver tests       no change in its scope
```

### The three scripts

- **`pull-test-images.sh [engine ...] [image ...]`.**  An argument with `:` or `/` in it is an image, as every pinned image has; any other must be an engine declared in `tools/test-scopes.txt`, or the script prints its usage and exits 2 before it pulls.  It pulls the default image of each engine named, or of every declared engine when none is named, then each image.  A call with no argument does what it does today, so the workflows do not change here.  One function, `default_image_of <engine>`, maps the engine to its constant of `DefaultImages.cs` and fails for an engine with no row; 0-7a replaces its body.
- **`record-fixtures.sh`** gains `ENGINES=(postgres mssql)` beside `engine_row`.  The usage text is built from it, and the no-argument path checks every name with `engine_row`, then records each.
- **`describe-end-to-end.sh [engine ...]`** gains `ENGINES=(postgres mssql)`, the words `record-fixtures.sh` takes, so `describe_sqlserver` becomes `describe_mssql`.  Each argument must be in the list, or the script prints its usage and exits 2 before it starts a container or deletes a file.  It ends in a loop that calls `"describe_$engine"` for each engine named, in the list's order and once each, or for every engine of the list when none is named.  A part already deletes and writes only its own engine's sidecars, those of its test project, its realistic cases and its example project, so a run for one engine leaves the others' files alone.

The recording scripts keep lists of their own and do not read the declared engines: their word is the dialect's name (`mssql`, where the scopes say `sqlserver`), and 1-3b declares an engine before a later unit gives it a fixture to record.

## Tests

`TestScopesTests` reads a text of three invented engines, so that no name is special:

```
engine alpha
engine beta
engine gamma
project alpha tests/A/A.csproj
project beta tests/B/B.csproj
project gamma tests/C/C.csproj
none shared/docs/*
alpha,beta shared/ab/*
gamma shared/c/*
all shared/*
```

It holds: `Engines` in order; the first match wins; no match is `All`; `shared/ab/x` includes `alpha` and `beta`, not `gamma`, and prints `alpha,beta`; `beta,alpha` parses to the same scope; `Runs` for a project of each engine against `None`, its own engine, a list with and without it and `All`, and for an unlisted project; and each refusal of [the grammar](#the-grammar) as a row of a theory that names its line, `both` with `all` in its message.  The tests of matching, comments and refused characters stay.

`TestScopesFileTests`:

- `Of_RealPath_IsDecidedAsIntended` takes the file's words, and gains a row for each `+` line and, as `all`, for `DefaultImages.cs`, `LibraryRows.cs` and `ParameterBinder.cs`.
- `RepositoryFile_Projects_AreTheFourContainerProjects` is replaced: `ProjectFiles` equals the test projects of `SqlSource.slnx` under `tests/DatabaseTests/` whose own file's scope is not `none`.  A test project is one whose file references `xunit.v3`, the rule of `CiTestProjectsTests`, which moves to a new class `SolutionProjects` in `tests/SqlSource.Repository.Tests/` that both use.
- New: every declared engine has a project, and every project file's own scope runs it.
- New: every line whose scope is a list of engines has a pattern that is `<folder>/*` with no other `*`, or holds no `*`, as [the rule](#the-grammar) says.  Today's 18 engine lines pass as they are.  That a folder is wholly its engines', and that a file's callers were read, stay with the reviewer.

A new `ValidationScriptTests`: for each engine the real file declares, no line of `pre-commit-validation.sh` outside its comments holds the name with no letter, digit or `/` on either side.  It fails on `mysql_trigger` and passes on a path.

`RepositoryRootTests`: its texts gain `engine` lines, and a new case scopes a path to two of three engines, which passes for a project of either and throws for the third's with the list in the message.  `ProjectIncludesTests` and `ContainerProjectInputsTests`: `is None` becomes `is none`, and the helper's text declares its engine.  The four `RunningProjectTests` do not change: `Projects` is still keyed by assembly name.

**Shown in the pull request**: `--plan` for one path of each `+` line, giving one engine; `./pre-commit-validation.sh --full` green, where `RepositoryRoot` would refuse a read the new lines broke; one run of each recording script with no argument that leaves no diff in the fixtures and sidecars; and `describe-end-to-end.sh postgres`, which starts no SQL Server container.

**Not changed.**  `tests/SqlSource.Repository.Tests/TestReview/SkillDataTests.cs` reads `.claude/skills/reviewing-test-quality/projects.txt`, the test review's list of projects.  This unit adds no project, so neither changes; a later unit that adds a test project changes that list in the same pull request.

## Documents

- `tools/test-scopes.txt`'s header, and `tools/README.md`: "Test scopes" (the grammar, the rule for a narrow line, the tests), "Pulling the test images", "Recording scripts".
- `tools/AGENTS.md`: the `record-fixtures.sh` rule names `ENGINES`; a new rule, in the words of [the grammar](#the-grammar): an engine's line names a folder that is wholly that engine's or that list's code, as `<folder>/*`, or one file of a folder other engines share, after its callers are read, and never part of a file's name.
- `src/SqlSource/AGENTS.md` and `tests/DatabaseTests/AGENTS.md`: one rule each, that a file scoped to one engine holds that engine's code alone, as the tool's engine folders say.  The second also says that an engine's first project adds its `engine` line.  0-7b, which makes room in `src/SqlSource/AGENTS.md`, measures that file after this unit's rule is in it.
- `tests/README.md` ("Reading the repository") and `CONTRIBUTING.md`: "a pair" becomes an engine's projects, with the scope words.
- "Writing the sidecars" of `tests/DatabaseTests/Postgres/README.md` and `tests/DatabaseTests/SqlServer/README.md`: the engine argument of `describe-end-to-end.sh`.
- Comments: the heads of `pre-commit-validation.sh`, `TestScopes.cs` and the three scripts, and `tests/Fixtures.props`.
- The outline's units table: 0-5 `done`.

## Out of scope

- The workflows passing engines to `pull-test-images.sh`: 0-6.  The registry that replaces `sed` over `DefaultImages.cs`: 0-7a.
- `engine mysql`, `engine mariadb` and their lines: 1-3b.
- Scopes by area within a project.
- A rule that lets a change to shared code run fewer engines locally.  The owner decided on 2026-12-04 that shared code starts every engine, and will look again when 1-3b has measured what the two new legs cost locally.

## Left to the plan

- The wording of each `FormatException` and of the usage texts.
- Whether `TestScope` holds an array or an immutable array.
- The names of the new test methods.

## Risks and checks first

- **The narrowing saves little.**  A review replayed the last 300 commits that are not merges through today's file and through this design.  Commits whose verdict is every engine go from 94 to 92.  Nine commits touch a newly narrowed file, and seven of those also touch a path no line matches.  What still falls to `all` is `src/SqlSource/Generation` (36 commits), the shared folders of the tool, and the harness (11).
- **An `all` run costs more with each engine.**  With four engines it starts twice the containers it does today.  Several sessions that run an `all` scope at once share one Docker VM, so the implementation manager's limit of sub-phases in flight is bounded by that VM's memory.
- **A narrowed file gained a caller.**  Before writing a line, search the solution again for the types its file declares; a use from another engine's path leaves the line out, and the pull request says so.  0-2 and 0-3 may be changing these files.
- **A narrowed file was renamed.**  `RepositoryFile_EveryPattern_MatchesAFile` fails; fix the line.
- **bash 3.2.**  Run `--plan` under `/bin/bash` on macOS.  An empty array needs the `${a[@]+"${a[@]}"}` form the script uses today.
- **Shouldly compares strings without case by default**, so a test of a message that must hold `none` and not `None` asks for case.

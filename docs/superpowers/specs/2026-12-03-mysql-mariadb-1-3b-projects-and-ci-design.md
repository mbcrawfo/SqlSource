# 1-3b - The two database-test projects and their CI legs

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 1.  **Needs:** 1-3a, 1-1a, 0-5, 0-6.  **Closes:** nothing.

## Goal

`tests/DatabaseTests/MySql` and `tests/DatabaseTests/MariaDb` exist.  Each starts its server through the harness of 1-3a, holds the server to its image, and runs in a CI leg of its own on its default and floor image.  Nothing of the describer or the generator is tested yet: the unit proves the linking, the dark switch in a real build, the scopes and the CI legs, so that 1-4 to 1-6 add tests and no plumbing.

## Today

- **After 1-3a** the harness has `MySqlFamilyContainer` with `MySqlContainer` and `MariaDbContainer`, `EngineImage.MySql` and `.MariaDb`, `EndToEndEngine.MySql` and `.MariaDb`, the family's six lines of `pinned-images.txt`, and `ImageProblems` on a started container.  `PinnedImagesTests` passes over the two engines, which no scope declares, and `SupportedVersionsTests.ListedEngines` leaves them out through its list `AwaitingProjects`.  No project references `MySqlConnector`.
- **Projects.**  `tests/DatabaseTests/Directory.Build.props` sets `AssemblyName` and `RootNamespace` alone.  `Postgres.csproj` imports `SqlSource.props` and `.targets` by path, and references the generator as an analyzer and four test libraries.  Five projects grant it `InternalsVisibleTo`: `src/SqlSource`, `src/SqlSource.Tool`, `SqlSource.Testing`, `SqlSource.Tool.Testing` and the harness.
- **Sharing.**  `TestLayoutTests.TestProjects_CompileIncludes_ReachNoFileOfAnotherProject` allows one `Compile` include from outside a project, RoslynFloor's glob; `tests/AGENTS.md` states the rule.
- **Scopes.**  After 0-5, `tools/test-scopes.txt` declares `postgres` and `sqlserver`.  `TestScopesFileTests` fails a pattern with no file, a declared engine with no project, and a container project of the solution with no `project` line.
- **CI.**  After 0-6, `build.yml` has the matrix `test-database` with a row per engine, and `nightly.yml` a written-out job per engine; each workflow starts seven jobs, and `CiTestProjectsTests.StartingJobs_OfEachWorkflow_AreAtMostTen` holds each to ten.  0-6 gives each job of `build.yml` a timeout that guards against a hang, expected to be 25 minutes for the database jobs, and each step that pulls images one of its own, with `continue-on-error`.  `TestProjects_Solution_AreTheElevenTestProjects` counts eleven.
- **The switch.**  1-1a adds `SqlSourceUnreleasedEngines` and `DarkEngines`; no project sets the property, and `SupportedVersionsTests` does not read `DarkEngines`.  `TypeKeys.TryNormalizeEach` reads a settings file's `typeOverrides` by every engine's rules, and `tests/DatabaseTests/Postgres/sqlsource.json` has one.

## Design

### The projects

`MySql/` holds `MySql.csproj`, its lock file, `MySqlDatabases.cs`, `UsesMySql.cs`, `FamilyAliases.cs`, `RunningProjectTests.cs` and `README.md`; `MariaDb/` the same under its name.  Both are in `SqlSource.slnx`.

- **`.csproj`**, shaped as `Postgres.csproj`: its two imports and five project references; `net10.0`, `Exe`; the packages `GitHubActionsTestLogger`, `Microsoft.CodeAnalysis.CSharp` with the tool's `VersionOverride`, `Microsoft.Testing.Extensions.CodeCoverage`, `MySqlConnector`, `Shouldly` and `xunit.v3`; the link below.  No `sqlsource.json`, `.sqlfluff` or fixture project.  The generator is wired now, with no `.sql` file, so that the switch meets the shipped MSBuild files here.
- **`MySqlConnector`** joins `Directory.Packages.props` at the findings' version, with no comment.
- **Grants.**  The five projects above grant `InternalsVisibleTo` to both assemblies, the tool's as the brief asks and the rest so that later units add none.
- **Fixture.**  `MySqlDatabases() : MySqlContainer(MySqlConnectorFactory.Instance, EngineImage.MySql.Image)`, public and sealed, with one database, `fixtures`, and no script.  Its collection is `UsesMySql`, named `mysql`.  MariaDB's are `MariaDbDatabases` and `UsesMariaDb`, named `mariadb`.
- **`Dialect`.**  Each fixture has `internal static SqlDialect Dialect`, `SqlDialect.MySql` or `SqlDialect.MariaDb`, by which 1-4, 1-5a and 1-5b choose the describer and the flavour.  Static, so that a test with no server reads it.
- **`RunningProjectTests`** is each project's own copy, never linked.

### Shared test code

`tests/DatabaseTests/MySqlFamily/` holds `.cs` files and an `AGENTS.md`, and no project.  Each project compiles it with `<Compile Include="../MySqlFamily/**/*.cs" LinkBase="MySqlFamily" />`.

- A linked file is in the namespace `SqlSource.DatabaseTests.MySqlFamily`.  It names its project only through two global aliases that each project's `FamilyAliases.cs` declares: `FamilyDatabases`, the fixture, and `UsesFamily`, the collection.  A file that names `MySqlDatabases` does not compile in `MariaDb`, so the compiler holds the rule.  An abstract class with a subclass in each project was rejected: two more files for every shared class.
- What differs by engine reaches a linked test through `FamilyDatabases`, never a branch on the engine.
- No `.sql`, sidecar or settings file is there (TD-0033); `TestLayoutTests.MySqlFamily_Files_AreSourceAndItsAgentsFileAlone` holds it.
- **The smoke test** is the first linked class, `FamilyDatabasesTests`, in `UsesFamily`.  It opens a `MySqlConnection` and reads `DATABASE()` and `VERSION()`; holds `ImageProblems` empty; holds `MySqlFamilyVersion.Parse` of the connection's `ServerVersion` equal to that of `VERSION()`, which meets the `5.5.5-` prefix on MariaDB's floor; holds the image to the variable or the default; and holds `SkipBelow` to the server's version.

### The dark switch

`tests/DatabaseTests/Directory.Build.props` gains:

```xml
<PropertyGroup Condition="$(MSBuildProjectName.StartsWith('MySql')) or $(MSBuildProjectName.StartsWith('MariaDb'))">
    <SqlSourceUnreleasedEngines>true</SqlSourceUnreleasedEngines>
</PropertyGroup>
```

It is in the folder's file, as the brief asks, and conditioned on the name, so that phase 5's projects get it and no existing project does.  Unconditioned, the PostgreSQL project's `typeOverrides` could reach an arm that 1-1b stubs until a later unit fills it.  The existing projects build as a user's does, with the switch off, so their generated code and sidecars cannot change.

### Scopes

New lines of `tools/test-scopes.txt`, the `engine` and `project` lines with their kind and the rest after SQL Server's block:

```text
engine mysql
engine mariadb
project mysql tests/DatabaseTests/MySql/MySql.csproj
project mariadb tests/DatabaseTests/MariaDb/MariaDb.csproj

mysql,mariadb tests/DatabaseTests/MySqlFamily/*
mysql,mariadb tests/DatabaseTests/TestHarness/MySqlFamilyContainer.cs
mysql,mariadb tests/DatabaseTests/TestHarness/MySqlFamilyVersion.cs

mysql tests/DatabaseTests/MySql/*
mysql tests/DatabaseTests/TestHarness/MySqlContainer.cs

mariadb tests/DatabaseTests/MariaDb/*
mariadb tests/DatabaseTests/TestHarness/MariaDbContainer.cs
```

- A folder wholly the family's or one engine's is one pattern; a file of the harness, which engines share, is a line of its own, as 0-5 rules.
- A pattern with no file fails, so the rest come with their files: `src/SqlSource.Tool/Describing/MySql/*` and the fixtures' folders from 1-4, `Bundles/Renaming/MySql/*` from 4-2, and the generator's `MySql*` files, one line each, from 1-5b, which needs both 1-2 and 1-4.  Until then those files fall to `all`, which skips nothing, so this unit does not wait for 1-2.

### `build.yml`

Two rows of `test-database`, in 0-6's columns:

| `key` | `name` | `projects` | `floor-image` | `floor-variable` |
|----|----|----|----|----|
| `mysql` | Test on MySQL | `MySql` | the registry's `mysql` floor | `SQLSOURCE_TESTS_MYSQL_IMAGE` |
| `mariadb` | Test on MariaDB | `MariaDb` | the registry's `mariadb` floor | `SQLSOURCE_TESTS_MARIADB_IMAGE` |

Neither sets `postgis` or `crashes`.  The matrix's steps do not change, both legs take the database jobs' timeout of 0-6, and `coverage` finds `cobertura-mysql` and `cobertura-mariadb` by its pattern.  **Nine jobs start together.**

Expected, from the audit's build times and the research's start-up times: `mysql` 3 to 4 minutes, `mariadb` 2.5 to 3.5.  The run's wall time stays that of the generator's and SQL Server's legs.

### `nightly.yml`

One job, `test-mariadb`, written out as 0-6 wrote `test-postgres`, with that job's timeout of 30.  Its `env` names `MARIADB_11_4_IMAGE` and `MARIADB_11_8_IMAGE`, the registry's two in-between images.  Steps: `Check out`; `Set up .NET`, keyed on the project's lock file; `Build` (id `build`); `Pull test images`, `tools/pull-test-images.sh mariadb` with both images, with the 3-minute timeout and `continue-on-error` that 0-6 gives a nightly engine job's pull; `Test on MariaDB 11.4` and `Test on MariaDB 11.8`, each needing `build` alone.  About 3 minutes.

MySQL has no in-between image, so no job until 5-10a gives it a nightly project.  **Eight jobs start together** until then.

## Tests

- **New**: `FamilyDatabasesTests`; each project's `RunningProjectTests`; `TestLayoutTests.MySqlFamily_Files_AreSourceAndItsAgentsFileAlone`.
- **`CiTestProjectsTests`**: the count of test projects is thirteen, and the fact is renamed.  `StartingJobs_OfEachWorkflow_AreAtMostTen` asserts no exact count and is not edited; it is checked to pass with 9 in `build.yml` and 8 in `nightly.yml`, which the pull request states.
- **`TestLayoutTests.TestProjects_CompileIncludes_ReachNoFileOfAnotherProject`** expects the two globs beside RoslynFloor's.
- **`TestScopesFileTests.Of_RealPath_IsDecidedAsIntended`** gains a row for each new line.
- **`PinnedImagesTests`** is not edited but for its fixed list of documents, which gains `tests/DatabaseTests/MySql/README.md` and `tests/DatabaseTests/MariaDb/README.md`.  With the two `engine` lines its facts now demand each floor in `build.yml` and MariaDB's two in-between images in `nightly.yml`, and no image of MySQL there.
- **`SupportedVersionsTests`**: the manual's table has no row for the family before launch, and this unit, not 1-1a, makes the test pass over it.  `ListedEngines` loses `AwaitingProjects` of 1-3a and gains `.Where(engine => !DarkEngines.HoldsDialect(engine))`; the family's registry names are its dialects' names.  Three facts go through it: `ServerTested_InTheTable_IsTheTestImagesOfEachEngine`, `LeastServerTested_OfEachDatabase_IsTheMinimumSupported` and the loop of `Reading_OfTheTableAndTheSources_FindsEveryCellAndImage`.  No other test asks the manual about an engine of the registry or a workflow.
- **`SkillDataTests`** (`tests/SqlSource.Repository.Tests/TestReview/`): `Projects_AndExclusions_TogetherHoldEveryProjectUnderTests` fails until `.claude/skills/reviewing-test-quality/projects.txt` gains the plain lines `tests/DatabaseTests/MySql` and `tests/DatabaseTests/MariaDb`, with no mark, after SQL Server's.  `MySqlFamily/` needs no line: the fact looks for project files, and both projects run its tests.  `excluded.txt`, `scopes.txt` and `broad-tests.txt` gain nothing.
- **Unchanged**: every golden file, fixture and sidecar, and every file of the existing projects.
- **Done when.**  Both projects pass locally on both images.  Both legs and the nightly job pass.  `./pre-commit-validation.sh --plan` on `MySqlDatabases.cs` gives `mysql` alone, on `MariaDbDatabases.cs` `mariadb` alone, on `FamilyDatabasesTests.cs` the two.  The pull request gives `dotnet msbuild -getProperty:SqlSourceUnreleasedEngines` for each project of the folder, and the two counts of starting jobs.
- **Times.**  CI's shape is this unit's subject, so, like 0-6 and 3-9 and unlike other units, it holds for a comparison before it merges: 0-6's `ci_times` over the last ten green push runs of `main` and over at least five green runs of the pull request.  It also gives **the fixed costs of each family leg**, from those runs: the build, the pull of its two images, and the container's start on the default and on the floor image.  It projects nothing per test, having only a smoke class to measure; that projection is 1-6's.
- **The local cost.**  The owner decided that a change to shared code starts every engine's container tests locally, and asked for this number before deciding anything further: the wall time of `./pre-commit-validation.sh` on a change to a shared file, on the machine the unit runs on, with the family's two projects and without them, and each new container's start-up time and memory there.  The pull request gives it.

## Documents

- `tests/DatabaseTests/MySql/README.md` and `MariaDb/README.md` (new): the commands for both images, and "The images": the variable, the pin rule, the hotfix the check cannot see, what moving a tag changes.
- `tests/DatabaseTests/README.md`: two rows, the two variables.
- `tests/DatabaseTests/AGENTS.md`, about 700 bytes: the two collections; a test of both engines goes in `MySqlFamily/`; no `.sql` file is shared.  `tests/DatabaseTests/MySqlFamily/AGENTS.md` (new): the namespace and alias rule.
- `tests/AGENTS.md`, about 200 bytes: `MySqlFamily/` as the second exception to compiling another project's file.
- `.github/AGENTS.md`, about 300 bytes: `test-mariadb` among the nightly's engine jobs, and that an engine has one only once it has an in-between image or a nightly project.
- Root `AGENTS.md` rule 5, about 90 bytes: the two READMEs in its last bullet.
- `tests/README.md`: thirteen projects, nine with a server; the graph and its globs.  `CONTRIBUTING.md`: Docker's row, a sentence per project, the floor commands.
- `.claude/skills/reviewing-test-quality/projects.txt`: the two lines.
- `.github/workflows/README.md`, both workflows' head comments, and the comment of the nightly's Windows and macOS `Test` step.  `tools/README.md`: the engines of "Test scopes".
- The outline: the row of 1-3b.  Its "CI" section already says the nightly run starts eight jobs until 5-10a.

## Out of scope

- The harness, the registry and the modules: 1-3a.  `DescriberFixtures`, `MySqlConnector` in the tool, `record-fixtures.sh`: 1-4.  `EndToEnd/`, `sqlsource.json`, `.sqlfluff`, `describe-end-to-end.sh`: 1-6.
- The driver-floor projects: 5-9.  MySQL's nightly job: 5-10a.  The support table: phase 6.
- **`QueryMethodAllocation`.**  The switch's condition names `MySql*` and `MariaDb*`, not that project.  5-10b, which adds the family's namespaces to it, adds its name to the condition.  That is safe there by then: the switch only adds engines, and no arm is a stub after 3-9, so PostgreSQL's and SQL Server's files build as before.

## Left to the plan

The wording of skips, comments and READMEs; whether `FamilyDatabasesTests` is one class or two.

## Risks and checks first

- **Read what merged** of 0-5, 0-6, 0-7a, 1-1a and 1-3a: the matrix's columns, the pull steps' timeout, the nightly jobs' shape, the facts of `PinnedImagesTests` and `SupportedVersionsTests`, and how the property reaches the compiler.
- **A linked file's fixture.**  xunit gives a class its collection's fixture by the parameter's type.  Confirm with the first linked class that the alias resolves it in both projects.
- **The room.**  0-7b measures the `AGENTS.md` files; measure again here, and trim by its method if a file would pass its cap.

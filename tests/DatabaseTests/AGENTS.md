# AGENTS.md - tests/DatabaseTests

[`README.md`](README.md) says what each project of this folder runs and how to run it on another image.

## Names

- **The folder and the project file carry the short name, and the assembly and the root namespace the prefix**: `Postgres/Postgres.csproj` builds `SqlSource.DatabaseTests.Postgres`, and every namespace in it starts with that.  `Directory.Build.props` of this folder sets both from the project file's name; no project file sets them.
- **The `project` lines of `tools/test-scopes.txt` are exactly the test projects of this folder; `TestHarness` and `SqlServer.ClrType`, libraries, and `QueryMethodAllocation`, `Postgres.SyncAsync` and `SqlServer.SyncAsync`, which the script never runs, have none, and `TestScopes` of `tests/SqlSource.Repository` derives the same assembly name from each**, so a new project here gets its `project` line and its folder's scope lines, and a `RunningProjectTests` copied from a sibling, in the same change, and an engine's first project its `engine` line too ([why](../README.md#reading-the-repository)).
- **A file that `tools/test-scopes.txt` scopes to one engine holds that engine's code alone**, as the tool's engine folders do: a change to it runs no other engine's container tests.

## Containers

- **A test that needs the server is in the project's collection** (`UsesPostgres`, `UsesSqlServer`, `UsesMySql`, `UsesMariaDb` or `UsesApp`, `MeasuresPostgres` or `MeasuresSqlServer` in `QueryMethodAllocation`, and `UsesPostgis` in `Postgres.SyncAsync`, whose one container has PostGIS), whose fixture is the project's public sealed subclass of the harness's `PostgresContainer`, `SqlServerContainer`, `MySqlContainer` or `MariaDbContainer`, started once for the run through `EngineImage`; the project gives it its driver's `DbProviderFactory`, its image and its databases with their scripts, and the harness brings no driver.
- **A test of both MySQL and MariaDB goes in `MySqlFamily/`, which `MySql` and `MariaDb` both compile, never in a copy in each project**; a test of one engine alone goes in its project.  No `.sql` file is shared that way: each project lists its own queries ([TD-0033](../../docs/tech-debt/TD-0033-sql-file-that-two-projects-list-has-one-sidecar.md)).
- **A test that needs PostGIS is in the project's PostGIS collection** (`UsesPostgis`, or `UsesGis` in `Postgres.Npgsql8`), whose fixture subclasses the harness's `PostgisContainer`, so that no other test waits for its image ([the image](Postgres/README.md#the-postgis-image)).
- **The allocation tests of the generated methods are in `QueryMethodAllocation`, which only the nightly runs** ([why](QueryMethodAllocation/README.md)).
- **The comparisons of each synchronous method with its asynchronous twin are in `Postgres.SyncAsync` and `SqlServer.SyncAsync`, which only the nightly runs** ([why](Postgres.SyncAsync/README.md#running)).
- **A SQL Server script is applied through `EndToEndFiles` of the harness with `EndToEndEngine.SqlServer`**, whose `SqlServerBatches` splits it at the lines that hold `GO` alone, never through `sqlcmd`, whose `QUOTED_IDENTIFIER` is off.
- **`pre-commit-validation.sh` runs the default image alone, and CI the floor image too**, so run a change whose answer depends on the version on the floor image to find its failure before CI does ([the commands](README.md#running)).

## Queries

- **Format a query with `./format.sh sql`, or `tools/sqlfluff.sh -- fix <path>`, before `tools/describe-end-to-end.sh` describes it**, since formatting changes its hash and makes a sidecar described before it stale.
- **SQL that a test exists for keeps its form**: a sqlfluff finding on it gets `-- noqa: <rule>` with the reason on the line above, or the rule goes in `exclude_rules` of the root `.sqlfluff` when test SQL breaks it widely.  A project that edits a query by its text is in `.sqlfluffignore`.
- **Moving or renaming a `.sql` file here changes the links of `Postgres.Npgsql8`, `SqlServer.SqlClient61` and `QueryMethodAllocation` that name it**, in the same change.

## References

- **`Postgres.Npgsql8` and `SqlServer.SqlClient61` reference `src/SqlSource`, `tests/SqlSource.Repository` and `TestHarness` alone**, since they pin the oldest supported driver: a reference to the tool, to `tests/SqlSource.Tool.Testing` or to the engine's describer project is a package downgrade.
- **`TestHarness` references `src/SqlSource`, `tests/SqlSource.Repository` and `tests/SqlSource.Testing` alone**, with no driver, no Dapper and nothing of the tool, so every project here but `SqlServer.ClrType`, the driver-floor ones included, references it; a helper that needs a driver stays in the project.
- **`SqlServer.ClrType` references nothing of the repository, and only `SqlServer` references it**, both its net10.0 build and its net48 build, which `SqlServer.csproj` embeds as `ServerClrType.dll`, since SQL Server loads only .NET Framework's assemblies.
- **`Postgres.SyncAsync` and `SqlServer.SyncAsync` reference `src/SqlSource`, `TestHarness` and their engine's current driver**, and nothing of the tool.

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.

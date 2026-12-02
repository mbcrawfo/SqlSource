# AGENTS.md - tests/DatabaseTests

[`README.md`](README.md) says what each project of this folder runs and how to run it on another image.

## Names

- **The folder and the project file carry the short name, and the assembly and the root namespace the prefix**: `Postgres/Postgres.csproj` builds `SqlSource.DatabaseTests.Postgres`, and every namespace in it starts with that.  `Directory.Build.props` of this folder sets both from the project file's name; no project file sets them.
- **The `project` lines of `tools/test-scopes.txt` are exactly the test projects of this folder; `TestHarness` and `SqlServer.ClrType`, libraries, and `QueryMethodAllocation`, `Postgres.SyncAsync` and `SqlServer.SyncAsync`, which the script never runs, have none, and `TestScopes` of `tests/SqlSource.Repository` derives the same assembly name from each**, so a new project here gets its `project` line and its folder's scope lines, and a `RunningProjectTests` copied from a sibling, in the same change ([why](../README.md#reading-the-repository)).

## Containers

- **A test that needs the server is in the project's collection** (`UsesPostgres`, `UsesSqlServer` or `UsesApp`, and `MeasuresPostgres` or `MeasuresSqlServer` in `QueryMethodAllocation`), whose fixture is the project's public sealed subclass of the harness's `PostgresContainer` or `SqlServerContainer`, started once for the run through `EngineImage`; the project gives it its driver's `DbProviderFactory`, its image and its databases with their scripts, and the harness brings no driver.
- **A test that needs PostGIS is in the project's PostGIS collection** (`UsesPostgis`, or `UsesGis` in `Postgres.Npgsql8`), whose fixture subclasses the harness's `PostgisContainer`, so that no other test waits for its image; it builds `TestHarness/Postgis/Dockerfile` on the postgres image the fixture names, the run's or the default as the project's other container, when no image of its name exists, and keeps it ([the image](Postgres/README.md#the-postgis-image)).
- **The PostGIS image is built from the pinned postgres image with PostGIS at `PostgisContainer.Package`, never from a `postgis/postgis` tag**, which names no minor (root `AGENTS.md` rule 5).
- **The allocation tests of the generated methods are in `QueryMethodAllocation` and run only in the nightly's `allocation-postgres` and `allocation-sqlserver` jobs**, never in `dotnet test --solution`, `pre-commit-validation.sh` or `build.yml`: its `.csproj` is a test project only under `RunQueryMethodAllocation=true` ([why](QueryMethodAllocation/README.md)).
- **The comparisons of each synchronous method with its asynchronous twin are in `Postgres.SyncAsync` and `SqlServer.SyncAsync` and run only in the nightly's `sync-async-postgres` and `sync-async-sqlserver` jobs**, never in `dotnet test --solution`, `pre-commit-validation.sh` or `build.yml`: each `.csproj` is a test project only under `RunSyncAsync=true` ([why](Postgres.SyncAsync/README.md#running)).

## Queries

- **Format a query with `./format.sh sql`, or `tools/sqlfluff.sh -- fix <path>`, before `tools/describe-end-to-end.sh` describes it**, since formatting changes its hash and makes a sidecar described before it stale.
- **SQL that a test exists for keeps its form**: a sqlfluff finding on it gets `-- noqa: <rule>` with the reason on the line above, or the rule goes in `exclude_rules` of the root `.sqlfluff` when test SQL breaks it widely.  A project that edits a query by its text is in `.sqlfluffignore`.
- **Moving or renaming a `.sql` file writes the templater's corpus again**, which holds a case at each `.sql` file's path: run `TemplatingCorpusTests` of `tests/SqlSource.Tests` with `SQLSOURCE_UPDATE_TEMPLATER_CORPUS=1`, and change the links of `Postgres.Npgsql8`, `SqlServer.SqlClient61` and `QueryMethodAllocation` that name the file, in the same change ([the corpus](../README.md#the-templaters-corpus)).

## References

- **`Postgres.Npgsql8` and `SqlServer.SqlClient61` reference `src/SqlSource`, `tests/SqlSource.Repository` and `TestHarness` alone**, since they pin the oldest supported driver: a reference to the tool, to `tests/SqlSource.Tool.Testing` or to the engine's describer project is a package downgrade.
- **`TestHarness` references `src/SqlSource`, `tests/SqlSource.Repository` and `tests/SqlSource.Testing` alone**, with no driver, no Dapper and nothing of the tool, so every project here but `SqlServer.ClrType`, the driver-floor ones included, references it; a helper that needs a driver stays in the project.
- **`SqlServer.ClrType` references nothing of the repository, and only `SqlServer` references it**, both its net10.0 build and its net48 build, which `SqlServer.csproj` embeds as `ServerClrType.dll`, since SQL Server loads only .NET Framework's assemblies.
- **`Postgres` and `SqlServer` reference `tests/SqlSource.Tool.Testing` too**, for the describer, fixture and realistic-corpus helpers, and are the two projects the tool's fixtures and corpora are recorded through.
- **`QueryMethodAllocation` references `src/SqlSource`, `TestHarness`, the current Npgsql and Microsoft.Data.SqlClient, and NodaTime**, and nothing of the tool, and links its queries from the two describer projects.
- **`Postgres.SyncAsync` and `SqlServer.SyncAsync` reference `src/SqlSource`, `TestHarness` and their engine's current driver**, and nothing of the tool, and copy their engine's end-to-end queries into `obj/Mirror/` ([why](Postgres.SyncAsync/README.md#the-queries)).

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.

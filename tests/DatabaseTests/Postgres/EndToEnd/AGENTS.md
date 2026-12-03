# AGENTS.md - tests/DatabaseTests/Postgres/EndToEnd

`tests/DatabaseTests/Postgres/EndToEnd/` is the end-to-end project ([what it covers](../README.md#the-end-to-end-project)).

## Sidecars

- **Every sidecar of `EndToEnd/Queries/`, `EndToEnd/NodaTime/Queries/`, `EndToEnd/NetTopologySuite/Queries/` and `EndToEnd/Json/Queries/` is written by `tools/describe-end-to-end.sh` alone, never by hand.**
- **`CheckTests` runs `--check` over the real project, never a copy, through `CliRun.Real`**, which reads the test process's environment and runs the real MSBuild, as `ErrorPathTests` does.
- **`CheckTests` is in `UsesPostgis` and gives every database of both containers its connection**, since a check of a database without its connection fails: a database added to either container gets its connection and its count line there.
- **On a server that checks every realistic case, `CheckTests` runs once on the whole, with no `--database` and no file**, since only such a run reports a sidecar beside a file that needs none.

## Queries and tests

- **A query writes its parameters in camelCase, `@accountId`**, so that an input model binds through Dapper.
- **A Dapper test runs the constant of a copy of its query in the same file, `<Query>ForDapper`, marked `-- output: models` and naming the original's models by `-- input-model:` and `-- output-model:` unless they are a table's or hold an array parameter, with `-- member-location: class`**, which puts the constant on the type, since a `methods` query has a method and no constant.  `VariantCopyTests` holds each copy's SQL to its original's.
- **A variant of a query, under another generator parameter, collection type, output or member location, is a copy of it in its file, `<Query><Variant>`, never a second claim of the file**, since a file gives every claim the same settings.
- **A test of a method calls the method, never Dapper in its place**; one that reads asserts the values of at least one row, `NULL`s included.
- **Every test takes its data source from `EndToEndSources`**, and a test that writes runs in a transaction that is rolled back, or, for a method that commits a transaction of its own, writes into a temporary table of its own connection, as `EndToEnd/BatchQueryTests.cs` does.
- **A test of a repository method, which takes no transaction, writes only a column's own value**, as `TouchNote` of `Queries/Repository.sql` does, so that it leaves the seed as it was, or into a temporary table of its own connection.
- **A test that must show that a commit succeeds commits only into a temporary table of its own connection**, as the transaction test of `EndToEnd/StreamingQueryTests.cs` does, since a rollback cannot show that the transaction was not aborted.
- **`EndToEnd/ErrorPaths/` is a fixture project that the test project never compiles or describes**: the `.csproj` removes it from `Compile`, `AdditionalFiles` and `None` and copies it to the output as `Fixtures/Projects/ErrorPaths/`.
- **A change to `EndToEnd/ListQueryTests.cs`, `EndToEnd/SeedRows.cs`, the break in a transaction of `EndToEnd/StreamingQueryTests.cs`, the array tests of `EndToEnd/AllTypesQueryTests.cs` or `UpdatedInThisTransaction` of `EndToEnd/SynchronousMethodTests.cs` changes its copy in `tests/DatabaseTests/Postgres.Npgsql8` too**, which runs it on Npgsql 8.
- **A query added here that has a pair under `method-type=both`, neither a stream nor a `<Query>Sync` copy, gets its scenarios in `tests/DatabaseTests/Postgres.SyncAsync` in the same change**, or that project's coverage test fails at night.
- **`RowBufferQueryTests` is the eight generated methods and their twins handed to `RowBufferReads`** of `tests/DatabaseTests/TestHarness`, which holds the body, so a check of what every collection type returns goes there.

## NodaTime

- **NodaTime is on in `EndToEnd/NodaTime/` alone**: the project's `sqlsource.json` turns it off, so that the other queries, the realistic corpus and the Dapper tests keep the base map's types.  A query that needs NodaTime's types goes in that folder, and its methods run on `EndToEndSources.AppWithNodaTime`.
- **A column of `noda_values` changes `EndToEnd/app/schema.sql`, `NodaTime/Queries/NodaTime.sql` and the rows of `NodaTime/NodaTimeQueryTests.cs` and of its copy in `tests/DatabaseTests/Postgres.Npgsql8` together.**

## NetTopologySuite

- **NetTopologySuite is on in `EndToEnd/NetTopologySuite/` alone, whose `sqlsource.json` also names the database `gis`**: the project's `sqlsource.json` turns it off, since the project gets `Npgsql.NetTopologySuite` through the tool.  Its methods run on `EndToEndSources.GisWithNetTopologySuite`, in the collection `UsesPostgis`.
- **A column of `spatial_values` changes `EndToEnd/gis/schema.sql`, `EndToEnd/gis/seed.sql`, `NetTopologySuite/Queries/NetTopologySuite.sql` and the rows of `NetTopologySuite/NetTopologySuiteQueryTests.cs` and of its copy in `tests/DatabaseTests/Postgres.Npgsql8` together.**
- **A subtype such as `Point` is given by a query's `-- type-override:` of `public.geometry`**, never the file header's, since every column of `geometry` has that one key, whatever its modifier.

## JSON

- **System.Text.Json is on in `EndToEnd/Json/` alone**, by its `sqlsource.json`, since the library's default is off: a query that needs its types or a class in a JSON column goes in that folder, and its methods run on `EndToEndSources.App`, which calls no `EnableDynamicJson()`.
- **A column of `json_values` changes `EndToEnd/app/schema.sql`, `Json/Queries/Json.sql` and `Json/JsonQueryTests.cs`, and its copy in `tests/DatabaseTests/Postgres.Npgsql8`, together**; a class of `Json/Types/` changes that project's copy too.

## `all_types` and the Dapper guide

- **A column of `all_types` changes `EndToEnd/app/schema.sql`, `EndToEnd/app/seed.sql` and `tests/DatabaseTests/TestHarness/EndToEnd/AllTypesRows.cs` together**, with its parameter, declared `null`, in `InsertEveryType`, and its parameter in `InsertAllTypes` or its row in `WriteSideLeftOut` of `EndToEnd/AllTypesQueryTests.cs`.
- **A type added to the map adds its key to `MapWritten` or `MapLeftOut` of `EndToEnd/ModelShapeTests.cs`.**
- **A change to `WriteSideLeftOut` changes the list of parameters Dapper cannot send in `site/guides/dapper.md#dapper-with-postgresql`.**
- **`EndToEnd/DapperRecipeTests.cs` writes each of its columns by the guide's remedy and proves the rest of that section**, and `EndToEnd/Types/TypedParameter.cs` and `EndToEnd/Types/EmailHandler.cs` are the same code as its samples, in this repository's layout: a change to one changes the other.

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.

# AGENTS.md - tests/DatabaseTests/Postgres

## The container

- **The container runs on `EngineImage.Postgres.Image` of `tests/DatabaseTests/TestHarness`, the one place a test takes the image from**: the image that `DefaultImages.Postgres` names, unless the variable `EngineImage.Postgres.Variable` names another.  Another tag in `tests/` is a sample that no test reads as the default ([the image](README.md#the-image)).
- **A container starts through `EngineImage.Postgres.StartAsync`, never through the container's own `StartAsync`**, since it disposes a container whose start threw, which xunit does not.  The harness starts every container so.

## Versions

- **A test whose answer depends on the version branches on `PostgresDatabases.Major`, or skips by `SkipBelow` or `SkipUnlessRecordedMajor` of the container**, which call the gates of `EngineImage`.  A realistic case skips by `SkipUnlessRunsOn` and `SkipIfRefused` of `RealisticCase`, in `tests/SqlSource.Tool.Testing/Realistic/`.

## Statements and objects

- **A test runs one statement of its own on the database `fixtures` through `PostgresDatabases.ExecuteAsync` or `ScalarAsync`.**  One that holds a transaction, runs several commands on one source, reads rows, binds a parameter or uses another connection keeps its own data source.
- **An object that a test leaves on the server has its text in `Describer/ScratchSchema.cs`, made by SQL that can run again**; one that changes what other tests see is dropped by its test in a `finally`.

## Sessions and requests

- **The three tests of `ErrorPathTests`, the four of `OnlineBuildTests` and the one of `ToolProcessTests` are the bodies of `ErrorPaths`, `OnlineBuilds` and `ToolProcess` in `tests/SqlSource.Tool.Testing`, and the two of `DiagnoseCommandTests` are those of `DiagnoseCommands`**, called with the engine's own statements, connection and describers.

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.

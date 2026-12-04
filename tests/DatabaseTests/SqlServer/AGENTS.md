# AGENTS.md - tests/DatabaseTests/SqlServer

## The container

- **A test that needs no server is not in the collection `UsesSqlServer`** ([such as](README.md#running)).
- **The container runs on `EngineImage.SqlServer.Image` of `tests/DatabaseTests/TestHarness`, the one place a test takes the image from**: the image that `DefaultImages.SqlServer` names, unless the variable `EngineImage.SqlServer.Variable` names another.  Another tag in `tests/` is a sample that no test reads as the default ([the images](README.md#the-images)).
- **A container starts through `EngineImage.SqlServer.StartAsync` of the harness, never through the container's own `StartAsync`.**  It goes through `SqlServerStart`, which starts a new one, once, after the crash of TD-0072, and the harness starts every container so.

## Versions

- **A test whose answer depends on the version branches on `SqlServerDatabases.Major` or skips by `SkipBelow` or `SkipUnlessRecordedMajor` of the container**, which call the gates of `EngineImage`.  A realistic case skips by `SkipUnlessRunsOn` and `SkipIfRefused` of `RealisticCase`.

## Waits

- **A test holds a command on a row lock or an application lock, never on a `WAITFOR`**, which SQL Server ends early when it runs short of threads, as `RunTimeArgumentTests` and `SessionTests` do.

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.

# AGENTS.md - tests/DatabaseTests/Postgres/Describer

- **A describer test of PostGIS's types is in `UsesPostgis`.**
- **A test opens, describes and captures through `Sessions.cs`**, which opens through `Describers.OpenAsync` of `tests/SqlSource.Tool.Testing`, and builds its requests with `DescribeRequests` of the same library.
- **Two kinds of test are exceptions**: the tests of the live calls below a session (the nine classes of `Calls/`, `ModifierCallTests`, `ExplainTests`, `RelationsCallTests`, `OverloadsCallTests`, `CastsCallTests`, `TriggersCallTests`, `HiddenTypesCallTests`, `ShadowingOperatorsCallTests` and `CatalogOrderCallTests`, and the calls `TransactionTests` makes below a session), and `FixtureCasesTests`, which describes through `FixtureCaseRuns.ShouldDescribeOrRecordAsync` of `tests/SqlSource.Tool.Testing/Fixtures/` ([what it does](../README.md#the-describers-fixtures)).

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.

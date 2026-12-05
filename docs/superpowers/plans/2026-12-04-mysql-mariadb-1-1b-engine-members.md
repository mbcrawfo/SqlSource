# 1-1b - The two engine members Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `DatabaseEngine.MySql` and `DatabaseEngine.MariaDb` exist, every switch over the engine names them, and the dark switch holds them: off is today's for every file, a hand-written sidecar included.

**Architecture:** The members go last in each enum.  Each switch gets one of three kinds of arm: data, inert (runs for every engine, answers "none") or a throw of `UnreleasedEngines.FilledBy("<unit>")`.  The describer revision takes a `bool unreleased`, which every caller derives from the file's gate, so an entry named `mysql` is unknown unless it is asked for a file of the engine with the switch on.

**Tech Stack:** C# (`netstandard2.0` generator, .NET tool), xUnit, Shouldly.

**Spec:** `docs/superpowers/specs/2026-12-03-mysql-mariadb-1-1b-engine-members-design.md`; epic outline `docs/superpowers/specs/2026-12-03-mysql-mariadb-epic-design.md`.

## Global Constraints

- No parameter of the switch (`UnreleasedEngines` or the `bool unreleased`) has a default.
- No arm reads the switch; only gates do.  Code past a gate reads `ParsedSqlFile.Engine` or `SqlDescribableDialects.GateOf`.
- No file changes under `tests/SqlSource.Tests/Generator/Golden/` (`unreleased-off/` included), `tests/SqlSource.Tool.Tests/Fixtures/`, the templater's corpus, or any sidecar.
- `Snapshot/` names nothing of `Parsing/`: the revision takes a `bool`.
- The schema's `engine` list gains `mysql` and `mariadb` with its descriptions unchanged.
- Nothing under `site/`, `examples/` or the two packed readmes.

## Where the code differs from the spec

- `TypeDiagnostics` has one engine switch reached from `Diagnose`, the `NeedsDriver` arm; the spec's "`Diagnose`, `NeedsDriver`" is that one switch.
- `FileOutcomes.Decide` also reads a `Ready` file's sidecar (its `read` delegate); it takes the switch as `RunDecisions` does, from `GateOf` of the file's dialect.
- `SidecarOnDisk` keeps the switch as a positional member, `Unreleased`, read by `NewerEntry`.
- null-reads has not merged: the family's arm is `RowReaderWriter.NullValueTypeOf`'s (null).
- `Sidecar_EntryHashedWithoutTheFilesDialectOptions_IsStale` does not exist on `main` (0-4a named no generator test); this unit adds it under that name.

## Review Focus

1. A `postgres` or `mssql` file whose sidecar holds an entry named `mysql` or `mariadb` at any revision, with the switch off and on: no `SQLSRC240`, no `SQLSRC221`, never current.
2. A `mysql` file with the switch off: every output as today (`unreleased-off` goldens unchanged; `SQLSRC209`).
3. A build with no `.sql` file of the family: the inert arms of `PerEngine.Of` and the loops over `DatabaseEngines.All` never throw (every existing generator test runs them).
4. A settings file with a `columnTypes` key: the family's arm reads no key, so every key reads as today.
5. A repository whose connection names a `MySqlConnector.` type: no driver (namespace null), as today.

---

### Task 1: The members and every arm (product)

**Files:** the enums `Settings/DatabaseEngine.cs`, `Generation/Methods/MethodEngines.cs`, `Snapshot/SidecarValues.cs`, `Snapshot/SidecarEngine.cs`, `Snapshot/SidecarEngines.cs`, `Snapshot/DescriberRevisions.cs`, `Generation/Converters/ConverterTargets.cs`, `Parsing/UnreleasedEngines.cs`, `Parsing/SqlDescribableDialects.cs`; every switch IDE0072/IDE0010 lists; create `Generation/Types/Drivers/UnreferencedDriverProbe.cs`; `schemas/sidecar-v1.schema.json`.

**Interfaces (produces):**
- `DatabaseEngine { PostgreSql, SqlServer, MySql, MariaDb }`; `MethodEngines.MySql = 4`, `MariaDb = 8`; `SidecarValues.Engine.MySql = "mysql"`, `MariaDb = "mariadb"`; `SidecarEngine.MySql`, `MariaDb`; `DescriberRevisions.MySql = 1`, `MariaDb = 1`; `ConverterTargets.MySqlConnector = 8`.
- `UnreleasedEngines.FilledBy(string unit) : NotSupportedException`, message `"An unreleased engine has no answer here until unit <unit> fills this arm."`
- `DescriberRevisions.Of(string engine, bool unreleased) : int?`; `SidecarEntry.IsCurrentFor(string hash, string database, bool unreleased)`; `SidecarOnDisk.Read(string sqlPath, bool unreleased)`; `SidecarFileChecks.Read(SidecarFile, DatabaseEngine?, Builder)`; `FileOutcomes.Decide(..., Func<string, bool, SidecarOnDisk> read)`.
- `TrackingNames.UsesMySqlEntries`, `UsesMariaDbEntries`; `TypeKeys.ReadsNoKey(out string)`; `UnreferencedDriverProbe.Instance`.

- [ ] Add the members; build `src/SqlSource.Tool`; give each listed switch its arm by the spec's table (kinds: data, inert, throws with the unit).
- [ ] Add `mysql`, `mariadb` to the schema's `engine` enum.
- [ ] Build: `dotnet build src/SqlSource.Tool/SqlSource.Tool.csproj` → 0 errors.

### Task 2: Existing tests compile and hold today's answers

**Files:** `tests/SqlSource.Testing/Snapshot/TestSidecars.cs` (passes `unreleased: true`), `tests/SqlSource.Tests/Snapshot/{DescriberRevisionsTests,SidecarEntryTests}.cs`, `tests/SqlSource.Tests/Generation/Sidecars/SidecarFileChecksTests.cs`, `tests/SqlSource.Tool.Tests/Describing/{DescriberRevisionGuardTests,EntryBuilderTests,FileOutcomesTests,SidecarOnDiskTests}.cs`.

- [ ] Pass `false` where a test holds today's answer; 0-4b's theory of the constants passes `true`; `DescriberRevisionGuardTests.Engines` stays `All(off)`.
- [ ] Run `SqlSource.Tests` and `SqlSource.Tool.Tests`; list failures.
- [ ] Split each 0-3 theory over every engine whose family arm throws (`RefusesIsolation`, `ExecutionCapabilityRules.Of`, and any like them): released engines keep it; a new theory over `MySql`, `MariaDb` holds `NotSupportedException` naming the unit.
- [ ] Narrow 1-1a's on-equals-off test to PostgreSQL and SQL Server files; change its `SampleSql.Build` `mysql` case to the `NULL` text.

### Task 3: New tests

- [ ] `SqlDescribableDialectsTests`: `All(on)` is `postgres, mssql, mysql, mariadb`; every member for every dialect under both values; 0-2's round trip for four engines on, two off.
- [ ] `UnreleasedEnginesTests`: `Holds` true for the two; `FilledBy("1-2")` message names `1-2`.
- [ ] `DescriberRevisionsTests`: `Of("mysql", false)` and `Of("mariadb", false)` null; with `true`, 1.  `SidecarEntryTests`: an entry named `mysql` at revision 1 is current only with `true`.
- [ ] Generator (`SidecarTests`): no `SQLSRC240` for a `postgres` file's entry named `mysql` at revision 0, off and on; with the property, a `mysql` file at `models` gets `SQLSRC241`, its `int4` marker is a parse error, and its own entry at revision 0 warns `SQLSRC240`; `Sidecar_EntryHashedWithoutTheFilesDialectOptions_IsStale` (`mysql,ansi-quotes`: options-hashed entry usable, bare-hashed `SQLSRC244`).
- [ ] Tool: `RunPlanner` gives `Ready` for a `mysql` file under a manifest with the line; one `GeneratorParityTests` case on; `EntryBuilder.Build` for `mysql` gives revision 1; `SidecarOnDisk` with `false` gives no newer entry for `mysql` at revision 2.
- [ ] One row per data and inert arm in its type's tests; one test per throwing arm naming its unit.
- [ ] `DarkEngines`' dialects equal the canonical names of the engines `Holds` (in `tests/SqlSource.Tests`).

### Task 4: Documents

- [ ] `docs/architecture/generator.md` "Adding a database engine": the three kinds of arm and the switch.
- [ ] `docs/architecture/sidecar-format.md`: whose file a revision is asked for.
- [ ] Outline: "Stubbed arms" table, 1-1b's row `done`.  `AGENTS.md` files that name changed members.
- [ ] `./format.sh`, then `./pre-commit-validation.sh`; commit.

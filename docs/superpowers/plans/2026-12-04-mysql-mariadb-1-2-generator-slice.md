# 1-2 Generator slice Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** With the dark switch on, the generator reads a `mysql` or `mariadb` sidecar entry as a `MySqlType` and emits a query method for a statement of integer and string columns and parameters; every PostgreSQL, SQL Server and `unreleased-off` golden file stays byte for byte the same.

**Architecture:** One sidecar record (`MySqlType`), one map (`MySqlTypeMap`), one probe (`MySqlConnectorProbe`), one binder (`MySqlParameterBinder`) and one capability row serve both engines.  The probe pair becomes `ReferencedDrivers`, so a fifth driver adds a member and an arm.  The sidecar reader takes the switch as a required `bool unreleased`.

**Tech Stack:** C# (`netstandard2.0` generator, Roslyn incremental), xUnit v3 + Shouldly, JSON Schema, MySqlConnector 3.0.0 read as metadata.

**Spec:** `docs/superpowers/specs/2026-12-03-mysql-mariadb-1-2-generator-slice-design.md`; outline `docs/superpowers/specs/2026-12-03-mysql-mariadb-epic-design.md` ("The dark switch", "Stubbed arms").

## Where the merged code differs from the spec

- `SidecarTypeReader.Read` already gives the family an `OtherEngineType` (1-1b); this plan makes the family's arm read `ReadMySql` when `unreleased` and `ReadOther` otherwise.
- `RowReaderWriter.NullValuesOf` (null-reads' shape, not the spec's `NullValueTypeOf`) gives the family `NullValues.DbNull` provisionally; the outline asks 1-2 to measure `GetFieldValue<object>` of a `NULL` and set it (Task 1).  The spec does not name it; the outline's provisional paragraph does.
- `TypeDiagnostics.Diagnose` takes `NpgsqlColumn column, string sqlClientVersion`: it becomes `ReferencedDrivers drivers` (the spec's "`Diagnose`'s `column` and `sqlClientVersion`").
- The scope lines of `tools/test-scopes.txt` for the new generator files are 1-5b's (spec and brief), though the manager's shared-changes note gives them to 1-2.  Nothing is added there.

## Global Constraints

- No switch parameter has a default: `SidecarReader.Read(string text, bool unreleased)`, `SidecarTypeReader.Read(..., bool unreleased)`.
- Unchanged: every file of `tests/SqlSource.Tests/Generator/Golden/postgres/`, `Golden/sqlserver/`, `Golden/unreleased-off/`; every recorded fixture and sidecar.  A diff in one is a defect.
- `true` for `unreleased` changes nothing for a `postgres` or `mssql` entry.
- The binder and generated code name no type of `MySqlConnector`; binding is by value (`AppendByValue`).
- A choice between sidecar records switches on `SidecarType.Shape`; between engines on a `switch`, never `==` (`EngineComparisonTests`).
- `schemas/` is live at merge: `$defs/mysqlType`'s descriptions name no release and no plan; descriptions outside it do not change.
- Nothing under `site/`, `examples/`, `README.md` or `src/SqlSource.Tool/README.md`.
- `tests/SqlSource.Testing/Generator/` stays within Roslyn 4.14.0 (RoslynFloor compiles it).
- Commits: conventional prefix, ending `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.  Run `./format.sh` before committing.

## Review Focus

1. A hand-written `mysql` entry in a project with the switch off (type of `name` alone) reads as an `OtherEngineType` with no error — Task 2 (`Read_MySqlEntryUnreleasedOff_ReadsTypeAsNameAlone`) and the `unreleased-off` goldens.
2. A `mysql` entry in a `mariadb` file (or the reverse) is typed by the file's engine, never the entry's — Task 6 (`Type_MariaDbFileWithMySqlEntry_MapsWithTheFilesEngine`); the sidecar checker refuses a wrong-engine entry before the typer, which the test confirms.
3. `char` of length 36 with an override of `char` — the override wins for both lengths — Task 4.
4. An unsigned type with no row (`decimal unsigned`) or an unknown `dataType` is `SQLSRC246`/`Unreadable`, never an exception — Tasks 4 and 6.
5. A project without MySqlConnector that has a `mysql` method query gets `SQLSRC273` naming `MySqlConnector`, and its other engines' methods are unaffected — Task 5.

---

### Task 1: Measure MySqlConnector's `GetFieldValue<object>` of a `NULL`

**Files:**
- Modify: `docs/superpowers/specs/2026-12-03-mysql-mariadb/verified-findings.md` (a new section in part 3, "Reading a NULL as object")
- Probe program: scratch only, not committed (state the program in the findings as the other sections do).

- [ ] **Step 1:** On `mysql:9.7.4.1`, `mysql:8.4.13.1`, `mariadb:12.3.4` and `mariadb:10.11.20`, with MySqlConnector 3.0.0 and 2.5.0, unprepared and prepared: `SELECT CAST(NULL AS SIGNED) AS i, CAST(NULL AS CHAR) AS s`; record `IsDBNull`, `GetValue`, `GetFieldValue<object>` (value and type, or the exception), for each column.
- [ ] **Step 2:** Write the section: method, raw table, verdict ("`GetFieldValue<object>` of NULL gives `DBNull.Value`", or what was measured).  The verdict decides `RowReaderWriter.NullValuesOf`'s family arm in Task 6.
- [ ] **Step 3:** Commit `docs: measure MySqlConnector's read of a NULL as object`.

### Task 2: `MySqlType`, its keys, reader, writer and comparer

**Files:**
- Create: `src/SqlSource/Snapshot/MySqlType.cs`
- Modify: `Snapshot/SidecarTypeShape.cs` (member `MySql`), `Snapshot/SidecarKeys.cs` (`DataType = "dataType"`, `Unsigned = "unsigned"`, `FractionalSeconds = "fractionalSeconds"`), `Snapshot/SidecarType.cs` (doc names the record), `Snapshot/Reading/SidecarTypeReader.cs`, `Snapshot/Reading/SidecarReader.cs`, `Snapshot/SidecarWriter.cs`, `Snapshot/SidecarComparer.cs`
- Modify (callers): `Generation/Sidecars/SidecarInput.cs`, `SqlSourceGenerator.cs` (sidecar read step), `Generation/Sidecars/SidecarFileReader.cs`; tool: `Describing/SidecarOnDisk.cs`, `Bundles/BundleReplay.cs`, `Bundles/Renaming/EntryRenamer.cs` (twice); test support: `tests/SqlSource.Tool.Testing/Fixtures/FixtureFingerprint.cs`, `SidecarFiles.cs`, `Realistic/RealisticModels.cs`, `tests/DatabaseTests/TestHarness/EndToEnd/CommittedEntries.cs`, `tests/DatabaseTests/Postgres/EndToEnd/ModelShapeTests.cs`, the renaming tests; every test caller listed by `grep -rn "SidecarReader.Read(" tests`.
- Modify: `src/SqlSource/Generation/Types/QueryTyper.cs` — temporary arms only, so the build passes: `SidecarTypeShape.MySql` reads as `OtherEngine` does (`NoCSharpType`), replaced in Task 5.
- Test: `tests/SqlSource.Tests/Snapshot/Reading/SidecarReaderTests.cs`, `SidecarWriterTests.cs`, `SidecarComparerTests.cs`, `SidecarTypeShapeTests.cs`, `tests/SqlSource.Testing/Snapshot/TestSidecars.cs`, the faker (`SidecarFaker`), `SidecarRoundTripTests.cs`, `tests/SqlSource.Tool.Tests/.../FixtureFingerprint` tests.

**Interfaces:**
- Produces:
  ```csharp
  internal sealed record MySqlType(string Name, string DataType, bool Unsigned, int? Length, int? Precision,
      int? Scale, int? FractionalSeconds, EquatableArray<string>? Labels) : SidecarType(Name)
  { internal override SidecarTypeShape Shape => SidecarTypeShape.MySql; }
  SidecarReader.Read(string text, bool unreleased)                       // no default
  SidecarTypeReader.Read(SidecarCursor, string engine, bool orNull, bool isParameter, bool unreleased)
  SidecarInput(AdditionalText File, string SqlPath, UnreleasedEngines Unreleased);
  SidecarInput.Create(AdditionalText file, EquatableArray<string> claimedPaths, UnreleasedEngines unreleased)
  TestSidecars.MySql(string name = "int", string? dataType = null, bool unsigned = false, int? length = null,
      int? precision = null, int? scale = null, int? fractionalSeconds = null, string[]? labels = null) // dataType defaults to name up to its first '(' or ' '
  ```
- Callers pass (spec's table): `SidecarFileReader` → `input.Unreleased.On`; `SidecarOnDisk.Read` → its `unreleased`; `BundleReplay.ExpectedOf`, `EntryRenamer` → `SqlDescribableDialects.GateOf(dialect).On` of the bundle's dialect; test support reading a tool-written sidecar → `true`; reader/writer/schema/round-trip tests, `SidecarHarnessTests`, `SidecarFileReaderTests` → `false` for today's cases, `true` for the family's.

- [ ] **Step 1: Failing tests.** In `SidecarReaderTests`, for engines `mysql` and `mariadb` (theory over both):
  - `Read_MySqlType_ReadsEveryKey`: `{"name":"varchar(100)","dataType":"varchar","unsigned":false,"length":100}` → `new MySqlType("varchar(100)","varchar",false,100,null,null,null,null)`; an `enum('a','b')` with `labels` → `Labels` `["a","b"]`; `decimal(10,2)` with `precision` 10, `scale` 2; `datetime(3)` with `fractionalSeconds` 3.
  - `Read_MySqlTypeMissingRequiredKey_IsMissingKey`: each of `name`, `dataType`, `unsigned` absent, and given as `null`, → `SidecarErrorKind.MissingKey` naming it.
  - `Read_MySqlTypeUnknownKey_IsSkipped`.
  - `Read_MySqlBindName_OnParameterAlone`: `bindName` read on a parameter's type; on a column's type it is an unknown key, skipped.
  - `Read_MySqlEntryUnreleasedOff_ReadsTypeAsNameAlone`: `unreleased: false`, a type `{"name":"int"}` → `OtherEngineType("int")`, no error.
  - `Read_PostgresAndSqlServerEntries_SameUnderEitherSwitch`: the two `Examples/` files read equal with `true` and `false`.
  - Replace the 1-1b test at line ~1016 ("Until unit 1-2 …") with these.
  - `SidecarWriterTests`: order `name, bindName, dataType, unsigned, length, precision, scale, fractionalSeconds, labels`; optional keys absent when null; `fractionalSeconds` written only when above 0.
  - `SidecarComparerTests`: one case per key of the table, each giving its path (`…type.dataType`, `…type.unsigned`, …).
  - `SidecarTypeShapeTests.OneOfEach`: add a `MySqlType`.
  - Fingerprint: `FixtureFingerprint` of a family entry changes when a `MySqlType` facet changes (test in the tool's fixture tests).
- [ ] **Step 2:** Run `zsh -lc 'dotnet test tests/SqlSource.Tests --filter "FullyQualifiedName~Snapshot"'` → the new tests fail to compile.
- [ ] **Step 3: Implement.** `ReadMySql` with keys `[Name, DataType, Unsigned, Length, Precision, Scale, FractionalSeconds, Labels]` (+ `BindName` for a parameter), `Require` of `name`, `dataType`, `unsigned`; `null` counts as absent (`orNull: true` then `Require` fails on null as the other required keys do — match how `SidecarCursor.Require` treats a null: if it does not, fail `MissingKey` for a null read).  Reuse `ReadLabels`.  The family arm: `unreleased ? ReadMySql(...) : ReadOther(...)`.  `SidecarReader` threads `unreleased` to the type reader.  `WriteMySql`; `SidecarComparer.Facets` arm comparing each key in the table's order.  Thread the parameter through every caller above.  The generator: combine the `UnreleasedEngines` provider (already made for the parse, `TrackingNames.UnreleasedEngines`) into the `SidecarInput` step: `.Combine(claimedPaths.Combine(unreleased))`.
- [ ] **Step 4:** Run the Snapshot, Sidecars, caching (`CachingSidecarTests`, `CachingParseTests` — an edit to a `.sql` file still reads no sidecar again) and tool fixture tests; all pass.  `git diff --stat -- '*.sql.json' tests/**/Golden` is empty.
- [ ] **Step 5:** Commit `feat: read and write the family's sidecar type`.

### Task 3: The schema and its examples

**Files:**
- Modify: `schemas/sidecar-v1.schema.json`
- Create: `tests/SqlSource.Tests/Snapshot/Examples/Products.sql.json` (`mysql`), `Customers.sql.json` (`mariadb`)
- Modify: `tests/SqlSource.Tests/Snapshot/SidecarSchemaTests.cs`, the faker so it builds family entries, `SidecarRoundTripTests.cs`
- Modify: `docs/architecture/sidecar-format.md` (the type object, what is written, reader rule 4's required keys)

- [ ] **Step 1: Failing tests.** `SidecarSchemaTests`: both new examples validate; `Validate_MySqlEntryWithPostgresType_IsRefused`; every faker sidecar (now including both family engines) validates.  Round trip: write → read (`unreleased: true`) → equal, both engines.  Each example holds a query of `int unsigned`, `varchar(100)`, `char(36)`, a `decimal(10,2)`, a `datetime(6)`, an `enum` with labels, and a parameter with `bindName` absent.
- [ ] **Step 2:** Run → fail.
- [ ] **Step 3:** `$defs/mysqlType` exactly as the spec's "The schema" bullet; `query.allOf` gains `{"if": {"properties": {"engine": {"enum": ["mysql","mariadb"]}}}, "then": …#/$defs/mysqlType}`.  Descriptions of the new keys say what the key holds, no release.  Update `sidecar-format.md`.
- [ ] **Step 4:** Run `SidecarSchemaTests`, round trip, `SidecarValues` schema-list test; pass.
- [ ] **Step 5:** Commit `feat: the sidecar schema's type of the family`.

### Task 4: `MySqlTypeMap`

**Files:**
- Create: `src/SqlSource/Generation/Types/Maps/MySqlTypeMap.cs`
- Test: `tests/SqlSource.Tests/Generation/Types/Maps/MySqlTypeMapTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  internal delegate TypeMapping? MySqlOverrideOf(string key);
  public static TypeMapping Map(MySqlType type, DatabaseEngine engine, MySqlOverrideOf? overrideOf = null);
  public static string KeyOf(MySqlType type);        // DataType, then " unsigned" when Unsigned
  public static bool Gives(string text);
  public static IEnumerable<string> Keys { get; }
  ```
- Rows (case-insensitive by key): `tinyint`→`sbyte`, `tinyint unsigned`→`byte`, `smallint`→`short`, `smallint unsigned`→`ushort`, `mediumint`/`int`→`int`, `mediumint unsigned`/`int unsigned`→`uint`, `bigint`→`long`, `bigint unsigned`→`ulong`, `char` of `Length` 36→`global::System.Guid`, `char` otherwise/`varchar`/`text`→`string`.  Mirror `SqlServerTypeMap`'s `TypeMapping` construction (value type flag, `NullValue`).

- [ ] **Step 1: Failing tests:** a theory over every row; `char(36)` → `Guid`; `char(35)` and `char` with no length → `string`; an override of `char` wins for length 36 and 35; override asked by `KeyOf` (`int unsigned`); unknown `dataType` (`geometry`) → `TypeMappingKind.Unreadable`; empty `dataType` → `NotWrittenByTheTool`; `KeyOf`; `Gives("global::System.Guid")`, `Gives("ulong")` true, `Gives("global::App.Thing")` false; both engines give the same mapping.
- [ ] **Step 2:** Run → fail.
- [ ] **Step 3:** Implement.  `Map`: empty `DataType` → `NotWrittenByTheTool`; override by `KeyOf`; `char` with `Length` 36 → Guid; then the row; no row → `Unreadable`.  The engine is taken and not read.
- [ ] **Step 4:** Run → pass.
- [ ] **Step 5:** Commit `feat: the family's first type map`.

### Task 5: `MySqlConnectorProbe` and `ReferencedDrivers`

**Files:**
- Create: `src/SqlSource/Generation/Types/Drivers/MySqlConnectorProbe.cs`, `ReferencedDrivers.cs`, `tests/SqlSource.Testing/Generator/MySqlConnectorReferences.cs`
- Delete: `Generation/Types/Drivers/UnreferencedDriverProbe.cs`; `DriverProbes.Of` (move its switch to `ReferencedDrivers.Of`)
- Modify: `SqlSourceGenerator.cs` (`TypeFiles`, `TypedFiles`, `ReportDrivers`, `ReportMissingDrivers`, `MethodDrivers` node), `Generation/TrackingNames.cs` (`MySqlConnectorProbe`, `ReferencedDrivers`), `Generation/Types/FileTypesInput.cs` (`Drivers` replaces the two probes), `Generation/Methods/MethodDrivers.cs`, `Generation/Types/QueryTyper.cs` (`Typing`: `Drivers`, `Engine`), `Generation/Types/TypeDiagnostics.cs` (`ReferencedDrivers drivers` replaces `column`, `sqlClientVersion`), `Generation/Converters/ConverterTargets.cs` (`Of(engine, MethodDrivers)`), `Generation/Methods/MethodPlanner.cs` (its call), `tests/SqlSource.Testing/SqlSource.Testing.csproj` (`<PackageDownload Include="MySqlConnector" Version="[3.0.0]" />`), `docs/architecture/generator.md` (recipe step 1: a probe is a member of `ReferencedDrivers`)
- Test: `tests/SqlSource.Tests/Generator/MySqlConnectorProbeTests.cs`, `Generation/Types/Drivers/DriverProbesTests.cs` → `ReferencedDriversTests.cs`, `Generation/Methods/MethodDriversTests.cs`, `Generator/CachingTypeTests.cs`, tests of `TypeDiagnostics`, `ConverterTargets`

**Interfaces:**
- Produces:
  ```csharp
  internal sealed record MySqlConnectorProbe(bool Referenced) : IDriverProbe
  { public static MySqlConnectorProbe Read(Compilation c); // DriverProbes.Has(c, "MySqlConnector.MySqlConnection")
    IsBelowTheFloor => false; Findings => []; }
  internal sealed record ReferencedDrivers(NpgsqlProbe Npgsql, SqlClientProbe SqlClient, MySqlConnectorProbe MySqlConnector)
  { public IDriverProbe Of(DatabaseEngine engine); }
  MethodDrivers.Of(ReferencedDrivers drivers, LibraryProbe libraries)   // members unchanged
  ConverterTargetsExtensions.Of(DatabaseEngine engine, MethodDrivers drivers) // family arm as 1-1b left it
  internal static class MySqlConnectorReferences { public static MetadataReference MySqlConnector3 { get; } }
  ```
- `TypedFiles` holds `IncrementalValueProvider<ReferencedDrivers> Drivers` (from `Npgsql.Combine(SqlClient).Combine(MySqlConnector)`, tracked `ReferencedDrivers`) in place of `NpgsqlProbe`/`SqlClientProbe`; `ReportDrivers` keeps registering Npgsql's and SqlClient's reports from the probes' own nodes and nothing for the family (3-5).

- [ ] **Step 1: Failing tests:** `MySqlConnectorProbeTests`: the real 3.0.0 package → `Referenced` true, `IsBelowTheFloor` false, `Findings` empty; a compilation without it → false.  `ReferencedDriversTests`: `Of` gives each engine its probe, the family the MySqlConnector one (replacing the "never referenced" test).  `MethodDriversTests`: a `mysql` method query without MySqlConnector → `SQLSRC273` naming `MySqlConnector`; with it, allowed.  `CachingTypeTests`: an edit to a `.sql` file leaves `MySqlConnectorProbe` and `ReferencedDrivers` `Unchanged`/`Cached` as the other probes' cases do.
- [ ] **Step 2:** Run → fail.
- [ ] **Step 3:** Implement and rewire the seven places of the spec's table.
- [ ] **Step 4:** Run `tests/SqlSource.Tests` in full (no golden may change) → pass.
- [ ] **Step 5:** Commit `refactor: one record of the referenced drivers, with MySqlConnector's probe`.

### Task 6: The typer, the binder, the capability row and the null read

**Files:**
- Modify: `Generation/Types/QueryTyper.cs` (the four `Shape` switches' `MySql` arm; `OverrideLookup.OfMySqlFamily`), `Generation/Methods/ConversionPlanner.cs` (`IsForeign` → `!MySqlTypeMap.Gives(type)`), `Generation/Emitting/ParameterBinder.cs` (`For`: one `MySqlParameterBinder` for both), `Generation/Emitting/QueryMethods/ExecutionCapabilityRules.cs`, `Generation/Emitting/QueryMethods/RowReaderWriter.cs` (`NullValuesOf` family arm by Task 1's verdict, its "until 1-2" comment gone)
- Create: `Generation/Emitting/MySqlParameterBinder.cs`
- Test: `QueryTyperTests.cs`, `ConversionPlannerTests.cs`, `ParameterBinderTests.cs`, `ExecutionCapabilityRulesTests.cs`, `RowReaderWriterTests.cs`

**Interfaces:**
- Consumes: `MySqlTypeMap` (Task 4), `typing.Engine`, `typing.Drivers` (Task 5).
- `TypeOf` arm: `MySqlTypeMap.Map(type, typing.Engine, typing.Lookup?.OfMySqlFamily)`; `Chosen` engine `typing.Engine`; `KeyOf` → `MySqlTypeMap.KeyOf`; `DatabaseTypeOf` → map with no override, `HoldsJson` false.  `OfMySqlFamily` is `Find(string)` for `MySql`/`MariaDb`, null otherwise (and `OfPostgres`/`OfSqlServer` null for the family).
- `ExecutionCapabilityRules.OfEngine`: family with `Batch` → `throw UnreleasedEngines.FilledBy("3-4")`; without → `ExecutionCapabilities.None`.

- [ ] **Step 1: Failing tests:** typer: an entry of each engine typed (`int unsigned` → `uint`, `varchar(100)` → `string`); `Type_MariaDbFileWithMySqlEntry_MapsWithTheFilesEngine`; a `-- param:` marker's C# type with a family type; a type with no row (`geometry`) → `SQLSRC246`, no exception.  `IsForeign`: `uint` not foreign, a class foreign, for both engines (replacing the "throws 1-2" test).  Binder: the exact text for an `int` parameter, an `int?`, a `string`, a converted value, and the null test (`CreateParameter()`, name without `@`, `Value = (object?)list is null ? DBNull.Value : true` — match the expected form of `AppendValueOrNull`), and no `MySqlConnector` in any text; replace the "throws 1-2" test.  Rules: `None` for each of `Many`, `One`, `OneOptional`, `Execute`/scalar shapes, both engines; a batch throws naming 3-4.  `RowReaderWriterTests`: the family's `NullValuesOf` is Task 1's measured answer.
- [ ] **Step 2:** Run → fail.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run `tests/SqlSource.Tests` → pass, no golden changed.
- [ ] **Step 5:** Commit `feat: type, bind and run the family's query methods`.

### Task 7: The golden corpus's family rows

**Files:**
- Modify: `tests/SqlSource.Testing/Generator/Corpus/CorpusEngine.cs` (`Shares`, `Properties`, rows `MySql`, `MariaDb`; `All` = `[Postgres, SqlServer, MySql, MariaDb]`), `QueryMethodCorpus.cs` (`ListCases` filters by `Shares`, throws `InvalidOperationException` for a name in `Shares` that is no shared scenario; `Run` merges `Properties` under a scenario's own), a scenario file for `char36` (e.g. `CorpusEngineScenarios.cs`), `tests/SqlSource.Testing/Snapshot/TestSidecars.cs` (used for the rows), `tests/SqlSource.Tests/Generator/` golden test traits if the engine list is enumerated there
- Create: `tests/SqlSource.Tests/Generator/Golden/mysql/{shapes,shapes-sync,char36}.txt`, `Golden/mariadb/` the same — recorded with `SQLSOURCE_UPDATE_GOLDEN=1`, never by hand
- Modify: `tests/README.md` (a row's `Shares`, the driver's reference `MySqlConnectorReferences`)

**Interfaces:**
- `CorpusEngine` gains `IReadOnlyList<string>? Shares { get; init; }` (null = all) and `IReadOnlyDictionary<string, string?>? Properties { get; init; }`.
- Rows: name `mysql`/`mariadb`, dialect `mysql`/`mariadb`, `Driver` `[MySqlConnectorReferences.MySqlConnector3]`, `Int` `TestSidecars.MySql("int")`, `Text` `TestSidecars.MySql("varchar(100)", length: 100)`, override keys `int`, `varchar`, `Shares` `["shapes", "shapes-sync"]`, `Properties` `{ ["SqlSourceUnreleasedEngines"] = "true" }`, `OwnScenarios` `[new("char36", QueryMethodCorpus.Char36)]`, `EntryOf` writing an entry with `engine` the row's name.  Members a shared scenario outside `Shares` needs stay unset.
- `char36`: a `one` query reading `id char(36)`, `code char(35)`, `n int` by an `int` parameter.

- [ ] **Step 1: Failing tests:** `ListCases_ShareNamingNoSharedScenario_Throws` (a row with `Shares = ["nope"]`); the six case names exist in `QueryMethodCorpus.Cases`.  Run the golden tests → the six new cases fail (no file).
- [ ] **Step 2:** Record: `zsh -lc 'SQLSOURCE_UPDATE_GOLDEN=1 dotnet test tests/SqlSource.Tests --filter "engine=mysql|engine=mariadb"'` (use the trait the golden test sets).  Read each file: `GetFieldValue<global::System.Guid>` for `id`, `string` for `code`, `uint`/`int` as typed, no `#error` and no compilation error.
- [ ] **Step 3:** Run the golden tests in full and `tests/SqlSource.Tests.RoslynFloor`'s golden tests → pass; `git status -- tests/SqlSource.Tests/Generator/Golden` shows only the six new files.
- [ ] **Step 4:** Update `tests/README.md`.  Commit `test: the golden corpus's first family cases`.

### Task 8: Documents and the outline

**Files:**
- Modify: `docs/architecture/generator.md` (types: `MySqlTypeMap`, one record for two engines and the engine from the file; query methods: `MySqlParameterBinder`, capability row; the sidecar's read step takes the switch), `docs/superpowers/specs/2026-12-03-mysql-mariadb-epic-design.md` (Stubbed arms: delete rows `DriverProbes.Of`, `SidecarTypeReader.Read`, `ParameterBinder.For`, `ConversionPlanner.IsForeign`; `ExecutionCapabilityRules.OfEngine` keeps "3-3; 3-4"; the provisional `NullValuesOf` sentence gives the measured answer; units row 1-2 State `done`), `src/SqlSource/Snapshot/AGENTS.md`, `src/SqlSource/Generation/Types/AGENTS.md`, `src/SqlSource/Generation/Emitting/AGENTS.md`, `tests/SqlSource.Tests/Generator/AGENTS.md` where a name they hold changed (`DriverProbes.Of`, `UnreferencedDriverProbe`); `AgentsFileTests` must pass.
- Create (outside the repo): `/Users/michael/Library/Application Support/Claude/side-session-notes/local_b7e610ac-6f20-43dc-9319-b7d87e7da472/1-2-notes.md` — names later units need.

- [ ] **Step 1:** Edit; `grep -rn "DriverProbes.Of\|UnreferencedDriverProbe\|unit 1-2" src tests docs` finds nothing stale.
- [ ] **Step 2:** Run `tests/SqlSource.Repository.Tests` → pass.
- [ ] **Step 3:** Commit `docs: the generator slice of the family`.

### Final: validation and review (manager's session)

- [ ] `./format.sh`, `./format.sh --check`, `./pre-commit-validation.sh` → pass.
- [ ] `/branch-review:review --base origin/main` to convergence.

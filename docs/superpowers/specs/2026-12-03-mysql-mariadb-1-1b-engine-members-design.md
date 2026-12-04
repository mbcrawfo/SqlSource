# 1-1b - The two engine members

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 1.  **Needs:** 1-1a, 0-3, 0-4b (whose reflective `ConstantOf` reads the constants this unit adds).  **Closes:** what 0-2 leaves of G11 and T7.

## Goal

`DatabaseEngine.MySql` and `DatabaseEngine.MariaDb` exist, every switch over the engine names them, and the switch of 1-1a holds them: off, which is the default, the generator and the tool do for every file what they do today, a hand-written sidecar included.  On, each dialect has its own engine, and what is not built yet either answers "none" or throws with the unit that fills it.  The gate for a bundle with no project, the documentation tests' exemptions and the revision guard while dark are 1-1c's.

## Today

- **After 1-1a.**  `UnreleasedEngines` travels from the property to `FileParseInput` and from the manifest to `ClaimedFile`, with `Holds` false for both engines.  `SqlDescribableDialects` answers through it, `ParsedSqlFile.Engine` is the gate's answer, the tool past its plan asks `OwnEngineOf`, and a caller past a gate passes `GateOf`.  `SampleSql.Build` builds a dialect with no engine as PostgreSQL's.  `DarkEngines` lists the two engines and nothing reads it.  The cases `unreleased-off/mysql` and `unreleased-off/mariadb` record today's output.
- **Switches that run for every engine**, whatever the `.sql` files, under `PerEngine.Of` or a loop over `DatabaseEngines.All`: in `TypeKeys.TryNormalizeEach`, `LibraryRows`' static initializer, `MethodDrivers.Of`, `MethodsInput.AllUses`, `ReportDrivers`, and 0-3's unions of an engine's targets, scopes and namespaces.  The rest run only for a file of the engine's dialect.
- **The revision is asked by an entry's name, whatever its file.**  `DescriberRevisions.Of(entry.Engine)` decides the generator's `SQLSRC240` (`SidecarFileChecks.Read`, for the sidecar of any claimed file), and in the tool `SidecarOnDisk.NewerEntry` (`SQLSRC221`), `SidecarEntry.IsCurrentFor` and `EntryBuilder`, for a `Ready` file.  It is null for `mysql` today: no warning, never newer, never current.
- **`EntryBuilder.Build(query, dialect, database, server, description)`** asks `Of` for the name of its dialect and throws on null.  `DatabaseRuns` and `BundleReplay` call it, and so do `EntryBuilderTests`, `DiagnoseBundlesTests`, `RenamingBundles`, and `RealisticDescribe` and `FixtureReplay` of `tests/SqlSource.Tool.Testing`.
- **Tests.**  `SidecarSchemaTests` holds the schema's `engine` list equal to `SidecarValues.Engine`.  0-2's tests hold a revision for each engine name of its closed set, and 0-4b's theory holds a constant of `DescriberRevisions` for each constant of `SidecarValues.Engine`, equal to `Of`.  `DescriberRevisionGuardTests.Engines` is `All`, which 1-1a made `All(off)`.

## Design

### The members

- `DatabaseEngine` gains `MySql` then `MariaDb`, last, so the numbers stay contiguous.  `UnreleasedEngines.Holds` is true for both, and `OwnEngineOf` gives each dialect its engine.
- `MethodEngines` gains `MySql = 4` and `MariaDb = 8`.
- `SidecarValues.Engine` gains `MySql = "mysql"` and `MariaDb = "mariadb"`; 0-2's closed set of engine names gains both, and so does the schema's `engine` list, which `SidecarSchemaTests` requires, with its descriptions unchanged.
- `DescriberRevisions` gains `MySql = 1` and `MariaDb = 1`, named as the constants of `SidecarValues.Engine` are.
- `ConverterTargets` gains `MySqlConnector`, one bit that both engines share, which 0-3's test allows.  Without a bit of its own the family's queries would be served another target's converters.
- `UnreleasedEngines` gains `FilledBy(string unit)`, which gives the `NotSupportedException` a stubbed arm throws.

### The revision is asked for a file

Off must be today's for a sidecar a person wrote, and the first bullet's constants would change it: a `mysql` entry would warn, count as a newer tool's, or count as current.  So `DescriberRevisions.Of` gains a second parameter, and the dark names answer only for a file of their engine.

```csharp
public static int? Of(string engine, bool unreleased);   // the two names: their constant when true, null when false
```

The parameter is required, as are those of `SidecarOnDisk.Read(sqlPath, unreleased)`, which keeps it for `NewerEntry`, and of `IsCurrentFor(hash, database, unreleased)`.

| Caller | Passes |
|----|----|
| `SidecarFileChecks.Read`, which gains the file's `Engine` from `SidecarChecker.Check` | whether that engine is one `Holds` |
| `RunDecisions`, to `SidecarOnDisk.Read` and `IsCurrentFor` | `GateOf` of the `Ready` file's dialect, its `On` |
| `EntryBuilder.Build`, which gains no parameter | `GateOf` of its own `dialect`, its `On`: an entry it builds is its dialect's, past a gate.  Its two product callers and five test callers pass what they pass today |
| `DescriberRevisionGuardTests`, whose `Engines` stays `All(off)` here | false |
| 0-4b's theory of the constants; `TestSidecars` of `tests/SqlSource.Testing` | true: each asks an engine its own revision |
| `SidecarEntryTests`, `DescriberRevisionsTests`, `SidecarOnDiskTests`, `FileOutcomesTests` | false where they hold today's answers; true in the new cases |

A file's engine is held only when a gate let it through, so with the switch off every caller of the product passes false and `Of` is today's.  Rejected: the project's switch as the argument, which the tool's later steps do not carry.  `Snapshot/` still names nothing of `Parsing/`: it takes a `bool`.  The reader's choice of record does not change here.  1-2 cannot key it on the file, since the generator reads a sidecar before it meets its `.sql` file, and gates it by the project's switch.

### A bundle of the family, until 1-1c

`OwnEngineOf` now gives a `mysql` bundle an engine, so `BundleReplay.Plan` reads its `query.sql`.  `BundleDescribers.For` still gives `SQLSRC291`, since the registry holds no describer for the dialect before 1-4, so `replay` and `diagnose --scrub` answer as today.  1-1c adds the gate that holds once a describer is registered.

### Every switch

An arm is of one of three kinds.  **Data**: the answer is known.  **Inert**: the switch runs for every engine, or on the thin slice's own path, so it cannot throw; it answers "this engine has none", true until its unit.  **Throws**: reached only from a describable file of the family, `throw UnreleasedEngines.FilledBy("<unit>")`.  The inert and throwing arms are the rows this unit writes into the outline's "Stubbed arms".  No arm reads the switch: a gate decides whether a file gets to an arm.

| Switch | `MySql`, `MariaDb` | Filled by |
|----|----|----|
| `DatabaseEngineExtensions`, four | the two bits; `MySQL`, `MariaDB`; `MySqlConnector`; `global::MySqlConnector.MySqlConnection` | data |
| `SqlDescribableDialects.DialectOf`; `UsesEntriesName` | the two dialects; two new tracking names | data |
| `ListWriter.LimitOf` | 65,535, `DatabaseName()`, no advice | data, provisional |
| `ListNames.IsTooLong` | longer than 64 less five digits | data, provisional |
| `PropertyNames.FromTable`'s default schema; `TypeDiagnostics.AsAKey` | none: a schema that is set is another database; the key as it is | data |
| `ConversionPlanner.SpatialOf`, `LibraryProbe.SqlServerBytesBelowTheFloorOn`; `QueryTyper.OverrideLookup`, both | false; null | data |
| `ConverterTargetsExtensions.Of`, and 0-3's targets of an engine | `ConverterTargets.MySqlConnector` | data |
| 0-3's read type with a null of its own | none | data |
| `LibraryProbe.DefaultOf`, `MissingAssembliesOf` | off; the library's own assembly | data |
| `BundleDescribers.For` | the failure that the engine's bundle has no `explain-settings.txt` | data |
| `SampleSql.Build` | SQL Server's arm: the text with `NULL` for a list's null test.  1-5b confirms it, and changes it only if the binder's text differs | data |
| `SqlSourceGenerator.ReportDrivers` | registers no report | 3-5 |
| 0-3's namespace of an engine's driver | null, so a `MySqlConnector.` type stays no driver's, as today | 3-5 |
| `DriverProbes.Of` | a probe that is not referenced | 1-2 |
| `TypeKeys.TryNormalizeParts`, `TypeOverrideGrammar.TryNormalize` | false: reads no key.  The first runs for every settings file in every build, so 3-1b fills it behind the switch, as the owner decided on 2026-12-04 | 3-1b |
| 0-3's rules of parameters for the two dialects; no switch, so no build error | as 0-3 wrote them, three `false`.  The parser reads them for every `mysql` and `mariadb` file whatever its output, so they are live for today's users, and 3-2 sets them behind the switch, as the owner decided on 2026-12-04 | 3-2 |
| `LibraryRows.RowsOf`, `SpatialRowsOf`; `LibraryProbe.IsAvailable` | no rows, null; false | 3-6, 3-7 |
| 0-3's scope of each library by engine | `ConverterTargets.None` | 3-6, 3-7 |
| `SidecarTypeReader`'s choice, in 0-2's switch | `OtherEngineType`, as a `mysql` entry reads today | 1-2 |
| `ParameterBinder.For`; `ConversionPlanner.IsForeign` | throws | 1-2 |
| `ExecutionCapabilityRules.OfEngine` | throws | 1-2 for reads; 3-3; 3-4 |
| `TypeDiagnostics.Diagnose`, `NeedsDriver` | throws | 3-1a |
| `MethodPlanner.CollectionMethodOf`'s segments; 0-3's isolation rule | throws | 3-4; 3-3 |
| the two capability bodies 0-3 keyed by engine | throws | 3-4; 3-3 |
| `EngineRenamings.For` | throws | 4-2 |

The two provisional rows are the research's numbers.  0-1b measured them (part 3 of the findings): 65,535 is a prepared statement's limit, not an unprepared list's, and 64 characters bound the names of objects, not aliases or parameters; both are safe as provisional values, and 3-2 sets the arms from the findings.  Any switch phase 0 added that the table lacks is sorted by the same kinds.

### `DarkEngines` and the engines agree

A test in `tests/SqlSource.Tests` holds `DarkEngines`' dialects equal to the canonical names of the engines `UnreleasedEngines.Holds`.  What else reads the list is 1-1c's.

## Tests

**Off is today's.**

- No file changes under `tests/SqlSource.Tests/Generator/Golden/`, `unreleased-off/` included, under `tests/SqlSource.Tool.Tests/Fixtures/`, in the templater's corpus, or in any sidecar.  1-1a's pins of the planner, of `RunDecisions` and of `Prepare` pass with their assertions unchanged.
- An existing test changes only where it names the members or passes a new argument, with these exceptions.  1-1a's test that on equals off for a file of every dialect is narrowed to PostgreSQL and SQL Server files, and its test of `SampleSql.Build` for `mysql` now holds the `NULL` text.  **A theory of 0-3 that runs for every engine** (`RefusesIsolation`, `ExecutionCapabilityRules.Of` in `ExecutionCapabilityWriterTests`, and any like them) would throw at a stubbed arm, so each is split in two: the engines whose arm is filled keep the theory, and the engines whose arm is stubbed get one that holds the exception and the unit it names.  Each later unit moves its engine across.
- New: the generator gives no `SQLSRC240` for a `postgres` file's entry named `mysql` at revision 0, and `IsCurrentFor` is false for it.

**On.**

- `SqlDescribableDialectsTests`: `All(on)` names four in order; every member for every dialect under both values; 0-2's round trip for four engines on and two off.
- Generator: with the property, a `mysql` file at `models` gets `SQLSRC241`, not `SQLSRC209`, its `int4` marker is a parse error, and an entry of its own at revision 0 warns `SQLSRC240`.
- `Sidecar_EntryHashedWithoutTheFilesDialectOptions_IsStale` in `SidecarTests.cs` (the name 0-4a gives it), the generator's half of 0-4a, which no released dialect can show: a `mysql,ansi-quotes` file whose entry has the hash computed with the options is usable, and one hashed with the bare dialect gets `SQLSRC244`.  If 0-4a's merged spec names the test otherwise, its name wins.
- Tool: `RunPlanner` gives `Ready` under a manifest with the line; one `GeneratorParityTests` case; `EntryBuilder.Build` for `mysql` gives revision 1.
- Each data and inert arm has a row in its type's tests, each throwing arm a test of the unit it names.

**Only in 1-1a**: the comparison cases, which this unit must not record again, and the value's travel.  **Only in 1-1c**: the bundle gate, the documentation tests' exemptions, and the guard's rules for a held engine.  `tools/check-package.sh` passes unchanged.

## Documents

- `docs/architecture/generator.md`, "Adding a database engine": the three kinds of arm and the switch, which phase 6 removes.
- `docs/architecture/sidecar-format.md`: whose file a revision is asked for.
- The outline: the "Stubbed arms" table, filled from the table above, and this unit's row.  Nothing under `site/`, `examples/` or the readmes.

## Out of scope

- The bundle gate and its environment variable, the documentation tests' use of `DarkEngines`, the revision guard while dark: 1-1c.
- A record for the family's types and the reader's choice: 1-2.  The family's row of `DriverEngineOf`, and `MySql.Data`: 3-5.  Registering a describer, which needs no condition: 1-4.  New wording for `SQLSRC209`: 6-4.

## Left to the plan

The text of `FilledBy`; the two tracking names; where each arm's test goes.

## Risks and checks first

- **Off, a hand-written sidecar.**  A sidecar is read whatever its file's dialect, so the constants alone would change `SQLSRC240`, `SQLSRC221` and what counts as current for an entry named `mysql`.  Keyed on the file's engine, they cannot: no file's engine is held with the switch off.  The comparison cases and 1-1a's pins hold it.
- Read what 0-3 merged first: the rows that name it rest on its design.  Its namespace switch must return `string?`.
- **Size.**  About 45 product files and 40 test files: one session with nothing else in it.

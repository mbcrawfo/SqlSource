# 1-2 - Generator slice: the sidecar type, a first map, probe and binder

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 1.  **Needs:** 1-1b, 0-1b.  **Closes:** G19.

## Goal

With the switch of 1-1a on, the generator reads a `mysql` or `mariadb` sidecar entry and emits a query method for a statement whose columns and parameters are integers and strings.  1-5b writes such entries, and 1-6 runs the methods.  Every PostgreSQL and SQL Server golden file stays byte for byte the same.

## Today

- **The sidecar type.**  `SidecarType` (`Snapshot/`) is an abstract record of `Name` and `BindName`, with `PostgresType`, `SqlServerType` and `OtherEngineType`.  `SidecarTypeReader.Read` picks a reader by the entry's engine; `SidecarWriter.WriteType` and `SidecarComparer.Type` branch on the record.  0-2 will have given the records a closed set of shapes, so that the build lists every such place for a new one, and 1-1b will have made the reader give the two new names an `OtherEngineType`.  `SidecarReader.Read` knows nothing of the file: the generator's `SidecarFileReader.Read` runs before a sidecar meets its `.sql` file, and the tool calls it from `SidecarOnDisk.Read`, `BundleReplay.ExpectedOf` and `EntryRenamer`.
- **The schema.**  `engine` selects `$defs/postgresType` or `$defs/mssqlType` by one `if`/`then` each; 1-1b will have added the two names to its list.  `SidecarSchemaTests` validates the two files of `tests/SqlSource.Tests/Snapshot/Examples/` and every sidecar `SidecarFaker` builds.
- **The maps.**  `PostgresTypeMap` and `SqlServerTypeMap` are static: `Map` asks the override's delegate, the libraries' rows, then a row; `KeyOf`; `Gives`, which `ConversionPlanner.IsForeign` asks.
- **The probes.**  `NpgsqlProbe` and `SqlClientProbe` are records behind `IDriverProbe` (`Referenced`, `IsBelowTheFloor`, `Findings`), each read from the compilation by type lookups in a named node of `SqlSourceGenerator.TypeFiles`.  They travel as a pair through the seven places that the table under "The probe" lists, which 0-3 leaves as they are.
- **The typer.**  `QueryTyper.Chosen`, `TypeOf`, `KeyOf` and `DatabaseTypeOf` branch on the record, as switches after 0-2, and take the engine from it, which one record for two engines cannot give.  `OverrideLookup` holds `OfPostgres` and `OfSqlServer`.
- **Emitting.**  `ParameterBinder.For` picks a binder; `Append` and `AppendNullTest` are abstract, and the protected `AppendByValue` binds through `CreateParameter()` and names no driver's type.  `RowReaderWriter` reads every column with `GetFieldValue<T>`.
- **The corpus.**  `QueryMethodCorpus.Cases` is every row of `CorpusEngine.All` under every `Shared` scenario, then its own.  A driver's reference is a real package read as metadata from a `PackageDownload` (`NpgsqlReferences`).  RoslynFloor compiles `tests/SqlSource.Tests/Generator/` again.

## Design

### `MySqlType`

`src/SqlSource/Snapshot/MySqlType.cs`, one record for both engines, with a shape of its own in 0-2's set:

```csharp
internal sealed record MySqlType(
    string Name, string DataType, bool Unsigned,
    int? Length, int? Precision, int? Scale, int? FractionalSeconds,
    EquatableArray<string>? Labels
) : SidecarType(Name);
```

| Key | Written | Meaning |
|----|----|----|
| `name` | always | The type as the catalog's `COLUMN_TYPE` spells a column of it, lower case: `int unsigned`, `varchar(100)`. |
| `bindName` | never in the slice | Read on a parameter's own type, as for the other engines; 2-2 decides whether it is written. |
| `dataType` | always | The type's one word, as `DATA_TYPE` gives it: `int`, `varchar`.  The type's identity. |
| `unsigned` | always | A boolean. |
| `length` | when declared | Characters of `char` and `varchar`, bytes of `binary` and `varbinary`, bits of `bit`. |
| `precision`, `scale` | when declared | Of `decimal`. |
| `fractionalSeconds` | when above 0 | Of `time`, `datetime` and `timestamp`, 1 to 6. |
| `labels` | when the catalog gave them | Of `enum` and `set`, in order. |

In that order, `bindName` after `name`.  Two type objects:

```json
{ "name": "int unsigned", "dataType": "int", "unsigned": true }
{ "name": "varchar(100)", "dataType": "varchar", "unsigned": false, "length": 100 }
```

- **Why `dataType` beside `name`.**  The map and the override need the bare word, and cutting `name` at its first `(`, SQL Server's way, would also have to cut `unsigned`.
- `SidecarKeys` gains `DataType`, `Unsigned` and `FractionalSeconds`.  `SidecarTypeReader` gains `ReadMySql`, with its two key lists; `name`, `dataType` and `unsigned` are required, and a `null` counts as absent.  `SidecarWriter` gains `WriteMySql`, and `SidecarComparer` an arm that compares every key above in the table's order.
- **Off, the reader is today's.**  A sidecar is read whatever its file's dialect, so a hand-written `mysql` entry whose type lacks `dataType` would become `SQLSRC237`.  So `SidecarReader.Read(text, bool unreleased)` gains a required parameter, and the two names choose `ReadMySql` only when it is true, else `ReadOther` as before.  It has no default: a caller that said nothing would read a family entry as a name alone, and the revision guard's fingerprints would hash no facet.

  | Caller | Passes |
  |----|----|
  | `SidecarFileReader.Read` | 1-1a's provider, combined into the step that makes `SidecarInput`: the read does not have the file's engine |
  | `SidecarOnDisk.Read` | the parameter 1-1b gave it |
  | `BundleReplay.ExpectedOf`, `EntryRenamer`, twice | `GateOf` of the bundle's dialect, its `On` |
  | test support that reads a sidecar its engine's tool wrote: `FixtureFingerprint`, `SidecarFiles`, `RealisticModels`, `CommittedEntries`, `ModelShapeTests`, the renaming tests | true |
  | the reader's, writer's, schema's and round trip's tests, `SidecarHarnessTests`, `SidecarFileReaderTests` | false for today's cases, true for the family's |

  True changes nothing for a `postgres` or `mssql` entry, so no recorded fingerprint moves.
- **The schema.**  `$defs/mysqlType`: `required` is `name`, `dataType`, `unsigned`; `additionalProperties` false; strings of `minLength` 1; `length`, `precision` and `scale` integers from 0; `fractionalSeconds` from 1 to 6; `labels` an array of strings; no condition between keys, since an expression of an `enum` has no labels.  `query.allOf` gains one entry, `"if": { "properties": { "engine": { "enum": ["mysql", "mariadb"] } } }`, whose `then` is the other engines' with `#/$defs/mysqlType`.  Descriptions outside the new definition do not change before 6-4.

### `MySqlTypeMap`

`Generation/Types/Maps/MySqlTypeMap.cs`, static, with `MySqlOverrideOf`, a delegate from a key to a `TypeMapping?`, as SQL Server's is.

```csharp
public static TypeMapping Map(MySqlType type, DatabaseEngine engine, MySqlOverrideOf? overrideOf = null);
public static string KeyOf(MySqlType type);   // dataType, then " unsigned" when it is
public static bool Gives(string text);
public static IEnumerable<string> Keys { get; }
```

Rows, keyed by `KeyOf` ignoring case.  The C# types are the research's; where the findings (0-1b) measured another, the row follows the findings:

| Key | C# | Key | C# |
|----|----|----|----|
| `tinyint` | `sbyte` | `tinyint unsigned` | `byte` |
| `smallint` | `short` | `smallint unsigned` | `ushort` |
| `mediumint`, `int` | `int` | `mediumint unsigned`, `int unsigned` | `uint` |
| `bigint` | `long` | `bigint unsigned` | `ulong` |
| `char` of length 36 | `global::System.Guid` | `char` of any other length, `varchar`, `text` | `string` |

- `Map` asks the override by the key, then the row.  No row is `Unreadable`; an empty `dataType` is `NotWrittenByTheTool`.  The engine is taken and not read.  3-6 and 3-1a add the libraries and the driver's column.
- **A `char` whose `length` is 36 is a `Guid`** (the owner's ruling of 2026-12-04).  Under the default connection string every string read of a `CHAR(36)` column throws `InvalidCastException`, and `GetFieldValue<Guid>` reads under every `GuidFormat`, as the findings (0-1b) confirmed on the pins.  The distinction is made in `Map`, after the override and before the rows: the key stays `char` for both, so an override of `char` covers both, and `Map` reads the record's `Length` to choose between the two rows of that key.  A `char` with no `length` is a `string`.  `Gives` holds `Guid`.
- A `tinyint(1)` is a `tinyint` here; 3-8 makes it `bool`.  The key is the form 3-1b gives a type-override key; until then no entry exists.

### The probe, and one record for the drivers

`Generation/Types/Drivers/MySqlConnectorProbe.cs`:

```csharp
internal sealed record MySqlConnectorProbe(bool Referenced) : IDriverProbe
{
    public static MySqlConnectorProbe Read(Compilation compilation); // has MySqlConnector.MySqlConnection
}
```

`IsBelowTheFloor` is false and `Findings` empty.  Not built: for 3-5, the version, the floor and the findings.  On the floor the findings propose, 2.5.0, the map reads as on 3.0.0 under the default connection string, so 3-1a adds no column unless the owner accepts a lower floor.

The pair becomes **`ReferencedDrivers`**, in the same folder:

```csharp
internal sealed record ReferencedDrivers(NpgsqlProbe Npgsql, SqlClientProbe SqlClient, MySqlConnectorProbe MySqlConnector)
{
    public IDriverProbe Of(DatabaseEngine engine); // the switch that DriverProbes.Of held
}
```

| Today | Becomes |
|----|----|
| the probe tuples of `SqlSourceGenerator` | a named node of `ReferencedDrivers`, combined from the three probes' nodes, which stay |
| `FileTypesInput`'s two probes | one member, `Drivers` |
| `DriverProbes.Of` | `ReferencedDrivers.Of`; 1-1b's unreferenced probe is deleted |
| `MethodDrivers.Of(npgsql, sqlClient, libraries)` | `Of(ReferencedDrivers, LibraryProbe)`; its members stay |
| `Typing`'s three driver members | `Drivers`, and `Engine`, the file's |
| `Diagnose`'s `column` and `sqlClientVersion` | one `ReferencedDrivers` |
| `ConverterTargetsExtensions.Of(engine, npgsqlAtLeast10)` | `Of(engine, MethodDrivers)`; the family's arm is 1-1b's |

A fifth driver adds a member and an arm of `Of`, and no signature changes.  Rejected: a `PerEngine<IDriverProbe>`, since each probe's own members are read by type.  `ReportDrivers` still registers nothing for the family.

### The typer

Each of the four switches gains the new shape's arm, whose engine is `typing.Engine`: an entry is usable only when its engine is the file's.

- `TypeOf`: `MySqlTypeMap.Map(type, typing.Engine, typing.Lookup?.OfMySqlFamily)`.  `KeyOf`: the map's.  `DatabaseTypeOf`: the map with no override; it holds no JSON.
- `OverrideLookup` gains `OfMySqlFamily`, set for the two engines to its `Find(string)`.
- `ConversionPlanner.IsForeign` asks `MySqlTypeMap.Gives`.

### The binder and the capability row

- `Generation/Emitting/MySqlParameterBinder.cs`, one instance for both arms of `ParameterBinder.For`.  `Append` is `AppendByValue`.  `AppendNullTest` binds, through `CreateParameter()`, the list's name to `DBNull.Value` for a null list and `true` otherwise.  It names no type of `MySqlConnector`.
- `ExecutionCapabilityRules.OfEngine`: the family with a `Batch` still throws for 3-4; without one it is `ExecutionCapabilities.None`, since one statement has no later result to drain.  Which transaction flags a read needs is 3-3's.

### The corpus

- `MySqlConnectorReferences` in `tests/SqlSource.Testing/Generator/`, as `NpgsqlReferences` is, with a `PackageDownload` of `MySqlConnector` at the version the findings pin for the tool.
- `CorpusEngine` gains `Shares`, the names of the shared scenarios a row runs, null for all, and `Properties`, merged under a scenario's own.  `ListCases` filters by `Shares` and fails for a name that is no shared scenario.  3-9 removes `Shares`.
- Rows `MySql` and `MariaDb`: the dialect's name, the driver's reference, `Int` a `MySqlType` of `int`, `Text` one of `varchar(100)`, override keys `int` and `varchar`, `Shares` of `shapes` and `shapes-sync`, and `SqlSourceUnreleasedEngines` `true`.
- Each row has one scenario of its own, `char36`: a `one` query that reads a `char(36)` column, a `char(35)` column and an `int`, by an integer parameter, so that the golden file shows `GetFieldValue<global::System.Guid>` beside a `string`.
- **The cases**: `mysql/shapes`, `mysql/shapes-sync`, `mysql/char36`, and the same three under `mariadb/`.  `shapes` holds every read shape, with an integer and a string parameter.

## Tests

- **The record**: `SidecarReaderTests` (both engines; a missing required key; an unknown key; `bindName` on a parameter alone; with `unreleased` false, an `OtherEngineType` and no error for a type of `name` alone; `FixtureFingerprint` changes with a family type's facet), `SidecarWriterTests` (order, optional keys), `SidecarComparerTests` (each key's path), `SidecarFaker` and the round trip with both engines.
- **The schema**: `SidecarSchemaTests` validates `Products.sql.json` (`mysql`) and `Customers.sql.json` (`mariadb`), new in `Examples/`, and refuses a `mysql` entry with a PostgreSQL type object.
- **The map**: each row, with `char(36)` a `Guid` and `char(35)` and a `char` of no length a `string`; `Unreadable`, `NotWrittenByTheTool`, the override first for a `char` of either length, `KeyOf`, `Gives`.  **The probe**: the real package, and a compilation without it.  **The binder**: the text of a value type, a nullable, a reference type, a converted value and the null test.  **The rule**: `None` for each read shape, and the throw for a batch.
- **The typer**: an entry of each engine typed, a marker's C# type, a type with no row, which is `SQLSRC246` and never an exception; `MethodDriverTests`: `SQLSRC273` names `MySqlConnector` without the reference.
- **Done when**: the six cases' files hold no compilation error on `tests/SqlSource.Tests` and on RoslynFloor.
- **Unchanged**: every file of `Golden/postgres/`, `Golden/sqlserver/` and `Golden/unreleased-off/`.  A caching test holds that an edit to a `.sql` file reads no sidecar again.

## Documents

- `docs/architecture/sidecar-format.md`: the type object, what is written, the required keys of reader rule 4.  `schemas/sidecar-v1.schema.json`.
- `docs/architecture/generator.md`: types, query methods, the sidecar's read step, and the recipe's step 1, where a probe is now a member of `ReferencedDrivers`.
- `tests/README.md`: a row's `Shares`, and the driver's reference.
- The outline's "Stubbed arms": the rows this unit fills go, and the capability row keeps 3-3 and 3-4.

## Out of scope

- Every other type, the driver's columns, `TypeDiagnostics`' `NeedsDriver`: 3-1a.  Type keys: 3-1b.  Typed binding and lists: 3-2.
- The driver's floor, its report and `DriverEngineOf`: 3-5.  Libraries: 3-6, 3-7.  `tinyint(1)`, table-named models: 3-8.
- A `CHAR(36)` column that holds text that is no GUID: it needs `GuidFormat=None` in the connection string and an override to `string`, which 3-1a tests.  MariaDB's `UUID` type: 3-1a.
- How the describer spells `name` and derives `length` from the wire: 1-5b and 2-2.
- The lines of `tools/test-scopes.txt` for the generator's `MySql*` files: 1-5b.  Until then the files fall to `all`, which is safe.

## Left to the plan

The two nodes' tracking names; the examples' queries; `TestSidecars`' helper; the probe's caching case.

## Risks and checks first

- Read what 0-2 merged in the reader, writer, comparer and typer, the findings' table of read types, and 1-1b's ledger, before planning.
- Binding by a name without its `@` is not in 0-1b's list; 1-6 is the first to run it.
- **Off, a hand-written sidecar.**  Keyed as above, a `mysql` entry reads as today whenever the switch is off.  The `unreleased-off` cases of 1-1a, whose sidecars hold a type of `name` alone, must not change.

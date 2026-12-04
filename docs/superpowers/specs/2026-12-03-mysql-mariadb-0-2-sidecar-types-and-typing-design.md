# 0-2 - Generator: sidecar types and typing fail the build for a new engine

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 0.  **Needs:** nothing.  **Closes:** G4, G5, G6, G7, G8, G9, G10, G11, G15, and T7, T8, T9 on the tool's side ([audit](2026-12-03-mysql-mariadb/audit.md)).

## Goal

Adding a member to `DatabaseEngine`, or a record under `SidecarType`, cannot leave the sidecar's reader, writer or comparer, the typer, the describer revision or the type-map check on another engine's answer.  Each of those places fails the build (IDE0072 or IDE0010, errors under `TreatWarningsAsErrors`), or fails a test that reads the enum, until the new engine is named there.

The epic needs it because 1-1b adds two engines and 1-2 a third record, and today each would be read as a type "of an engine this version does not know", never be current, and be compared by name alone, with nothing failing.  The unit changes no behaviour: no generated file, sidecar or diagnostic differs, and no file under `src/SqlSource.Tool/` changes, since T7, T8 and T9 are this code seen from the tool.

## Today

Paths are under `src/SqlSource/`.

- **The records.**  `SidecarType` in `Snapshot/` is an abstract record with `PostgresType`, `SqlServerType` and `OtherEngineType` under it.  Nothing closes the set.
- **The reader.**  `SidecarTypeReader.Read(cursor, engine, orNull, isParameter)` switches on the entry's `engine` string: the two constants of `SidecarValues.Engine`, and `_ => ReadOther`.  The string is whatever the file holds, and the reader never throws (`Snapshot/Reading/AGENTS.md`).
- **The revision.**  `DescriberRevisions.Of(string engine)` switches on the same two names and gives `null` for any other, to `SidecarEntry.IsCurrentFor`, `SidecarFileChecks` and the tool's `SidecarOnDisk` and `EntryBuilder`.
- **The writer and the comparer.**  `SidecarWriter.WriteType` is a `switch (type)` whose `default:` writes the name alone.  `SidecarComparer.Type` compares name and bind name, then a tuple switch over the two records whose `_ => null` reports no facet.
- **The typer**, `Generation/Types/QueryTyper.cs`.  `Chosen` and `TypeOf` each `switch (type)` over the two records, with a `default:` that serves `OtherEngineType` and, in `TypeOf`, a null type: `SQLSRC246`.  `KeyOf` ends in `_ => type.Name`.  `DatabaseTypeOf` tests `type is SqlServerType` and casts the rest to `PostgresType`.  A usable entry's engine is its file's describable dialect (`SidecarChecker.CheckQueries`), so no `OtherEngineType` reaches the typer through the pipeline; `QueryTyperTests` hands it entries directly.
- **PostgreSQL's questions.**  `ModelReader.IsArrayType` and `QueryTyper.IsPostgisAtItsLeaf` answer `false` for a type that is not a `PostgresType`.
- **The type-map check.**  `SidecarChecker.HasTypeMap` is `dialect is SqlDialect.PostgreSql or SqlDialect.SqlServer`, asked after `SqlDescribableDialects.Contains`.  No dialect reaches its `SQLSRC243`; `SidecarTests.Run_EachDescribableDialect_IsNeverSqlsrc243` holds that for each dialect of `All`.
- **The describable dialects**, `Parsing/SqlDescribableDialects.cs`.  `All` is a literal pair.  `DialectOf` is a switch over `DatabaseEngine`, which the build flags.  `EngineOf` names every `SqlDialect`, and gives the six that cannot be described to PostgreSQL.  `SqlDescribableDialectsTests` holds the round trip from each engine.
- **`Snapshot/` uses nothing of `Settings/` or `Parsing/`** (`Snapshot/AGENTS.md`), so it cannot name `DatabaseEngine`.  `SidecarModelTests.Engine_Names_AreTheCanonicalNamesOfTheDialects` ties the two names to `SqlDialectName` by hand.
- **`DatabaseEnginesTests.All_OfTheEnum_RunsFromZeroWithNoGaps`** already holds the members contiguous from 0, for `PerEngine<T>`.

## Design

### Two closed sets in `Snapshot/`

A switch fails the build only over an enum, and the questions here have two keys: the reader and the revision are chosen by the engine's name, the writer, comparer and typer by the record.  The two stop being one set in 1-2, where two names share a record.  So the unit adds two enums, each in a file of its own in `Snapshot/`.

```csharp
internal enum SidecarEngine { Other, Postgres, SqlServer }

internal static class SidecarEngines
{
    public static SidecarEngine Of(string engine);
}

internal enum SidecarTypeShape { OtherEngine, Postgres, SqlServer }
```

- **`SidecarEngines.Of`** is the one place where a name with no arm has an answer: a string switch over the constants of `SidecarValues.Engine` whose discard gives `SidecarEngine.Other`.  It cannot throw, since the name comes from a file.  A test holds it to the constants.
- **`SidecarType` gains `internal abstract SidecarTypeShape Shape { get; }`**, which each record overrides with its constant.  A new record does not compile without one, and a new member is IDE0072 or IDE0010 at each switch below.  It is `internal` so that a record's `ToString` does not print it, and it has no field, so equality is unchanged.  It is no key of the format: nothing writes, reads or compares it.

Rejected: letting `Snapshot/` use `DatabaseEngine`, which breaks a settled rule and has no member for an engine this build does not know; a visitor on `SidecarType`, which puts an interface in four files for what one enum does; and type switches that end in a throw, which fail only when a test happens to pass the new record through that place.

### The reader and the revision

- `SidecarTypeReader.Read` keeps its signature and switches on `SidecarEngines.Of(engine)`: `Postgres` to `ReadPostgres`, `SqlServer` to `ReadSqlServer`, `Other` to `ReadOther`, and a discard that throws `UnexpectedEnumValueException`.  `SidecarReader` does not change.
- `DescriberRevisions.Of(string)` keeps its signature and its null, and switches the same way: the two constants, `Other => null`, and the throwing discard.  Its callers do not change.

The brief asks that these two "end in a throw for a value they do not name".  Over a string that is not possible: a hand-edited `"engine": "oracle"` would throw inside the compiler.  So the throw is for a value of the enum that no arm names, and `Other` is the named arm the brief keeps.

### The writer and the comparer

- `SidecarWriter.WriteType` tests null, then switches on `type.Shape`: `Postgres` and `SqlServer` cast and call `WritePostgres` and `WriteSqlServer`; `OtherEngine` writes the name, as the `default:` does today; `default:` throws.
- `SidecarComparer.Type` compares name and bind name as today.  When the two shapes differ it gives null, as the tuple switch does for a mixed pair.  Otherwise it switches on the shape: `Postgres`, `SqlServer`, `OtherEngine => null`, and the throwing discard.

### The typer

Each of the four places switches on `type.Shape`, keeps today's statements in its `Postgres` and `SqlServer` arms, names `OtherEngine`, and throws for anything else.

- **`Chosen`**: the `OtherEngine` arm is today's `default:`, the call of `TypeOf`.
- **`TypeOf`**: a null type is tested before the switch and gets the same `SQLSRC246` as the `OtherEngine` arm, through one shared statement.
- **`KeyOf`**: `OtherEngine => type.Name`.  The array test stays inside the `Postgres` arm.
- **`DatabaseTypeOf`**: the `SqlServer` arm is today's `if`, the `Postgres` arm today's remainder, and `OtherEngine` gives `new DatabaseType(null, false, false)`, what a type with no base map has.  No caller reaches that arm or `KeyOf`'s, since `Chosen` and `TypeOf` return first; they are named so that the switch is whole.

The assignments of `DatabaseEngine.PostgreSql` and `DatabaseEngine.SqlServer` inside the arms stay.  They are right while one record is one engine.

### PostgreSQL's questions (G15)

`ModelReader.IsArrayType` is renamed `IsPostgresArray`; `QueryTyper.IsPostgisAtItsLeaf` keeps its name, which already says whose question it is.  Each keeps its `SidecarType` parameter and its `PostgresType` test, and its comment says that `false` for another record is the answer and not a fallback: only Npgsql reads a database array as a C# array, and only PostgreSQL has PostGIS.  Neither becomes a switch over `Shape`: an engine without arrays should not have to answer, and one with arrays of its own adds its own question.

### The describable dialects and the type-map check (G10, G11)

- `SqlDescribableDialects.All` is built from the enum: `DialectOf` of each member of `DatabaseEngines.All`, in the enum's order, which is today's `postgres`, `mssql`.  `All` and `DialectOf` then cannot disagree.  `Contains`, `DialectOf` and every arm of `EngineOf` are unchanged; the tests hold `EngineOf` to be the inverse.
- `SidecarChecker.HasTypeMap` returns `SqlDescribableDialects.Contains(dialect)`.  The `SQLSRC243` branch after it, its descriptor and its section of the manual stay: no dialect reports it before or after.  Rejected: a switch over `DatabaseEngine` in the checker, which the build would flag but which is a list of its own, the thing the brief removes.

## Tests

New, in `tests/SqlSource.Tests/`:

- **`Snapshot/SidecarEnginesTests`**.
  - Each constant of `SidecarValues.Engine`, read by reflection as `SidecarSchemaTests` reads them, gives a member of its own that is not `Other`, and every member but `Other` is given by one constant (G7, G8).  Any other text, such as `"sqlite"`, `""` and `"Postgres"`, gives `Other`.
  - For each member of `DatabaseEngines.All`, the canonical name of `SqlDescribableDialects.DialectOf(engine)` is a constant of `SidecarValues.Engine`, and each constant is one engine's.  A new `DatabaseEngine` fails here until the sidecar knows its name, and then the build lists the reader and the revision (T7 to T9).  It replaces `Engine_Names_AreTheCanonicalNamesOfTheDialects`.
- **`Snapshot/SidecarTypeShapeTests`**.  A list of one instance of each record: their types are exactly the concrete subclasses of `SidecarType` in the generator's assembly, found by reflection, and their shapes are exactly the members of `SidecarTypeShape`, each once.  So a cast in an arm cannot meet another record (G4, G5, G6, G9).
- **`DescriberRevisionsTests`** gains: `Of` of each constant of `SidecarValues.Engine` is at least 1 (G8).
- **`QueryTyperTests`** gains two: a column of `OtherEngineType` is `SQLSRC246` with its name, and so is a parameter of `OtherEngineType` whose `-- param:` marker gives a C# type (the named arms of `TypeOf` and `Chosen`).
- **`SqlDescribableDialectsTests`** gains: `All.Select(EngineOf)` equals `DatabaseEngines.All`, in order (G11).  `All_Dialects_ArePostgresAndSqlServer` and the others stay as they are.

Held by the analyzers, with a one-line comment at the place that names the rule: `SidecarTypeReader.Read` and `DescriberRevisions.Of` (IDE0072), `SidecarWriter.WriteType` (IDE0010), `SidecarComparer.Type` (IDE0072), and `QueryTyper`'s `Chosen` and `TypeOf` (IDE0010), `KeyOf` and `DatabaseTypeOf` (IDE0072).

Already there, and unchanged:

- the tests of an unknown engine, which hold the named arms: `Write_TypeOfAnotherEngine_IsItsNameAlone`, `FindDifference_TypeOfAnotherEngine_IsComparedByItsName`, `IsCurrentFor_UnknownEngine_IsFalse`, `Read_EntryOfAnUnknownEngine_DoesNotWarn`, `Run_EntryOfAnUnknownEngine_GivesNoSqlsrc240`, and the `OtherEngineType` cases of `SidecarReaderTests`;
- `Run_EachDescribableDialect_IsNeverSqlsrc243`, which holds G10 for whatever `All` holds;
- the contiguity test the brief asks for, named under "Today".

G15 changes no arm, so it has nothing to go back to: the name holds it.

**Byte-identical**: every file under `tests/SqlSource.Tests/Generator/Golden/`, which `QueryMethodCorpusTests` checks on both Roslyns; `tests/SqlSource.Tests/Snapshot/Examples/`; `tests/SqlSource.Tool.Tests/Fixtures/`; every `.sql.json` under `examples/` and `tests/DatabaseTests/`.  `SidecarReaderAllocationTests` keeps its budget.

## Documents

- **`docs/architecture/generator.md`**:
  - "Snapshot" and "Reading a sidecar": the two enums, who switches on which, and that `SidecarEngines.Of` is the one fallback.
  - "Sidecars", item 1: what `HasTypeMap` reads.  "Types": the typer switches on the type's shape.
  - "Adding a database engine", steps 2 and 3: `All` follows the enum; `HasTypeMap` is no step; the sidecar needs the name in `SidecarValues.Engine`, the member of `SidecarEngine` with its arm of `SidecarEngines.Of`, and, for a new record, the member of `SidecarTypeShape`.  The sentences that say what happens "otherwise" go.
  - The same recipe gains one step, "What no switch reaches", with the manual steps the audit found:
    - the schema's `engine` list, its `if`/`then` and its `$defs`, with an example beside the others (G19);
    - the one key grammar of `ColumnTypeKey` and `TypeKeyText`, and that `TypeKeys` reads a settings file's `typeOverrides` for every engine, so a new engine widens the valid keys (G20);
    - that a `-- type-override:` marker of a newly describable dialect leaves PostgreSQL's key rules, which a user sees;
    - `PropertyNames.FromTable` for a table with no schema (G14), and the two questions of G15;
    - the text that `ListSqlWriter` and `BatchWriter` emit for every engine (G18);
    - the diagnostics and help text that name an engine or a driver;
    - that a new member goes last in the enum.
  - The pair-shaped signatures are 0-3's to add.
- **`src/SqlSource/Snapshot/AGENTS.md`**: one rule, that a record under `SidecarType` has a `Shape` of its own and an engine's name a member of `SidecarEngine`; the sentence on the test that holds the names names the new one.
- **`src/SqlSource/Parsing/AGENTS.md`**: `All` is one dialect for each `DatabaseEngine`.
- **The outline**: the row of 0-2 becomes `done`.

`docs/architecture/sidecar-format.md` stays true as written, and nothing under `site/` changes.

## Out of scope

- The build property that `All` answers through: 1-1a.  The two members and names, and the move of the two dialects out of `EngineOf`'s shared arm: 1-1b.
- The third record, its shape and arms, the schema (G19), and the engine that the typer's arms assign once one record serves two engines: 1-2.
- The type keys (G20): 3-1b.  `PropertyNames.FromTable` (G14): 3-8.  `ConstantOf` of `DescriberRevisionGuardTests`: 0-4b.
- The tests of one record inside one engine's own code, which ask nothing of another engine: `PostgresType` in `PostgresParameterBinder` and the tool's `PostgresErrors`; `SqlServerType` in `SqlServerParameterBinder` (`bound.Described is not SqlServerType`) and the tool's `SqlServerSession.Builders.cs` (`parameter.Type as SqlServerType`).

## Left to the plan

- The file names of the two enums, the wording of the comments that name the analyzers, and the order of the members after the first.
- How `TypeOf` shares the `SQLSRC246` statement between null and `OtherEngine`.
- Whether the tests of `SidecarEngines` are a class of their own or join `SidecarModelTests`.

## Risks and checks first

- **The analyzers.**  Confirm, by leaving an arm out, that IDE0010 reports a `switch` statement over `type.Shape` and IDE0072 a switch expression over `SidecarEngines.Of(...)`.  If IDE0010 does not report a statement, write that place as an expression.
- **The records.**  `Sidecar_SameValuesInSeparateInstances_AreEqual` passes unchanged, and a `PostgresType`'s `ToString` does not name `Shape`.
- **Other branches on the records.**  Search `src/` again for `is PostgresType`, `is SqlServerType`, `is not`, `as` and their `case` forms; at `4f58251a` they are the places above and the four files of one engine's own code that "Out of scope" names.  Any other is a place this unit must close.
- **A hot path.**  The reader and the typer run on every edit: the pull request states time and allocation before and after, as `src/SqlSource/AGENTS.md` asks.

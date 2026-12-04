# 0-3 - Generator: methods, converters, parsing and connections ask the engine

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 0.  **Needs:** 0-2, 0-4a.  **Closes:** G1, G2, G3 (the shape, not MySQL's row), G12, G13, G16, G17 ([audit](2026-12-03-mysql-mariadb/audit.md)).

## Goal

Seven places in the generator answer "SQL Server, or else PostgreSQL" with an `if`, a literal mask or a text match.  When this is done each asks a switch over `DatabaseEngine`, or a rule that every dialect states, so that a third engine fails the build there or gets a row of its own.  After 0-2 and this unit, no line under `src/` compares a value with one member of `DatabaseEngine` or `SqlDialect` outside the two files that hold the dialects' names and rules, and a test keeps it so.

Nothing a user can see changes: generated code and diagnostics are the same for both engines.

## Today

Paths are under `src/SqlSource/`.

- **G1.**  `MethodPlanner.CollectionMethodOf` tests `method.Engine == DatabaseEngine.PostgreSql && transaction is ReadUncommitted or Snapshot`, and builds `SQLSRC297` with the literal `"PostgreSQL"` and a level that is `"snapshot"` or else `"read-uncommitted"`.  `DatabaseEngineExtensions.DatabaseName` already gives the name.
- **G2.**  `MethodPlanner.ServedConverters` caches the converters that serve a target in three fields, chosen by `if SqlServer`, then `NpgsqlBefore10`, else `_npgsql10`.
- **G12.**  `ConverterTargets` is a `[Flags]` enum: `SqlServer`, `NpgsqlBefore10`, `Npgsql10`, and the composites `PostgreSql` and `All`, which nothing under `src/` reads.  `ConverterTargetsExtensions.Of(engine, npgsqlAtLeast10)` gives a query's one target.  `JsonConversions` and `NodaTimeConversions` build each `LibraryScope` from a literal mask.
- **G3.**  `ConnectionResolver.DriverEngineOf` gives `DatabaseEngine?` from two literal prefixes.  The candidate check in `ConnectionResolver.Resolving.cs` reports `SQLSRC033` for another engine's driver, and `IsForDatabase` in `ConnectionResolver.SharedTiers.cs` takes a shared mark of no driver or of the database's.
- **G13.**  `SqlFileParser.BuildQuery` reads where each list stands only when `rules.Dialect == SqlDialect.SqlServer`.  Places that were read mean two things: `SqlListSegments.Split` writes a list that no `NOT` reaches empty as one `NULL` (`SqlSegment.EmptyIsNull`), and `FindRefusedEmptyLists` gives `SQLSRC127`.  `SqlParameterList` warns of a second spelling (`SQLSRC121`) under the same comparison, in `Create` and in `CheckDefaults`.  The rules of a dialect are `init` properties of `SqlDialectRules`, each with a default.  0-4a, which this unit builds on, adds `Options` and `Choice` to `SqlDialectRules`, through its private constructors and `CreateMySqlFamily`; this unit adds `SqlParameterRules` on top of that.
- **G16.**  `QueryMethodLocals` takes a value local for a not-null column whose `MethodColumn.ReadText` equals `RowReaderWriter.VectorType`, SqlClient's `SqlVector<float>`, whatever the engine, and `RowReaderWriter.AppendVectorChecks` refuses its `IsNull`.
- **G17.**  `ExecutionCapabilityRules.Of` gives a method its flags by one switch over the engine.  `ExecutionCapabilityWriter` writes each flag's statements and never asks the engine, but two bodies are one engine's: `AppendFailedCommandSearch` names Npgsql's types, and the isolation read and restore hold T-SQL.  `Generation/Emitting/QueryMethods/AGENTS.md` has a phase file ask a flag, never the engine.

## Design

### Isolation levels (G1)

`DatabaseEngineExtensions` gains a switch that names each engine.

```csharp
public static bool RefusesIsolation(this DatabaseEngine engine, TransactionMode mode);
```

PostgreSQL's arm is today's test, and SQL Server's is `false`.  `CollectionMethodOf` asks it, names the database with `method.Engine.DatabaseName()`, and names the level by the word of the `transaction` parameter at the mode's number, not by a choice of two.  It is not a member of `ExecutionCapabilityRules`, which runs in the output step: the refusal is a problem of the plan.

### Converter targets (G2, G12)

- **Every bit is in an engine's set.**  `ConverterTargetsExtensions.AllOf(DatabaseEngine)` is a switch that gives every target of an engine: `NpgsqlBefore10 | Npgsql10`, and `SqlServer`.  `ConverterTargetsExtensions.All` is their union over `DatabaseEngines.All`.  The members `PostgreSql` and `All` leave the enum, so every member but `None` is one bit.  Two engines may hold the same bit, as the two of one driver will: nothing here asks a bit for its one engine.
- **A library states its scope for each engine.**  `LibraryScope` gains a factory, and each scope of `JsonConversions` and `NodaTimeConversions` is built by a switch over the engine that ends in the usual throw.

  ```csharp
  public static LibraryScope Of(SqlLibrary library, Func<DatabaseEngine, ConverterTargets> served);
  ```

  It gives the union of `served` over `DatabaseEngines.All`.  An engine that a library serves whole answers `AllOf(engine)`; one it does not serve answers `None`; the JSON nodes answer `NpgsqlBefore10` for PostgreSQL.  The masks are today's.
- **The cache is keyed by the target's bit.**  `ConverterTargetsExtensions.SlotOf(target)` gives the number of the bit of a value that is exactly one bit of `All`, and throws `UnexpectedEnumValueException` for any other; `SlotCount` is one more than the highest.  `ServedConverters` holds one array of `SlotCount` lists, made at the first target asked of a slice that has a library's edge.  A new target has its slot with no edit.

Rejected: a second, plain enum of single targets that IDE0072 could read.  `src/AGENTS.md` has a `[Flags]` enum tested by bit, the brief asks for scopes "built from the engines", and each bit the epic adds comes with an engine, which the switches catch.  A test catches a bit that no engine's arm holds.

### The engines of a driver (G3)

- `DatabaseEngineExtensions.DriverNamespace(this DatabaseEngine)` is a switch that returns `string?` and gives `Npgsql` and `Microsoft.Data.SqlClient`.  Null is an engine whose driver's types are not yet known to the resolver, which no engine is today.  It is not `DriverName`: a package's name and its namespace are two facts.
- `ConnectionResolver.DriverEngineOf(string declaredTypeName)` returns `MethodEngines`: the union of `ToMethodEngines()` of each engine of `DatabaseEngines.All` whose namespace is not null and starts the name, followed by a dot, compared ordinally and with no string made.  `MethodEngines.None` is a type of no driver.  It becomes `internal` for its test and keeps its name.
- The candidate check refuses when `engines != MethodEngines.None && (engines & database.Engine.ToMethodEngines()) == 0`.  `IsForDatabase` accepts when `engines == MethodEngines.None || (engines & database.Engine.ToMethodEngines()) != 0`.

A loop over the engines, not a list of prefixes: a new engine is IDE0072 at `DriverNamespace`, and two engines that give one namespace make a set by themselves.

### What a dialect's engine does with lists and spellings (G13)

A new record struct in `Parsing/`, which every construction of `SqlDialectRules` must pass:

```csharp
internal readonly record struct SqlParameterRules(
    bool EmptyListIsNull,
    bool RestrictsNegatedLists,
    bool WarnsOfParameterSpellings
);
```

- Both private constructors of `SqlDialectRules`, as 0-4a leaves them, take it first, the copy with a server's version copies it, and the three are get-only properties of the rules.  Rejected: three more `init` properties, since one that defaults to `false` is "SQL Server, or else the rest" again; and `required`, whose polyfills `InternalsVisibleTo` would show to every test project.
- `EmptyListIsNull`: a list that no `NOT` reaches is written empty as one `NULL`.  `RestrictsNegatedLists`: a list that a `NOT` reaches may not stand inside an aggregate, a `GROUP BY` or an `OUTPUT` clause (`SQLSRC127`).  `WarnsOfParameterSpellings`: `SQLSRC121`.  SQL Server passes three `true`; every other dialect, MySQL and MariaDB under each set of options included, passes three `false`, written out with the arguments' names.
- `SqlFileParser` reads places when either of the first two holds.  `SqlListSegments.Split` gains `bool emptyListIsNull` and no longer infers it from places having been read.  `FindRefusedEmptyLists` runs under `RestrictsNegatedLists`.  `SqlParameterList` asks `WarnsOfParameterSpellings` in both places.
- The reader of places, `SqlListUses.Places`, knows T-SQL's aggregates and `OUTPUT` alone, and the comment of `RestrictsNegatedLists` says so: an engine that refuses a subquery elsewhere needs its words there too.

Places get two properties, not one, because the brief names both and they can differ: an engine may want the `NULL` form and refuse a subquery nowhere.

### The driver's null value (G16)

```csharp
// RowReaderWriter
internal static string? NullValueTypeOf(DatabaseEngine engine);
```

A switch: SQL Server gives `VectorType`, PostgreSQL null, since Npgsql throws on a `NULL` for every type it reads.  `QueryMethodWriter` passes it to `QueryMethodLocals`, whose constructor gains `string? nullValueType` and takes a value local only for a not-null column read as that type.  The engine says which read type has a null of its own, and the column is found by its read type, which is the fact the check is about.  Rejected: a mark carried from the type map through `PropertyType`, which changes the pipeline's records and what `ModelCollector.FindDifference` compares, for one row of one map.

### Capabilities (G17)

A flag stays a behaviour.  Where its statements are one engine's, the writer takes them from a switch over `context.Method.Engine`, in which an engine whose row never gives the flag has an arm that throws.  A row then cannot emit another engine's code, and the build asks each new engine at each such body.

| Flag | What its body names | Decision |
|----|----|----|
| `RefusesCompletedTransaction` | `DbTransaction.Connection` | Stays |
| `DrainsLaterResults` | `NextResult` | Stays |
| `ChecksRollbackAtRead` | `DbException`, the transaction's `Connection` | Stays |
| `DrainsWhenLeftAtARow` | `NextResult` | Stays |
| `ChecksRollbackAfterDatabaseError` | `DbException`, the transaction's `Connection` | Stays |
| `FindsFailedItemByCompletion` | `Npgsql.PostgresException`, `NpgsqlBatchCommand`, `StatementType` | Takes the engine |
| `ChecksResultSetsMatchItems` | `FieldCount`, `NextResult` | Stays |
| `RestoresSessionIsolation` | `sys.dm_exec_sessions`, `@@SPID`, T-SQL's `SET` | Takes the engine |

- **`FindsFailedItemByCompletion`.**  `AppendFailedCommandSearch` switches on the engine: PostgreSQL calls today's body, moved to a private method named for Npgsql; SQL Server throws.
- **`RestoresSessionIsolation`.**  One private switch gives an engine's query of the level, as a number, and the statement that sets each number back; `AppendIsolationLevelRead` and `AppendIsolationLevelRestore` take them from it.  SQL Server's arm is today's `ReadIsolationLevel` and `RestoredLevels`, the latter holding each whole statement; PostgreSQL throws.  The emitted text is the same.
- **The six that stay** name no driver's type and no SQL.  Three rest on a driver that leaves a completed transaction's `Connection` null, and the comment of each in `ExecutionCapabilities` gains that condition, which a row must meet to use it.

Rejected: renaming the two for their engines.  The phases (`BatchWriter`, `CommandWriter`, `BatchLocals`, `BatchRowsWriter`) would ask a flag named for an engine, and the next engine with the same need would add a second flag and a second test at each point.

### The pair-shaped signatures

The probe tuple of `SqlSourceGenerator`, `DriverProbes.Of`, `MethodDrivers.Of`, `TypeDiagnostics.Diagnose` and `ConverterTargetsExtensions.Of(engine, npgsqlAtLeast10)` stay as they are, as the brief says.

## Tests

New or changed, in `tests/SqlSource.Tests/` unless said:

- **G1.**  `DatabaseEngineExtensionsTests`: `RefusesIsolation` for every engine and mode.  `Run_TransactionNotOnPostgres_IsSqlsrc297AndKeepsTheQueryMethod` of `CollectionMethodTests` passes unchanged, which holds the message.
- **G2, G12.**  `ConverterTargetsTests`: `AllOf` of each engine; every member of the enum but `None` is one bit of `All`, so in at least one engine's set, with no test that two engines' sets are apart; `Of(engine, x)` is one bit of `AllOf(engine)`; `SlotOf` is distinct for each bit, and throws for `None`, two bits and a bit outside `All`.  `ConverterSetTests` uses the derived `All`.  `LibraryConvertersTests` passes unchanged, which holds each mask.  A driver test, unless one exists: one type holds a SQL Server and a PostgreSQL query, each reading a `JsonElement` with the JSON library on, and only the SQL Server method converts.
- **G3.**  `DatabaseEngineExtensionsTests`: `DriverNamespace`.  `ConnectionResolverTests`: for each engine of `DatabaseEngines.All` whose namespace is not null, `DriverEngineOf` of a type in it holds that engine's flag; `System.Data.Common.DbConnection` and `NpgsqlX.Y` are `None`.  The `SQLSRC033` and tier tests pass unchanged.
- **G13.**  `SqlDialectRulesTests`: the three properties for every dialect and set of options, a row each.  `SqlListSegmentsTests`: places read with `emptyListIsNull: false` keep the subquery form.  `SqlListPlacesTests`, `SqlFileParserParameterTests` and `FileDiagnosticsTests` pass unchanged.
- **G16.**  `RowReaderWriter.NullValueTypeOf` for each engine; `QueryMethodLocalsTests`: no value local without the type.
- **G17.**  `ExecutionCapabilityWriterTests`: for each engine, every flag that `ExecutionCapabilityRules.Of` gives a method of it is written without a throw; each of the two bodies throws for the engine whose row never gives its flag.
- **G1, G13, and the rule itself.**  The test of raw comparisons, below.

Held by IDE0072, or IDE0010 for a statement, with a comment at the place: `RefusesIsolation`, `AllOf`, each library's scope, `DriverNamespace`, `NullValueTypeOf` and the two switches of the writer.

### The test of raw comparisons

`tests/SqlSource.Repository.Tests/EngineComparisonTests.cs`, beside `TestLayoutTests.cs`.  That project already references `Microsoft.CodeAnalysis.CSharp`, as `AllocationSqlTests` uses it.

- **It reads syntax, not text.**  Each file is parsed with `CSharpSyntaxTree.ParseText` at `LanguageVersion.Preview`, with no compilation and no semantic model.  A comment or a string literal is trivia or a token, never a node, so neither can match.
- **A member** is a `MemberAccessExpressionSyntax` whose left side, or the rightmost name of it, is the identifier `DatabaseEngine` or `SqlDialect`: `DatabaseEngine.SqlServer`, `Settings.DatabaseEngine.SqlServer`.
- **A comparison** is one of two nodes:
  - a `BinaryExpressionSyntax` of kind `EqualsExpression` or `NotEqualsExpression` with a member as either operand, parentheses removed: `x == DatabaseEngine.A`, `SqlDialect.A != x`;
  - an `IsPatternExpressionSyntax` whose pattern has a member anywhere among its descendants: `x is SqlDialect.A`, `x is not SqlDialect.A`, `x is SqlDialect.A or SqlDialect.B`, `x is not (SqlDialect.A or SqlDialect.B)`, `x is { Dialect: SqlDialect.A }`.
- **A `switch` is not a comparison.**  The pattern of a switch expression's arm and the label of a `case` are neither node, so they never match.  A `when` clause that holds one of the two nodes does match, since it is a comparison.
- **It covers** every `.cs` file under `src/SqlSource/` and `src/SqlSource.Tool/`, but those in a `bin` or `obj` folder.  The tool has none today, and is covered so that the family's describer cannot gain one.
- **Two files are exempt, whole**: `src/SqlSource/Parsing/SqlDialectRules.cs` and `src/SqlSource/Parsing/SqlDialectName.cs`.  They are the table of the dialects' rules and names, and each comparison in them tells MySQL and MariaDB, the only dialects with options and a server's version, from the rest: `For`, the reader of a versioned comment, `OptionsOf` and `TakesVersion`.  No count is held for them: 0-4a changes those files, and a pinned number would fail for a reason that is not this rule.
- **Two facts.**  `Source_OfTheGeneratorAndTheTool_ComparesNoEngineOrDialectOutsideASwitch` fails with each match as `path(line): text`.  `Find_EachShape_IsMatchedAndASwitchIsNot` gives the same finder a text of each shape above, which each match once, and a text with a switch expression's arm, a `case` label, a comment and a string literal of the same words, which match nothing.

**Byte-identical**: every file under `tests/SqlSource.Tests/Generator/Golden/`, on both Roslyns; the templater's corpus, which `TemplatingCorpusTests` checks.  `SqlFileParserAllocationTests` keeps its budgets.

## Documents

- **`docs/architecture/generator.md`**:
  - "Converters": targets by engine, the scopes' switches, the derived `All`.
  - "Parameters": the three rules in place of "for `SqlDialect.SqlServer` only".  "Lexemes and the rules of a dialect" names them.
  - "Query methods": the repository's connection (a driver's set of engines), the capabilities (that the writer asks the engine for a body, and which two), steps 4 and 6 of a collection method, "Reading a row", and `SQLSRC297`.
  - "Adding a database engine": step 1 lists the new switches; step 2 the dialect's `SqlParameterRules`; step 6 says that a behaviour whose statements differ takes its arm in the writer, in place of "named for the behaviour, not the engine"; and the pair-shaped signatures join the manual steps that 0-2 added.
- **`src/SqlSource/Generation/Emitting/QueryMethods/AGENTS.md`**: `ExecutionCapabilityWriter`, for a body that differs by engine, and `QueryMethodWriter`, for `RowReaderWriter.NullValueTypeOf`, join the files that may name the engine.  The comments of `ExecutionCapabilities` and `ExecutionCapabilityRules` say the same.
- **`src/SqlSource/Parsing/AGENTS.md`**: one rule, that a rule of the parser that differs by engine is a member of `SqlParameterRules`.
- **`src/AGENTS.md`**: the rule on engine decisions names the test.
- **The outline**: the row of 0-3 becomes `done`.  The pull request lists the table of flags.

Nothing under `site/`: `SQLSRC121`, `SQLSRC127` and `SQLSRC297` read as before.

## Out of scope

- The family's rows of every switch here, its bit of `ConverterTargets`, its null `DriverNamespace` until 3-5, and the two bits of `MethodEngines`: 1-1b.
- MySQL's and MariaDB's `SqlParameterRules`, which this unit writes as today's three `false`: 3-2 decides them, from what 0-1b finds for G18.  Nothing fails while they are undecided, so 1-1b lists them in the outline's "Stubbed arms" as an arm that 3-2 decides; this unit writes no row of that table.
- Whether the family restores the session's level, and how it finds a failed item: 3-3 and 3-4, from the findings of 0-1b.
- The driver's diagnostic and floor: 3-5.  The libraries' scopes for the family: 3-6.
- Widening the pair-shaped signatures: 1-2.

## Left to the plan

- The names of the private methods and of the exception an arm throws for a flag its engine never has.
- How the level's word is read from the `transaction` parameter's definition.
- The names of the two fields of `JsonConversions`' scopes.

## Risks and checks first

- **0-2 is in.**  `SidecarChecker.HasTypeMap` still compares two dialects until it is; the test that reads `src/` fails on it.
- **0-4a is in.**  It changes the private constructors of `SqlDialectRules`, `CreateMySqlFamily`, `SqlDialectRulesTests` and `src/SqlSource/Parsing/AGENTS.md`.  Read them as it left them before planning: the argument, the rows of the test and the rule in the `AGENTS.md` are added to that text, not to today's.
- **IDE0072 in a lambda** of a static field's initializer: confirm it reports a missing arm there.  If not, a library's scope is a static method.
- **A PostgreSQL column that a user's override reads as `SqlVector<float>`** loses its value local.  Npgsql cannot read that type, so no such method runs; confirm no test or golden file holds one.
- **`ServedConverters` allocates one small array** for a type with a library's edge, where it held three fields.  The parser and the planner are hot paths: the pull request states time and allocation before and after.

# 0-3 - Methods, converters, parsing and connections ask the engine: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Spec:** [`2026-12-03-mysql-mariadb-0-3-engine-keyed-rules-design.md`](../specs/2026-12-03-mysql-mariadb-0-3-engine-keyed-rules-design.md).  **Closes:** G1, G2, G3 (the shape), G12, G13, G16, G17.

**Goal:** the seven places that answer "SQL Server, or else PostgreSQL" ask a switch over `DatabaseEngine` or a rule every dialect states, and a test fails on a new raw comparison with one member of `DatabaseEngine` or `SqlDialect`.

**Architecture:** switches over `DatabaseEngine` in `DatabaseEngineExtensions`, `ConverterTargetsExtensions`, `RowReaderWriter` and `ExecutionCapabilityWriter`; a `SqlParameterRules` record struct that every `SqlDialectRules` is built with; a Roslyn syntax test in `tests/SqlSource.Repository.Tests`.  Nothing a user sees changes.

**Tech stack:** C# (`netstandard2.0` generator), xUnit and Shouldly, `Microsoft.CodeAnalysis.CSharp` syntax trees.

**Checked against the code on 2026-12-04 (`main` at `2bf79171`, 0-2 and 0-4a merged).**  Every place the spec names is as it describes.  0-4a left `SqlDialectRules` with two private constructors, `(params (char, QuoteReader)[])` and `(char, (char, QuoteReader)[])`, plus the copy that adds a server's version, and `Options` set by `CreateMySqlFamily`; `SqlParameterRules` is added to that text.  0-2's `SidecarChecker.HasTypeMap` already asks `SqlDescribableDialects.Contains`.  A scan of `src/SqlSource/` and `src/SqlSource.Tool/` finds exactly the four comparisons the spec names outside the two exempt files: `MethodPlanner.cs` (G1), `SqlFileParser.cs` and `SqlParameterList.cs` twice (G13).

## Global constraints

- Generated code, diagnostics and their messages are byte-identical for both engines: nothing under `tests/SqlSource.Tests/Generator/Golden/`, no `.sql.json`, no tool fixture and no templater corpus file changes.
- `SqlFileParserAllocationTests` keeps its budgets.  `src/SqlSource/` is `netstandard2.0`: no new package, no `required` member.
- Every switch over an enum names every member and ends in `_ => throw UnexpectedEnumValueException.Of(value)` (expression) or `default: throw UnexpectedEnumValueException.Of(value);` (statement), per `src/AGENTS.md`.  Each new switch carries a comment that IDE0072 (or IDE0010) holds it.
- Nothing under `site/`, `examples/` or the two packed readmes.  MySQL's and MariaDB's `SqlParameterRules` are three `false`, written with the arguments' names.
- The code lands in one commit, after `./format.sh` and `./pre-commit-validation.sh` pass on the whole change, as 0-4a's did: every commit must pass the script, and the script starts every engine's container tests for a change to the generator.  Implementers run the tests that cover what they changed and do not commit.

## Choices the spec left to the plan

- **The arm that throws for a flag an engine never has**: `throw NeverGiven(ExecutionCapabilities flag, DatabaseEngine engine)`, a private static in `ExecutionCapabilityWriter` returning `InvalidOperationException` with the message `"{flag} is never given to a method of {engine}."`.  Not `UnexpectedEnumValueException`: the engine is a member the switch names.
- **Private methods of the writer**: `AppendNpgsqlFailedCommandSearch` (today's body, moved) and `SessionIsolationOf(DatabaseEngine)`, which returns `(string Read, (string Label, string Statement)[] Restores)`.  SQL Server's `Restores` hold whole statements: `("case 1", "SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;")` and so on, `default` last.
- **The level's word in `SQLSRC297`**: `GeneratorParameterList.Find(GeneratorParameters.Transaction).Words[(int)transaction]`, since `TransactionMode` is in the order of the parameter's words.
- **The scopes of `JsonConversions`**: fields `ElementScope` (today's `SqlServerOnly`, the element's and the document's edges) and `NodeScope` (today's `NodeTargets`), each built by `LibraryScope.Of` from a private static method (`ElementTargets`, `NodeTargets`), and `NodaTimeConversions.Scope` from `Targets`.  Static methods, not lambdas in a field initializer, so IDE0072 surely reaches the switch and the spec's risk about lambdas does not arise.
- **Hot path figures**: a measuring harness kept out of the repository, at `$SCRATCH/HotPathMeasurement.cs` (the session's scratchpad), dropped into `tests/SqlSource.Tests/` only while it runs, in `Release`: best of five rounds of a `Stopwatch` loop, with `GC.GetAllocatedBytesForCurrentThread`, of (a) `SqlFileParser` parsing a SQL Server file and a PostgreSQL file of 50 queries with a list parameter each, and (b) `MethodPlanner.Plan` of the `MethodsInput` that a generator run of one type with a SQL Server and a PostgreSQL query reading `JsonElement`, JSON library on, gives, read with `StepOutputs` from the `MethodsInput` tracking name.  Run once before task 1 and once after task 6.

## Review focus

1. A type whose queries are on two targets with a library edge: each target's slot holds its own list, and the second target asked does not get the first's (task 2's driver test).
2. A type name that a namespace only prefixes: `Npgsql` with no dot, `NpgsqlX.Y`, `Microsoft.Data.SqlClientX.Y` are no driver's (task 1).
3. A `mysql` file with a list that a `NOT` reaches inside an aggregate: no `SQLSRC127`, and the list keeps the subquery form (task 3).
4. A `SqlDialectRules` with a server's version keeps its source's `SqlParameterRules` (task 3).
5. A repository's collection method on SQL Server with `transaction=on` still restores the level with the same text (task 4, golden files).

---

### Task 0: Baseline figures

- [ ] Write `$SCRATCH/HotPathMeasurement.cs` as above, copy it to `tests/SqlSource.Tests/HotPathMeasurement.cs`, run it in `Release` (`dotnet test tests/SqlSource.Tests -c Release --filter FullyQualifiedName~HotPathMeasurement --logger "console;verbosity=detailed"`), record the figures in `$SCRATCH/hot-path-before.txt`, and delete the copy from the repository.  `git status` shows only the plan.

### Task 1: Isolation levels and the engines of a driver (G1, G3)

**Files:** modify `src/SqlSource/Generation/Methods/DatabaseEngineExtensions.cs`, `src/SqlSource/Generation/Methods/MethodPlanner.cs` (`CollectionMethodOf`), `src/SqlSource/Generation/Repositories/ConnectionResolver.Resolving.cs`, `ConnectionResolver.SharedTiers.cs`.  Tests: `tests/SqlSource.Tests/Generation/Methods/DatabaseEngineExtensionsTests.cs`, `tests/SqlSource.Tests/Generation/Repositories/ConnectionResolverTests.cs`.

**Produces:** `bool RefusesIsolation(this DatabaseEngine engine, TransactionMode mode)`; `string? DriverNamespace(this DatabaseEngine engine)`; `internal static MethodEngines ConnectionResolver.DriverEngineOf(string declaredTypeName)`.

- [ ] Tests first.  `RefusesIsolation`: a theory over every `DatabaseEngine` × every `TransactionMode` (data from `DatabaseEngines.All` and `Enum.GetValues`), true exactly for PostgreSQL with `ReadUncommitted` or `Snapshot`.  `DriverNamespace`: `PostgreSql` → `"Npgsql"`, `SqlServer` → `"Microsoft.Data.SqlClient"`.  `DriverEngineOf`: for each engine of `DatabaseEngines.All` with a namespace, `DriverEngineOf(ns + ".SomeConnection")` holds `engine.ToMethodEngines()`; `"System.Data.Common.DbConnection"`, `"Npgsql"`, `"NpgsqlX.Y"` and `"Microsoft.Data.SqlClientX.Y"` give `MethodEngines.None`.  Run them; they fail to compile.
- [ ] `RefusesIsolation`: PostgreSQL's arm is `mode is TransactionMode.ReadUncommitted or TransactionMode.Snapshot`, SQL Server's `false`.  `DriverNamespace`: a switch, `string?`, its doc saying that null is an engine whose driver's types the resolver does not know yet, and that it is not `DriverName`.
- [ ] `CollectionMethodOf` asks `method.Engine.RefusesIsolation(transaction)`, and the message's arguments are the level's word (see "Choices") and `method.Engine.DatabaseName()`.  `CollectionMethodTests.Run_TransactionNotOnPostgres_IsSqlsrc297AndKeepsTheQueryMethod` passes unchanged.
- [ ] `DriverEngineOf` returns the union over `DatabaseEngines.All` of `ToMethodEngines()` of each engine whose namespace is not null and is followed by `.` at the start of the name: `name.Length > ns.Length && name[ns.Length] == '.' && string.CompareOrdinal(name, 0, ns, 0, ns.Length) == 0`, no string made.  The candidate check refuses (`SQLSRC033`) when `engines != MethodEngines.None && (engines & database.Engine.ToMethodEngines()) == 0`; `IsForDatabase` accepts when `engines == MethodEngines.None || (engines & database.Engine.ToMethodEngines()) != 0`.  Comments updated.
- [ ] Run `dotnet test tests/SqlSource.Tests --filter "FullyQualifiedName~DatabaseEngineExtensions|FullyQualifiedName~ConnectionResolver|FullyQualifiedName~CollectionMethod|FullyQualifiedName~Repository|FullyQualifiedName~GlobalConnection"`: all pass.

### Task 2: Converter targets by engine (G2, G12)

**Files:** modify `src/SqlSource/Generation/Converters/ConverterTargets.cs`, `LibraryScope.cs`, `JsonConversions.cs`, `NodaTimeConversions.cs`, `src/SqlSource/Generation/Methods/MethodPlanner.cs` (`ServedConverters`).  Tests: `tests/SqlSource.Tests/Generation/Converters/ConverterTargetsTests.cs`, `ConverterSetTests.cs`, a driver test in `tests/SqlSource.Tests/Generator/LibraryConversionTests.cs` unless one there already holds the case.

**Produces:** `ConverterTargets AllOf(DatabaseEngine)`, `ConverterTargets All { get; }`, `int SlotOf(ConverterTargets)`, `int SlotCount { get; }` on `ConverterTargetsExtensions`; `static LibraryScope LibraryScope.Of(SqlLibrary library, Func<DatabaseEngine, ConverterTargets> served)`.  The enum loses `PostgreSql` and `All`.

- [ ] Tests first, in `ConverterTargetsTests`: `AllOf(PostgreSql) == NpgsqlBefore10 | Npgsql10`, `AllOf(SqlServer) == SqlServer`; every member of `ConverterTargets` but `None` is one bit and `(member & All) == member`, so in some engine's `AllOf`; for each engine and each bool `x`, `Of(engine, x)` is one bit and inside `AllOf(engine)`; `SlotOf` is distinct for every member but `None` and below `SlotCount`; `SlotOf` throws `UnexpectedEnumValueException` for `None`, `SqlServer | Npgsql10` and `(ConverterTargets)(1 << 30)`.  `LibraryScope.Of` gives the union of `served` over the engines (a test with a lambda that gives `AllOf(engine)` gives `All`).  `ConverterSetTests` line 200 uses `ConverterTargetsExtensions.All`.  The driver test: one type, a `mssql` query and a `postgres` query each reading a `jsonb`/`nvarchar(max)` column overridden to `System.Text.Json.JsonElement`, JSON library on, Npgsql below 10: the SQL Server method calls `JsonConversions`, the PostgreSQL method reads `GetFieldValue<global::System.Text.Json.JsonElement>` with no converter (follow the existing tests' helpers for each half).
- [ ] Implement.  `AllOf`, `SlotOf` and `LibraryScope.Of` as the spec says; `All` and `SlotCount` computed once into static readonly fields.  Masks are today's: element and document scope `SqlServer` only, nodes `SqlServer | NpgsqlBefore10`, NodaTime `SqlServer`; PostgreSQL's arm of a scope that serves no PostgreSQL answers `ConverterTargets.None`, of one served whole `AllOf(engine)`.
- [ ] `ServedConverters` holds `EquatableArray<Converter>?[]? _slots`, made with `SlotCount` entries at the first target asked when the slice has a library edge; `Of` returns `_slots[SlotOf(target)] ??= Serving(all, target)`.  Its comment no longer says "at most three".
- [ ] Run `dotnet test tests/SqlSource.Tests --filter "FullyQualifiedName~Converter|FullyQualifiedName~Library|FullyQualifiedName~Json|FullyQualifiedName~NodaTime|FullyQualifiedName~GoldenFiles"`: all pass, `LibraryConvertersTests` unchanged.

### Task 3: A dialect's parameter rules (G13)

**Files:** create `src/SqlSource/Parsing/SqlParameterRules.cs`; modify `SqlDialectRules.cs`, `SqlFileParser.cs` (`BuildQuery`, the call of `FindRefusedEmptyLists`), `SqlParameterList.cs` (`Create`, `CheckDefaults`), `Tokens/SqlListSegments.cs` (`Split`).  Tests: `tests/SqlSource.Tests/Parsing/SqlDialectRulesTests.cs`, `Tokens/SqlListSegmentsTests.cs`, `SqlFileParserParameterTests.cs` or the file that holds `SQLSRC127`'s parser tests.

**Produces:** `internal readonly record struct SqlParameterRules(bool EmptyListIsNull, bool RestrictsNegatedLists, bool WarnsOfParameterSpellings)`; get-only `SqlDialectRules.EmptyListIsNull`, `RestrictsNegatedLists`, `WarnsOfParameterSpellings`; `SqlListSegments.Split(..., ImmutableArray<SqlListPlace> places, EquatableArray<SqlQueryParameter> parameters, bool emptyListIsNull)`.

- [ ] Tests first.  `SqlDialectRulesTests`: a theory with a row for every `SqlDialect` and, for MySQL and MariaDB, each of the four option sets, holding the three properties (SQL Server three `true`, every other row three `false`), plus one row of `For` with a server's version (`mysql`, `version=8.4.0`) that keeps them.  `SqlListSegmentsTests`: places read (one `None` place for a `List` use) with `emptyListIsNull: false` gives a segment with `EmptyIsNull == false`.  Parser: a `mysql` file whose list a `NOT` reaches inside `COUNT(...)` has no `MethodErrors`, and its list segment's `EmptyIsNull` is false.
- [ ] `SqlParameterRules`'s doc says what each property turns on, and `RestrictsNegatedLists`' that `SqlListUses.Places` knows T-SQL's aggregates and `OUTPUT` alone, so an engine that refuses a subquery elsewhere needs its words there.  Both private constructors take it first; the server-version copy copies it; `Ansi`, `PostgreSql`, `CockroachDb`, `Sqlite`, `Oracle` and both of `CreateMySqlFamily`'s branches pass `new(EmptyListIsNull: false, RestrictsNegatedLists: false, WarnsOfParameterSpellings: false)`, `SqlServer` three `true`.
- [ ] `BuildQuery` reads places when `rules.EmptyListIsNull || rules.RestrictsNegatedLists` and passes `rules.EmptyListIsNull` to `Split`, which no longer reads "places were read" as the rule (keep `!places.IsEmpty` as a guard).  `FindRefusedEmptyLists` runs only under `rules.RestrictsNegatedLists` (else the empty array).  `SqlParameterList` asks `rules.WarnsOfParameterSpellings` in both places.  Comments that say "for SQL Server alone" name the rule instead.
- [ ] Run `dotnet test tests/SqlSource.Tests --filter "FullyQualifiedName~Parsing|FullyQualifiedName~FileDiagnostics|FullyQualifiedName~TemplatingCorpus|FullyQualifiedName~GoldenFiles"`: all pass, `SqlListPlacesTests`, `SqlFileParserParameterTests`, `FileDiagnosticsTests` and `SqlFileParserAllocationTests` unchanged.

### Task 4: The driver's null value and the capabilities' bodies (G16, G17)

**Files:** modify `src/SqlSource/Generation/Emitting/QueryMethods/RowReaderWriter.cs`, `QueryMethodLocals.cs`, `QueryMethodWriter.cs` (`ContextOf`), `ExecutionCapabilityWriter.cs`, `ExecutionCapabilities.cs`, `ExecutionCapabilityRules.cs` (comments).  Tests: a new `tests/SqlSource.Tests/Generation/Emitting/QueryMethods/RowReaderWriterTests.cs`, `QueryMethodLocalsTests.cs`, `ExecutionCapabilityWriterTests.cs`.

**Produces:** `internal static string? RowReaderWriter.NullValueTypeOf(DatabaseEngine engine)`; `QueryMethodLocals(..., ConnectionSource? source, string? nullValueType, bool takesItems = false)` (place it where the call sites read best; every caller passes it).

- [ ] Tests first.  `NullValueTypeOf(SqlServer) == RowReaderWriter.VectorType`, `NullValueTypeOf(PostgreSql)` is null.  `QueryMethodLocalsTests`: a not-null column read as `VectorType` takes a value local with `nullValueType: VectorType` and none with `nullValueType: null`.  `ExecutionCapabilityWriterTests`: for each engine, for a set of methods that covers every shape, streaming and batch case, every flag `ExecutionCapabilityRules.Of` gives is written by its writer methods without a throw; `AppendFailedCommandSearch` throws `InvalidOperationException` for a SQL Server collection method, and `AppendIsolationLevelRead` and `AppendIsolationLevelRestore` for a PostgreSQL one.
- [ ] `NullValueTypeOf` is a switch; `ContextOf` passes `RowReaderWriter.NullValueTypeOf(method.Engine)`; the locals take a value local only for a not-null column whose `ReadText` equals it.  Confirm with `git grep` that no test or golden file holds a PostgreSQL column read as `SqlVector<float>`.
- [ ] `AppendFailedCommandSearch` switches on `context.Method.Engine` (IDE0010 comment); `AppendIsolationLevelRead` and `AppendIsolationLevelRestore` take `SessionIsolationOf(context.Method.Engine)` (see "Choices").  `ReadIsolationLevel` and `RestoredLevels` move into SQL Server's arm's data; the emitted text is unchanged.
- [ ] `ExecutionCapabilities`' summary says that a flag whose statements are one engine's takes them from a switch in the writer; the comments of `RefusesCompletedTransaction`, `ChecksRollbackAtRead` and `ChecksRollbackAfterDatabaseError` say they rest on a driver that leaves a completed transaction's `Connection` null; `ExecutionCapabilityRules.Of`'s summary says a new flag is for a new behaviour, and a body that differs by engine is an arm of the writer.
- [ ] Run `dotnet test tests/SqlSource.Tests --filter "FullyQualifiedName~Emitting|FullyQualifiedName~CollectionMethod|FullyQualifiedName~Vector|FullyQualifiedName~GoldenFiles|FullyQualifiedName~MethodCompile"`: all pass.

### Task 5: The test of raw comparisons

**Files:** create `tests/SqlSource.Repository.Tests/EngineComparisonTests.cs` (beside `TestLayoutTests.cs`; find the repository root the way that file does).

**Produces:** an internal finder, `IEnumerable<(int Line, string Text)> Find(string source)` (static, in the test class).

- [ ] `Find_EachShape_IsMatchedAndASwitchIsNot`: a theory over the spec's shapes, each in a small method body, matched exactly once: `x == DatabaseEngine.A`, `SqlDialect.A != x`, `x == (DatabaseEngine.A)`, `x == Settings.DatabaseEngine.A`, `x is SqlDialect.A`, `x is not SqlDialect.A`, `x is SqlDialect.A or SqlDialect.B`, `x is not (SqlDialect.A or SqlDialect.B)`, `x is { Dialect: SqlDialect.A }`, and a switch arm `_ when x == SqlDialect.A => 1`.  A fact over a text holding a switch expression's arm `SqlDialect.A => 1`, a `case DatabaseEngine.A:` label, a comment and a string literal with `== SqlDialect.A` matches nothing.
- [ ] `Source_OfTheGeneratorAndTheTool_ComparesNoEngineOrDialectOutsideASwitch`: every `.cs` file under `src/SqlSource/` and `src/SqlSource.Tool/`, but those under a `bin` or `obj` folder and the two exempt files `src/SqlSource/Parsing/SqlDialectRules.cs` and `src/SqlSource/Parsing/SqlDialectName.cs`, parsed with `CSharpSyntaxTree.ParseText` at `LanguageVersion.Preview`; it fails listing each match as `path(line): text`.  It passes once tasks 1 and 3 are in.
- [ ] Run `dotnet test tests/SqlSource.Repository.Tests --filter FullyQualifiedName~EngineComparison`: passes.  Undo task 1's change to `CollectionMethodOf` in a scratch edit and confirm the source fact fails naming `MethodPlanner.cs`, then restore it.

### Task 6: Documents

**Files:** `docs/architecture/generator.md`, `src/SqlSource/Generation/Emitting/QueryMethods/AGENTS.md`, `src/SqlSource/Parsing/AGENTS.md`, `src/AGENTS.md`, the epic outline's units table.

- [ ] `generator.md`, as the spec's "Documents" lists: "Converters" (targets by engine, scopes' switches, the derived `All`, the slots); "Parameters" and "Lexemes and the rules of a dialect" (the three rules of `SqlParameterRules` in place of "for `SqlDialect.SqlServer` only"); "Query methods" (a driver's set of engines, the writer's two engine switches, the collection method's steps 4 and 6, "Reading a row" and `NullValueTypeOf`, `SQLSRC297` by `RefusesIsolation`); "Adding a database engine" (step 1 lists `RefusesIsolation`, `AllOf`, each library's scope, `DriverNamespace`, `NullValueTypeOf` and the writer's two switches; step 2 the dialect's `SqlParameterRules`; step 6 that a behaviour whose statements differ takes its arm in the writer; step 7 gains the pair-shaped signatures: the probe tuple of `SqlSourceGenerator`, `DriverProbes.Of`, `MethodDrivers.Of`, `TypeDiagnostics.Diagnose`, `ConverterTargetsExtensions.Of(engine, npgsqlAtLeast10)`).
- [ ] `QueryMethods/AGENTS.md`: `ExecutionCapabilityWriter.cs` may name the engine for a body that differs by engine, and `QueryMethodWriter.cs` for `RowReaderWriter.NullValueTypeOf`.  `Parsing/AGENTS.md`: one bullet, a parser rule that differs by engine is a member of `SqlParameterRules`, which every `SqlDialectRules` is built with.  `src/AGENTS.md`: the "No bool names an engine" bullet adds that no comparison with one member of `DatabaseEngine` or `SqlDialect` stands outside a switch, which `EngineComparisonTests` of `tests/SqlSource.Repository.Tests` holds.  Each file stays within `AgentsFileTests`' limits.
- [ ] The outline's row of 0-3 gets State `done`.  Run `dotnet test tests/SqlSource.Repository.Tests`: passes.

### Task 7: Check, measure, validate, commit (the session, not an implementer)

- [ ] `git status --porcelain` lists nothing under `tests/SqlSource.Tests/Generator/Golden/`, `tests/SqlSource.Tool.Tests/Fixtures/`, no `*.sql.json` and no templater corpus file.
- [ ] Run the harness again (task 0's way) into `$SCRATCH/hot-path-after.txt`, and remove it from the repository.
- [ ] `./format.sh`, `./format.sh --check`, `./pre-commit-validation.sh`; commit `refactor: methods, converters, parsing and connections ask the engine`.
- [ ] `branch-review:review --base origin/main` until clean; the pull request lists the table of flags and both figures.

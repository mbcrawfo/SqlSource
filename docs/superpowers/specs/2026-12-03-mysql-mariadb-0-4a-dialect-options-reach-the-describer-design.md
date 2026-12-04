# 0-4a - Tool: dialect options reach the describer

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 0.  **Needs:** nothing.  **Closes:** T1, T2, T3.

## Goal

A file's dialect choice, a `SqlDialectChoice` with its options and server version, reaches every place in the tool that lexes the file's text: the plan, the request a describer is given, a bundle's `query.sql` and the renaming.  A change of the options makes the file's entries stale, in the build and in the tool.  A call that would pass a bare dialect where a file's choice is wanted does not compile.

Only `mysql` and `mariadb` have options and neither can be described yet, so nothing a user sees changes and no recorded file changes by a byte.  1-1a, 1-5b, 2-3 and 4-2 build on this.

## Today

- **The parse drops the choice.**  `SqlFileParser.Parse` takes a `SqlDialectChoice`, and a header's `-- dialect:` marker replaces it whole (`SqlDialectMarker.Apply`).  But `SqlFileParseResult.Dialect` is `lexer.Rules.Dialect`, a bare `SqlDialect`, and `SqlDialectRules` keeps `ServerVersion` and not the options.  `SqlFileReader.Read` copies it to `ParsedSqlFile.Dialect`, and `RunPlanner.PlanFile` to `PlannedFile.Dialect`.
- **The hash.**  `SqlQueryHash.Compute(SqlDialect, ...)` starts its input with `SqlDialectName.Canonical(dialect)`.
- **How an entry is judged.**  In the build, `SidecarChecker.CheckQueries` wants `entry.Engine` to be the canonical name (`SQLSRC242`) and `entry.Hash` the computed hash (`SQLSRC244`).  In the tool, `RunDecisions.Decide` keeps an entry when `SidecarEntry.IsCurrentFor(hash, database)` holds, which compares the hash, the database and the describer's revision, and `--check` compares `hash` first, through `SidecarComparer`.  An entry records nothing of the dialect but `engine`.
- **The databases.**  `RunPlanner.AssignDatabases` gives a `PlannedDatabase` the `SqlDialect` of its first `Ready` file, which picks its describer, and a `Ready` file of another dialect is `SQLSRC211`.
- **The request.**  `DatabaseRuns.DescribeAllAsync` builds each `DescribeRequest(Name, Sql, Parameters)` with `SampleSql.RequestOf(planned.Query, database.Dialect)`: the database's dialect, since a `QueryWork` does not know its file.
- **Bundles.**  `BundleQueryFile.Of(query, fileText, SqlDialect)` writes `-- dialect: ` and the canonical name.  `BundleReplay.Plan` returns `(PlannedQuery, SqlDialect)`, which `PreparedReplay.Dialect` keeps.
- **Renaming.**  `RenamingRun.For`, `RenamingRun.Parameter`, `SqlRenamer` and `TokenCheck` each call `SqlDialectRules.For(engine.Dialect)`.  `SqlRenamer.QueryFile` and `TokenCheck.Sql` already accept a `-- dialect:` value with options.
- **The conversion hides all of it.**  `SqlDialectChoice` has an implicit conversion from `SqlDialect`, so a bare dialect compiles wherever a choice is taken.

## Design

### The type is `SqlDialectChoice`, in a member named `DialectChoice`

- **`SqlDialectRules`** gains `SqlDialectOptions Options`, an `init` member set by `CreateMySqlFamily` and copied by the constructor that adds a server version, and `SqlDialectChoice Choice => new(Dialect, Options, ServerVersion)`: the choice the rules read by, with nothing the dialect does not take.
- **`SqlFileParseResult`, `ParsedSqlFile`, `PlannedFile` and `PreparedReplay`**: the member `SqlDialect Dialect` is replaced by `SqlDialectChoice DialectChoice`, and **no `Dialect` is left on them**.  The parser fills it from `rules.Choice`, on its error paths too.  Every reader stops compiling and is decided: `DialectChoice` where the text is hashed, lexed, sent or written, and `DialectChoice.Dialect` where an engine is asked.  Rejected: retyping `Dialect`, whose `==` readers would still compile and start to compare options (`SqlSourceGenerator.UsesEntriesOf`, `SQLSRC211`), and keeping a computed `Dialect`, which lets every missed reader compile.
- **`DescribeRequest`** gains a fourth positional member, `SqlDialectChoice DialectChoice`.  A describer that lexes calls `SqlDialectRules.For(request.DialectChoice)`; PostgreSQL's and SQL Server's keep their static rules.  The request never crosses the exchange, so no capture changes.
- **`QueryWork`** gains `SqlDialectChoice DialectChoice`, given by `RunDecisions.Decide` from its file.  Rejected: a member on `PlannedQuery`, which `BundleReplay.Plan` builds with no file.
- **`BundleReplay.Plan`** and the tests' `FixtureReplay.Plan` return `(PlannedQuery Query, SqlDialectChoice DialectChoice)`.

### `PlannedDatabase` keeps a `SqlDialect`

A database is many files, and options are one file's: two files of one database may rightly differ in `version=`, and 2-3 compares each file's options with the server.  A choice on the database could only be its first file's, and a reader of it would repeat T1.  So `PlannedDatabase.Dialect` stays the `SqlDialect` that picks the describer, `SQLSRC211` compares `DialectChoice.Dialect`, and the audit's place in `DatabaseRuns` is closed by the request taking the query's own choice.

### Options enter the hash

- **`SqlDialectName.Format(SqlDialectChoice)`** is the one writer of a choice: the canonical name; then `,` and the first name in `SqlDialectName.Options` of each option that is on and that `OptionsOf(dialect)` holds, in the order of the enum's bits; then `,version=M.m.p`, without leading zeros, when `ServerVersion` is not zero and `TakesVersion(dialect)`.  Example: `mysql,ansi-quotes,no-backslash-escapes,version=8.4.3`.  A choice with neither gives the string `Canonical` gives.  `TryParse(Format(c))` gives `c` back.
- **`SqlQueryHash.Compute`** takes `SqlDialectChoice` and writes `Format(choice)` as its first line; its remarks, the hash's contract, say so.
- **Why the hash.**  It is the one thing the build, `describe`, `--check` and `replay` already compare, so a changed option is `SQLSRC244` in the build and a query to describe again in the tool, with no new path.  Rejected: recording the options in the entry, which changes the sidecar's format, schema, reader, writer and comparer and needs a second staleness rule in two programs.
- **No existing hash moves.**  `postgres` and `mssql` take no option, so their first line is the canonical name as before, and a line with a comma is no dialect's name.  `docs/architecture/sidecar-format.md` already says that input only new syntax has raises no format version.

### A bare dialect cannot reach a sink

The generator and the tool must hash the same choice, or every file with options is stale for ever, and no test of this unit can show it.  So the compiler holds it, in two layers.  The first is the removed `Dialect` above.  The second: `SqlQueryHash.Compute`, `SampleSql.RequestOf`, `BundleQueryFile.Of` and `DiagnoseBundles.Raw` each take `SqlDialectChoice`, and each has an overload with `SqlDialect` in its place marked `[Obsolete("...", error: true)]`, which throws.  The exact overload wins over the conversion, so a bare argument is CS0619.

Rejected: removing the implicit conversion.  The tests name a `SqlDialect` member some 330 times, mostly to parse or lex under a fixed dialect where no file's options exist; rewriting them swells the unit and guards nothing more at these four sinks.

What each caller passes afterwards:

| Sink | Caller | Passes |
|----|----|----|
| `Compute` | `SidecarChecker.CheckQueries`, whose parameter becomes a choice | `file.DialectChoice`; `CanCheckQueries` and `entry.Engine` use its `Dialect` |
| | `RunPlanner.PlanQuery`, whose parameter becomes a choice | `parsed.DialectChoice`; `SQLSRC209` and the database's default name use its `Dialect` |
| | `BundleReplay.Plan`, the tests' `FixtureReplay.Plan` | `parsed.DialectChoice` |
| | the tests' `Sidecars` (`Current`, `HashOf`, `BlockOf`, `CheckParameters`) | `result.DialectChoice`; `effective` becomes a choice |
| | `SqlQueryHashTests`, `SidecarHarnessTests`, `RunPlannerTests` | the parse's `DialectChoice`, or a choice written out |
| `RequestOf` | `DatabaseRuns.DescribeAllAsync` | `query.DialectChoice` of its `QueryWork` |
| | `BundleReplay.RunAsync` | `replay.DialectChoice`; the log's prefix and the database use its `Dialect` |
| | the tests' `FixtureReplay`, `RealisticDescribe`, `RenamingBundles` | the choice their `Plan` returned; `EntryBuilder.Build` gets its `Dialect` |
| | the tests' `DescribeRequests.Planned`, `DiagnoseBundlesTests` | the parsed choice whole; `file.DialectChoice` |
| `Of` | `DiagnoseBundles.Raw`; `BundleQueryFileTests` | its own parameter; `file.DialectChoice` |
| `Raw` | `DiagnoseRun`; `DiagnoseBundlesTests` | `file.DialectChoice`; `BundleDescribers.For` and `RenameAndWriteAsync` get its `Dialect` |

The other readers of the removed member ask an engine and take `DialectChoice.Dialect`: `QueryTyper`, `MethodPlanner`, `TypeModels`, `SqlSourceGenerator.UsesEntriesOf`, `RunPlanner.AssignDatabases`, `RunEvents`, and `DiagnoseRun`'s `--scrub`.

### A bundle's `query.sql`

- `BundleQueryFile.Of` writes `-- dialect: ` and `SqlDialectName.Format(choice)`.
- Reading back needs no new path: the line is a header marker, so `BundleReplay.Plan`'s parse gives `parsed.DialectChoice` with the options.  `Plan` still compares its `Dialect` with the engine's.
- **`BundleQueryFile.DialectOf(string query, SqlDialect engine)`** gives the choice a `query.sql` is read by: its header marker's when that names `engine`, else `engine` with no options.

### The renaming

`IEngineRenaming.Dialect` stays a `SqlDialect`: an engine's part holds no bundle's state.  `RenamingRun.For` makes `SqlDialectRules.For(BundleQueryFile.DialectOf(query, engine.Dialect))` once, keeps it for `Parameter`, and gives it to `SqlRenamer`, whose constructor takes `SqlDialectRules rules` in place of its own lookup.  `TokenCheck.Check` keeps its signature and makes its rules the same way from the renamed `query`, since it trusts nothing of the renaming.  SQL inside the capture is lexed by the same rules.

## Tests

- **`tests/SqlSource.Tests/Parsing/`.**  `SqlDialectNameTests`: `Format` of each option, both, a version, none, and the round trip through `TryParse`.  `SqlDialectRulesTests`: `For(c).Choice` is `c`, without options the dialect does not take.  `SqlFileParserDialectTests`: `DialectChoice` holds a marker's and a given choice's options.  `SqlQueryHashTests`: `mysql`, `mysql,ansi-quotes`, `mysql,no-backslash-escapes` and `mysql,version=8.4.3` give four hashes, the first that of today's input; `Compute_SimpleQuery_IsTheSha256OfItsInput` keeps its expected input.
- **The option survives** (the brief's "done when", `mysql` lexed only), in `tests/SqlSource.Tool.Tests/`: `RunPlanner` gives a file under `mysql,ansi-quotes` that `DialectChoice` and another hash than under `mysql`; `SampleSql.RequestOf` gives a request with that `DialectChoice`; with `FakeDescriber`, two files of one database get requests with their own `DialectChoice`; `BundleQueryFile.Of` writes `-- dialect: mysql,ansi-quotes`, and `DialectOf` and `SqlFileReader.Read` of that text give the choice and the plan's hash back.  The request tests assert `DialectChoice` and never the sample's text.
- **The generator's check is 1-1b's.**  That an entry hashed with its file's options is usable and one hashed bare is `SQLSRC244` cannot run until a dialect with options is describable.  1-1b adds it with the switch on, over a `mysql,ansi-quotes` file, as `Sidecar_EntryHashedWithoutTheFilesDialectOptions_IsStale` in `tests/SqlSource.Tests/Generator/SidecarTests.cs`, with `Sidecars.Current` writing the usable entry.  Until then the two layers above hold it.
- **The renaming**: `RenamingRun.For` and `TokenCheck.Check` read `"x"` as a name in a `query.sql` under `mysql,ansi-quotes` and as a string under `mysql`, with the tests' `FakeEngineRenaming` made for `mysql`.  `DialectOf` is tested with the marker, without it, and with a marker of another dialect.
- **Byte-identical**: everything under `tests/SqlSource.Tool.Tests/Fixtures/` and `tests/SqlSource.Tests/Generator/Golden/`, every `*.sqlsource.json` of `tests/DatabaseTests/` and `examples/`, and the templater's corpus.

## Documents

- **`docs/architecture/tool.md`**: "The plan" (`DialectChoice`, the hash, why a database keeps a dialect) and "Describing" (the request's choice).
- **`docs/architecture/bundles.md`**: the `-- dialect:` line, `Plan`, and where the renaming and the token check get their rules.
- **`docs/architecture/generator.md`**: the hash's input, and `SqlDialectRules.Choice` where it says how the dialect reaches the parse.  **`sidecar-format.md`**: options as input that raised no version.  **`postgres-describer.md`**, "The describer contract": the request's member.
- **`src/SqlSource/Parsing/AGENTS.md`**: the hash's rule names `SqlDialectName.Format`, and says a method that hashes, sends or writes a file's choice has the obsolete bare overload.
- The unit's row of the units table in the epic outline.
- Nothing under `site/`; no tech-debt or deferred entry.

## Out of scope

- `SampleSql`'s PostgreSQL reader, the floor, the registration of describers, `replay`'s decision events and "Adding a describer": 0-4b.
- Comparing a file's options with the server's SQL mode, and versioned comments: 2-3.
- The renamer's lexical rules: 4-1.  The family's renaming, and whether its catalog SQL is lexed by the file's options: 4-2.
- `SqlDescribableDialects` and `SidecarChecker.HasTypeMap`: 0-2.  The dark switch: 1-1a.

## Left to the plan

- The order of the commits, and whether the part under `src/SqlSource/` lands first.
- The message of the obsolete overloads, and how they are kept out of coverage and mutation.
- How the tests' `DescribeRequests.Listed` is given a choice; `DescribeRequests.Of` passes `rules.Choice`.

## Risks and checks first

- **A hash that moves.**  Add the `SqlQueryHashTests` rows first, and run the fixture and golden tests after the hash change alone.
- **The tests rest on a fallback.**  `RequestOf` calls `SampleSql.Build`, which gives a `mysql` query text only because `SqlDescribableDialects.EngineOf` answers PostgreSQL for it today.  1-1a keeps today's text for a dialect with no engine, and 1-1b makes the family's arm data, so the tests stay green; that is why they assert the request's `DialectChoice` and not its SQL.
- **0-3 changes the same constructors.**  0-3 merges after this unit and adds a required `SqlParameterRules` argument to the `SqlDialectRules` constructors that this unit changes to set and copy `Options`.  This unit adds no constructor parameter.  0-3's plan starts from constructors that already copy `Options`, and keeps the copy in the one that adds a server version.
- **Merges.**  0-2 edits `SidecarChecker`; whichever merges second keeps both.  0-4b needs this unit and starts from it.

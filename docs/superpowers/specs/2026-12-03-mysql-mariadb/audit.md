# MySQL and MariaDB epic - audit of two-engine assumptions

Appendix of the [epic outline](../2026-12-03-mysql-mariadb-epic-design.md).  Read on 2026-12-03 at commit `4f58251a`, by static reading; nothing was built or run.  Line numbers are of that commit: find each place by its name, and check that it still reads as described before you change it.

A finding is **silent** when a third engine would get another engine's behaviour and nothing fails the build, **build** when IDE0072, IDE0010, a compile error or an existing test names it, and **text** when only wording is wrong.  The silent ones are the reason for phase 0; each has an id that the phase documents cite.

## Generator: silent (`src/SqlSource/`, `schemas/`)

| Id | Place | What a new engine gets | Closed by |
|----|----|----|----|
| G1 | `Generation/Methods/MethodPlanner.cs:659-662` | `method.Engine == DatabaseEngine.PostgreSql && transaction is ReadUncommitted or Snapshot`, the one raw `==` on `DatabaseEngine`.  Another engine gets SQL Server's answer: every isolation level, no `SQLSRC297`.  `"PostgreSQL"` is a literal at `:670`. | 0-3 |
| G2 | `Generation/Methods/MethodPlanner.cs:1176-1190` (`ServedConverters.Of`) | A three-slot cache chosen by `if SqlServer ... else NpgsqlBefore10 ? ... : _npgsql10`.  A new `ConverterTargets` value shares the `_npgsql10` slot. | 0-3 |
| G3 | `Generation/Repositories/ConnectionResolver.Resolving.cs:377-387` (`DriverEngineOf`), callers at `:170` and `ConnectionResolver.SharedTiers.cs:87` | Only `Npgsql.` and `Microsoft.Data.SqlClient.` are known.  A `MySqlConnector` type is "no driver's type": offered to a PostgreSQL repository with no `SQLSRC033`, accepted as a shared source for any database. | 0-3, 3-5 |
| G4 | `Generation/Types/QueryTyper.cs:561-569` (`DatabaseTypeOf`) | `if (type is SqlServerType) ... var postgres = (PostgresType)type;`.  A third record throws `InvalidCastException`, which drops all generator output. | 0-2 |
| G5 | `Generation/Types/QueryTyper.cs:283-296`, `:413-459` | `switch (type)` over the two records with `default:`; a new record gets "type has no C# type". | 0-2 |
| G6 | `Generation/Types/QueryTyper.cs:322-331` (`KeyOf`) | `_ => type.Name`: a new type's override key is its raw name, not normalized. | 0-2 |
| G7 | `Snapshot/Reading/SidecarTypeReader.cs:65-70` | Engine-string switch with `_ => ReadOther`: a `mysql` entry is read as `OtherEngineType`, name only. | 0-2 |
| G8 | `Snapshot/DescriberRevisions.cs:42-48`; consumers `Snapshot/SidecarEntry.cs:56-59`, `Generation/Sidecars/SidecarFileChecks.cs:77`, tool `Describing/SidecarOnDisk.cs:42-46` | `_ => null`: an entry is never current, no stale warning, no `SQLSRC221`. | 0-2 |
| G9 | `Snapshot/SidecarWriter.cs:144-160`, `Snapshot/SidecarComparer.cs:147-149` | `default:` writes the name alone; `_ => null` reports no changed facet, so `--check` compares name and bind name only. | 0-2 |
| G10 | `Generation/Sidecars/SidecarChecker.cs:130` (`HasTypeMap`) | `dialect is PostgreSql or SqlServer`: a newly describable dialect gets `SQLSRC243`. | 0-2 |
| G11 | `Parsing/SqlDescribableDialects.cs:13-14`, `:33-48` | `All` is a literal pair; `EngineOf` names every dialect, so a new engine member flags nothing and `MySql`, `MariaDb` stay on PostgreSQL's arm. | 0-2, 1-1a |
| G12 | `Generation/Converters/JsonConversions.cs:26-31`, `NodaTimeConversions.cs:27` | Library converter scopes are literal masks (`SqlServer`, `SqlServer \| NpgsqlBefore10`); a new target bit gets no edges.  `ConverterTargets.All` is `SqlServer \| PostgreSql`. | 0-3 |
| G13 | `Parsing/SqlFileParser.cs:424`, `Parsing/SqlParameterList.cs:64`, `:468` | `rules.Dialect == SqlDialect.SqlServer` if and else: list places (`EmptyIsNull`, `SQLSRC127`) and the two-spellings warning `SQLSRC121` are SQL Server's; every other dialect takes PostgreSQL's branch. | 0-3 |
| G14 | `Generation/Models/PropertyNames.cs:73-78` | `FromTable` gives null when `table.Schema` is null, so a table-named model silently gets no name.  The `"public"` and `"dbo"` arm below is build-flagged, but a constant cannot say MySQL's default schema, which is the connection's database. | 3-8 |
| G15 | `Generation/Models/ModelReader.cs:345-351` (`IsArrayType`), `QueryTyper.cs:512-517` (`IsPostgisAtItsLeaf`) | `is PostgresType ... else false`.  Right for an engine with no arrays or PostGIS; made a decision and not an accident. | 0-2 |
| G16 | `Generation/Emitting/QueryMethods/QueryMethodLocals.cs:97` | `column.ReadText == RowReaderWriter.VectorType`, SqlClient's `SqlVector<float>`, matched by text and not by engine. | 0-3 |
| G17 | `Generation/Emitting/QueryMethods/ExecutionCapabilityWriter.cs:33`, `:167-192` | Capability flags are named for behaviour but their bodies are an engine's (`sys.dm_exec_sessions ... @@SPID`; `Npgsql.PostgresException`, `NpgsqlBatchCommand`).  A MySQL row that reuses `RestoresSessionIsolation` or `FindsFailedItemByCompletion` emits another engine's code. | 0-3, 3-3, 3-4 |
| G18 | `Generation/Emitting/QueryMethods/Lists/ListSqlWriter.cs:52`, `:158-159`; `CollectionMethods/BatchWriter.cs:248`, `:368` | Engine-neutral emitted text: `(SELECT @p_0 WHERE 1 = 0)` with no `FROM`, a literal `'@'`, `CreateBatch()`.  Each is checked on MySQL, MariaDB and the driver. | 0-1b, 3-2, 3-4 |
| G19 | `schemas/sidecar-v1.schema.json:63-66`, `:110-123` | `engine` is `["postgres","mssql"]` with one `if`/`then` per engine; `SidecarSchemaTests` sees it only once an example exists. | 1-2 |
| G20 | `Settings/ColumnTypes/ColumnTypeKey.cs:7-13`, `Settings/TypeOverrides/TypeKeyText.cs` | One key grammar "for both engines": `[schema.]name[[]]`, `"..."` quoting, no spaces.  `int unsigned` and backtick-quoted parts do not fit. | 3-1b |

More that the audit found and that the build does not flag:

- **`Generation/Models/ModelReader.NoName` is `"?column?"`**, PostgreSQL's name for a column with no alias, matched for every engine.  Found by the review of 2026-12-04; 3-8 decides the family's rule.
- **`EngineOf`'s fallback is live for one caller.**  `Parsing/Markers/SqlMarkerScope.cs:347` validates a `-- type-override:` marker of a `mysql` or `mariadb` file by PostgreSQL's key rules and stores it in PostgreSQL's slot.  Once the engines are on, keys valid only for PostgreSQL (`int4`, `text[]`) become errors in such a file.  This is a change a user sees at launch, and the launch documents say so.
- **Settings-file `typeOverrides` are read by every engine** (`Settings/TypeOverrides/TypeKeys.cs:91-107`); a key is invalid only when no engine reads it.  A new engine widens the valid keys and can change which member counts as repeated (`TypeOverrideGrammar.cs:63-115`).
- **`Parsing/SqlQueryHash.cs:42` hashes the canonical dialect name only.**  `ParsedSqlFile.Dialect` is a bare `SqlDialect`, so `ansi-quotes`, `no-backslash-escapes` and `version=` are in no hash and no sidecar.  See T1.
- **`PerEngine<T>` indexes by `(int)engine`**, so the members of `DatabaseEngine` stay contiguous from 0.
- **Pair-shaped signatures** that become compile errors when widened: the probe tuple `(NpgsqlProbe, SqlClientProbe)` at `SqlSourceGenerator.cs:510-517`, `:899`, `:1062`, `:1206`, `:1400-1401`; `DriverProbes.Of(engine, npgsql, sqlClient)`; `MethodDrivers.Of` with `PostgresAtLeast10` and `SqlServerSpatial`; `TypeDiagnostics.Diagnose(..., NpgsqlColumn column, string sqlClientVersion, ...)`; `ConverterTargetsExtensions.Of(engine, npgsqlAtLeast10)`.
- **Typed per engine and additive**, reached by no switch: `LibraryRows.Find(PostgresType)` and `Find(SqlServerType)`, `QueryTyper.OverrideLookup.OfPostgres` and `OfSqlServer`, `QueryTyper.Typing`, `FileTypesInput.cs:40-41`.

## Generator: build-flagged

Every `DatabaseEngine` switch ends in `throw UnexpectedEnumValueException`, so the build lists them: `SqlSourceGenerator.cs:743-763`, `TypeKeys.cs:120-124`, `TypeOverrideGrammar.cs:182-186`, `SqlDescribableDialects.cs:22-27`, `ListWriter.cs:181-189`, `ExecutionCapabilityRules.cs:109-136`, `ParameterBinder.cs:27-31`, `LibraryRows.cs:175-207`, `IDriverProbe.cs:52-57`, `LibraryProbe.cs:105-163` and `:243-248`, `TypeDiagnostics.cs:97-113` and `:224-234`, `QueryTyper.cs:780-791`, `MethodPlanner.cs:681-685`, `DatabaseEngineExtensions.cs` (four switches), `ListNames.cs:80-84`, `ConversionPlanner.cs:298-302` and `:494-498`, `ConverterTargets.cs:41-45`, `PropertyNames.cs:86-90`.

## Generator: text

- `Diagnostics/ToolDiagnostics.cs`: `SQLSRC209` ("Set the dialect to 'postgres' or 'mssql'"), `SQLSRC232` (Npgsql).
- `Diagnostics/SqlDiagnostics.cs`: `SQLSRC121`, `SQLSRC127` (SQL Server); `SQLSRC247`, `248`, `249` (Npgsql); `SQLSRC267` to `270` (SqlClient).  Each driver's set needs a `MySqlConnector` twin.
- Help text built in code: `TypeDiagnostics.cs:57-131`, `ListWriter.cs:183-188`, `LibraryProbe.cs:151-166`.
- "Both engines" in comments and schema text: `SidecarChecker.cs:128`, `TypeDiagnostics.cs:31-34`, `ColumnTypeKey.cs:12`, `QuerySettings.cs:141`, `SettingsLevel.cs:66`, `TypeOverrideGrammar.cs:18`, `schemas/sidecar-v1.schema.json:64`, `:144`.

## Generator: what each engine has today (lines)

| Piece | PostgreSQL | SQL Server | Shared |
|----|----|----|----|
| Type map, `Generation/Types/Maps/` | `PostgresTypeMap.cs` 347 | `SqlServerTypeMap.cs` 278 | `LibraryRows.cs` 324, `TypeMapping.cs` 69, `TypeMappingKind.cs` 93 |
| Driver probe, `Generation/Types/Drivers/` | `NpgsqlProbe.cs` 77, `NpgsqlColumn.cs` 17 | `SqlClientProbe.cs` 104, `SqlClientColumn.cs` 22 | `IDriverProbe.cs` 169, `LibraryProbe.cs` 277 |
| Binder, `Generation/Emitting/` | `PostgresParameterBinder.cs` 200 | `SqlServerParameterBinder.cs` 426 | `ParameterBinder.cs` 240 |
| Sidecar type, `Snapshot/` | `PostgresType.cs` 50, `PostgresTypeKind.cs` 13 | `SqlServerType.cs` 10, `SqlServerUserType.cs` 4 | `SidecarTypeReader.cs` 331, `SidecarWriter.cs` 252, `SidecarComparer.cs` 270 |
| Type keys, `Settings/TypeOverrides/` | in the shared files | in the shared files | `TypeKeys.cs` 360, `TypeKeyNames.cs` 202 |
| Capabilities, `Emitting/QueryMethods/` | 2 arms | 2 arms | `ExecutionCapabilityRules.cs` 160, `ExecutionCapabilityWriter.cs` 652 |
| Library converters, `Generation/Converters/` | Json (edges before Npgsql 10) | Json 75, NodaTime 67, NetTopologySuite 112 | `ConverterTargets.cs` 47 |

## Tool, templater, schemas, scripts, examples: silent

| Id | Place | What goes wrong | Closed by |
|----|----|----|----|
| T1 | `Planning/PlannedFile.cs:19`, `Planning/PlannedDatabase.cs:10`, `Describing/Describers/DescribeRequest.cs:11`, `Describing/DatabaseRuns.cs:226` | **Dialect options are dropped after parsing.**  The plan keeps `SqlDialect`, not `SqlDialectChoice`, so `ansi-quotes`, `no-backslash-escapes` and `version=` never reach a describer.  Only MySQL and MariaDB have options. | 0-4a |
| T2 | `Bundles/BundleQueryFile.cs:27`, `:39`, `:52` | The bundle's `query.sql` is lexed and written with no options ("a describable dialect has none"). | 0-4a |
| T3 | `Bundles/Renaming/RenamingRun.cs:51`, `:176`, `TokenCheck.cs:45`, `SqlRenamer.cs:266` | The renaming lexes with `SqlDialectRules.For(engine.Dialect)`, no options. | 0-4a |
| T4 | `Bundles/Renaming/SqlRenamer.cs:44`, `:46`, `:462-472`, `TokenCheck.Sql.cs:188` | The neutral renamer holds PostgreSQL's and T-SQL's lexical rules: literal prefixes `EeNnBbXxUu`, `?column?`, `@@` copied, a leading `@` or `#` stripped from a name, `1_000`.  MySQL's forms (`_utf8mb4'...'`, `@user_var`, `@@session.x`, `:=`) get whichever rule matches. | 4-1 |
| T5 | `Describing/SampleSql.cs:112` | `IndexPredicates` lexes with `SqlDialectRules.PostgreSql`. | 0-4b |
| T6 | `Describing/Describers/DescriberSession.cs:103-104` | `IsBelow` compares the leading major only, so a floor with a minor (MySQL 8.4, MariaDB 10.11) is not enforced. | 0-4b |
| T7 | `SqlDescribableDialects.EngineOf` called at `SampleSql.cs:50`, `Bundles/BundleDescribers.cs:50`, `Bundles/DiagnoseRun.cs:325` | With `MySql` in `All` and the arm not moved, MySQL gets PostgreSQL's stand-in, renaming and describer. | 0-2, 1-1a |
| T8 | `DescriberRevisions.Of` (G8) | As G8, on the tool's side. | 0-2 |
| T9 | Sidecar reader, writer, comparer (G7, G9) | As G7 and G9. | 0-2 |
| T10 | `tests/SqlSource.Tool.Tests/Describing/Capture/CallRecordTests.cs:21-25` | `Under` lists the two describer namespaces; records of a third are held to no capture rule. | 0-4b |
| T11 | `tools/test-scopes.txt`, `pre-commit-validation.sh`, `tests/SqlSource.Repository/TestScopes.cs` | Scopes are `none`, `postgres`, `sqlserver`, `both`; an unmatched path is `both`, which means the two engines there are. | 0-5 |
| T12 | `tools/check-package.sh:24-41` | `TOOL_REQUIRED` is a list of what must be there; a package without `MySqlConnector.dll` passes. | 1-4 |
| T13 | `tools/record-fixtures.sh:82-83`, `tools/describe-end-to-end.sh:298-299`, `tools/pull-test-images.sh:20-32` | The paths with no argument cover two engines. | 0-5 |
| T14 | `Bundles/ReplayLines.cs:28` | `replay` prints only the events `walk.node`, `walk.column` and `table-match`; a describer with other decision names prints nothing without `--verbose`. | 0-4b |

## Tool and the rest: build-flagged or text

- `ToolHost.cs:77`: `new DescriberRegistry([new PostgresDescriber(), new SqlServerDescriber()])`.
- `Bundles/Renaming/EngineRenamings.cs:12-17`, `Bundles/BundleDescribers.cs:50-56`, `Describing/SampleSql.cs:50-55`: exhaustive switches.  `BundleRenamer.cs:111` wants the capture's engine equal to the renaming's dialect, so one renaming instance per dialect.
- `Describing/Describers/DescribeStep.cs`, `DescribeStepName.cs:9-21`: the steps are named for PostgreSQL's pipeline (`Explain`, `Walk`).
- `SqlSource.Tool.csproj:33-34`, `:46-54`, `:60-65`: `InternalsVisibleTo` per database-test project, the driver's `PackageReference`, the embedded vocabulary.
- `tests/SqlSource.Tool.Tests/Describing/DescriberRevisionGuardTests.cs:124-125`: `ConstantOf` is `== SqlServer ? "SqlServer" : "Postgres"`.
- `schemas/sidecar-v1.schema.json:64-66`, `:109-125`, `:237`, `:309`; descriptions at `:69`, `:82`, `:152`, `:182`.
- `schemas/settings-v1.schema.json:24` already has `mysql` and `mariadb`.
- `src/sqlfluff-templater-sqlsource/tests/test_examples_parse.py:14`: `NATURAL_DIALECTS = {"postgres": "postgres", "mssql": "tsql"}`.  `stand_ins.py` and `dialects.py` already map `mysql` and `mariadb`; `UNLINTABLE_OPTIONS` means a file under `ansi-quotes` or `no-backslash-escapes` cannot be linted.
- `tools/record-fixtures.sh:21-39`, `tools/describe-end-to-end.sh:33-59`, `:72-83`, `:137-296`: one arm or function per engine.
- Wording: `Describing/RunDecisions.cs:93-96`, `Describers/ConnectionTexts.cs`, `DescriberRegistry.cs:9`, `Logging/IRunLog.cs:21`, `DescribeFailures.cs`, `DescriberEvents.cs`.
- `Describing/Redaction.cs:33-37` already covers `Password` and `pwd`.  No shared code names an Npgsql or SqlClient type.

## Tool: what a describer is made of (files / lines)

| Folder | Files | Lines | Purpose |
|----|----|----|----|
| `Describing/Describers/` | 24 | 951 | The contract and shared helpers |
| `Describing/Capture/` | 9 | 695 | Capture and replay |
| `Describing/Postgres/` (top) | 21 | 6,279 | Describer, session, connection, live SQL, calls, errors, events, driver logging |
| `Describing/Postgres/Walk/`, `Walk/Expressions/` | 21 | 5,735 | Nullability from plans |
| `Describing/Postgres/Types/`, `Statements/`, `Columns/` | 18 | 2,448 | Types, readers of the text, origins |
| `Describing/SqlServer/` (top) | 12 | 3,418 | As PostgreSQL's top |
| `Describing/SqlServer/Proofs/` | 22 | 5,443 | Proofs of not null from the text |
| `Describing/SqlServer/Statements/`, `Columns/`, `Types/` | 5 | 993 | |
| `Bundles/Renaming/` (neutral) | 26 | 3,110 | Renamer, token check, `IEngineRenaming` |
| `Bundles/Renaming/Postgres/` | 10 | 1,801 | plus `postgres-vocabulary.txt`, 3,912 lines |
| `Bundles/Renaming/SqlServer/` | 4 | 1,824 | The vocabulary is in C#, 1,240 lines |

The contracts a describer implements: `IQueryDescriber` (`Dialect`, `SecretsOf`, `RewriteOf`, `OpenAsync`), `IDescribeSession` (`Server`, `DescribeAsync`), the base `DescriberSession` with `SessionOpening<TRequest, TAnswer>`, `IDescribeExchange.AskAsync`, the call records (sealed `*Request` and `*Answer` records of strings, integers, booleans, lists and nested records, whose method names never change), and `IEngineRenaming`, whose shape `docs/architecture/bundles.md` fixes.

## Tests, scripts and CI

**The scope machinery.**  `pre-commit-validation.sh` (445 lines) reads the uncommitted change, and `tools/test-scopes.txt` (60 lines) maps each path to `none`, `postgres`, `sqlserver` or `both`; no match is `both`.  The tests are one `dotnet test --solution`, on a temporary `.slnf` when an engine is skipped.  What falls to `both` today:

- all of `src/SqlSource/**`, the engine-named files included;
- all of `src/SqlSource.Tool/**` outside the four engine folders;
- `tests/DatabaseTests/TestHarness/**` but `Postgis/`, so `SqlServerContainer.cs` runs PostgreSQL's projects;
- `tests/SqlSource.Testing`, `tests/SqlSource.Tool.Testing` (which holds `PostgresBundleLeaks.cs` and `SqlServerBundleLeaks.cs`), `tests/SqlSource.Repository`, `tests/Fixtures.props`;
- the root build files, the lock files and `tools/test-scopes.txt` itself.

Of the last 300 commits that are not merges, 60 touched an engine's `Describing/` folder, 47 `src/SqlSource`, 36 other tool code, 16 the shared test libraries, 12 shared `Describing/`, 12 the harness.  Its tests are in `tests/SqlSource.Repository.Tests/Validation/`: `TestScopesTests`, `TestScopesFileTests`, `ContainerProjectInputsTests`, `RepositoryRootTests`, and a `RunningProjectTests` in each container project.

**CI today.**  `build.yml` starts 12 jobs together, then `coverage`, then the `ci` gate.  The last 15 green runs, in seconds:

| | Wall | generator | tool | PostgreSQL | SQL Server | PG 14 | SQL 2017 | format analyzers | format style | package | lint | site | templater |
|----|----|----|----|----|----|----|----|----|----|----|----|----|----|
| mean | 624 | 559 | 380 | 257 | 384 | 218 | 315 | 219 | 173 | 200 | 39 | 35 | 49 |
| max | 815 | 772 | 439 | 334 | 468 | 292 | 639 | 287 | 236 | 281 | 122 | 124 | 72 |

A database leg is about half build: PostgreSQL's default leg builds for 76-87 s and tests for 82-83 s; SQL Server's builds for 105-117 s and tests for 196-210 s.  The generator leg was the longest job in 13 of 15 runs.  `tools/pull-test-images.sh` pulls both engines' images in every Docker leg.  `nightly.yml` starts 15 jobs together; its last two runs took 1,861 s and 1,660 s, set by the Windows leg, with SQL Server's sync and async job at 942 s and 705 s.

**What names the two engines.**

- `tools/test-scopes.txt:5`, `:12`, `:14-17`, `:24-42`; `tests/SqlSource.Repository/TestScopes.cs:12-18`, `:105`, `:109-110`, `:124-132`, `:163-167`; `pre-commit-validation.sh:5`, `:109`, `:122-123`, `:191-192`, `:200`, `:214-215`, `:275-276`, `:358`, `:366-367`, `:422-423`.
- `tests/SqlSource.Repository.Tests/Validation/TestScopesFileTests.cs:38-61`, `:83-92`; `TestScopesTests.cs:85`, `:102-110`; `ContainerProjectInputsTests.cs`; `tests/SqlSource.Repository/RepositoryRoot.cs:67-97`.
- `tests/SqlSource.Repository.Tests/CiTestProjectsTests.cs:17-23`, `:34` (exactly 11 test projects).
- `.github/workflows/build.yml:39`, `:234-252`, `:280-289`, `:386-433`, `:437-481`; `.github/workflows/nightly.yml:84-93`, `:228-289`, `:294-347`, `:352-432`, `:437-529`.
- `tools/pull-test-images.sh:20-32`; `tools/record-fixtures.sh:20-41`, `:80-83`; `tools/describe-end-to-end.sh:33-52`, `:137`, `:196`, `:298-299`.
- `tests/DatabaseTests/TestHarness/DefaultImages.cs:15`, `:24`, `:29`; `EngineImage.cs:33-37` and its `retriesCrashAtStart`; `EndToEndEngine.cs:12-17`; `DescriberFixtures.cs:13-16`; `SqlServerContainer.cs:35-42`.
- `tests/DatabaseTests/QueryMethodAllocation/`, both engines in one project, split by a namespace filter.
- `tests/SqlSource.Testing/Generator/Corpus/CorpusEngine.cs:37`, `:74`.
- `tests/SqlSource.Repository.Tests/Documentation/SiteStructureTests.cs:33-39`, `:41-48`, `:80`, `:117` (every tab group has a tab for each database folder); `SupportedVersionsTests.cs:24-25`, `:38`, `:212`; `Diagnostics/DiagnosticsDocumentTests.cs:98`.
- `tests/SqlSource.Tests/TestHarness/EngineImageTests.cs:30-55`.
- Prose: root `AGENTS.md` rule 5, `.github/AGENTS.md`, `tools/AGENTS.md`, `tools/README.md:111`, `tests/DatabaseTests/AGENTS.md`, `.github/workflows/README.md:10`, `:14`, `:18`, `CONTRIBUTING.md:73-87`.

**Room in the `AGENTS.md` files** (bytes, against 8,192, or 16,384 at the root): root 14,573; `src/SqlSource.Tool/Describing/Postgres/AGENTS.md` 7,879; `src/SqlSource.Tool/AGENTS.md` 7,384; `src/SqlSource/AGENTS.md` 7,377; `src/SqlSource.Tool/Describing/AGENTS.md` 7,328; `src/SqlSource.Tool/Describing/SqlServer/AGENTS.md` 7,122.

## What each engine has in tests today

| Artifact | PostgreSQL | SQL Server |
|----|----|----|
| `tests/SqlSource.Tool.Tests/Fixtures/Describers/<engine>` | 71 cases, 1.6 MB | 30 cases, 560 KB |
| `Fixtures/Bundles/<engine>` | 2 cases | 1 case |
| Golden files, `tests/SqlSource.Tests/Generator/Golden/<engine>` | 39 files, 51,822 lines | 38 files, 68,204 lines |
| Database project (`.cs` files / lines / tests) | 136 / 20,111 / 748 | 126 / 19,260 / 684 |
| of it `Describer/` | 35 / 9,587 / 335 | 15 / 4,692 / 136 |
| of it `EndToEnd/` | 66 / 8,766 / 363 | 77 / 11,978 / 490 |
| of it `Realistic/` | 60 cases with `case.json` truth | 57 cases |
| of it `Renaming/` | 4 `.cs` files, 6 tests | 7 `.cs` files, 10 tests |
| Driver-floor project | `Postgres.Npgsql8`, 67 tests | `SqlServer.SqlClient61`, 84 tests |
| Nightly only | `Postgres.SyncAsync`, a namespace of `QueryMethodAllocation` | `SqlServer.SyncAsync`, a namespace of `QueryMethodAllocation` |
| `examples/` | `PostgresExamples`, 12 `.sql`, 10 sidecars | `SqlServerExamples`, 12 `.sql`, 10 sidecars |
| Site | `site/reference/databases/postgresql/`, five pages | `site/reference/databases/sqlserver/`, five pages |

The five pages are `index.md`, `nullability.md`, `types.md`, `libraries.md` and `query-methods.md`.  `EndToEnd/` holds `Queries`, `Types`, `Json`, `NodaTime`, `NetTopologySuite`, `ErrorPaths`, `Reporting`, `app` and `billing`; PostgreSQL adds `gis`, SQL Server `UserClr`.

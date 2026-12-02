# MySQL and MariaDB

**Verdict: feasible for both engines, through one describer over `MySqlConnector` that serves both, and two engines in the generator over shared implementations.**  Server-side prepare (`COM_STMT_PREPARE`) gives a statement's parameter count, its result columns, each column's wire type, its `NOT_NULL` flag and its base table and column, and it executes nothing.  That held on six servers, three of each engine, for 18 canaries, of which each engine's server prepared 13 and refused 5 with error 1064 (the text of two statements, versioned comments, and a statement the engine lacks, such as `NEXT VALUE FOR` on MySQL, which only MariaDB has).  The prepared ones include `DROP TABLE`, `INSERT`, a trigger, a `MODIFIES SQL DATA` stored function and `SLEEP`, and none had a side effect.  The server refuses text of more than one statement in one prepare.  The `NOT_NULL` flag of a base column is computed through joins, views, CTEs and set operations, much as SQL Server's `is_nullable` is, but not that of a computed column: on both engines a literal or a computed column of a view, derived table or CTE keeps `NOT_NULL` on the nullable side of an outer join while every row holds `NULL`.  Counting the describer's source lines only, as SQL Server's describer is counted (9,696 lines, without its renaming or the generator), the describer of both engines together is about 7.1-9.8k lines for a first release and 8.6-12.8k with a later reader of proofs, about the size of SQL Server's; a describer for each engine would be about 13-18k and 16-24k (all inferred, [Difficulty and risks](#difficulty-and-risks)).  The renaming, the generator and the tests come on top, and the tests, fixtures, corpora and images are needed once for each engine.  The top risks:

- **No public API exposes prepare's metadata.**  `MySqlConnector` reads the column and parameter definitions of `COM_STMT_PREPARE` and keeps them internal, and `ExecuteReader(CommandBehavior.SchemaOnly)` executes DML in both drivers.  The describer reads the driver's internals by reflection, pinned by a test of the driver's version, or speaks the protocol itself.
- **Parameter types.**  MySQL infers each parameter's type at prepare, but coarsely (an `INT` column gives `BIGINT`).  MariaDB infers nothing: every parameter is of type `NULL`.  The describer needs an inference of its own from the parameter's context, or MariaDB needs a declaration of every parameter.
- **Wrong "not null" through outer joins, on both engines.**  A literal (`'k'`) or a `COALESCE` with a literal default, and on MySQL also arithmetic and a `CASE` of literals, in a view, derived table or CTE that is read from the nullable side of a `LEFT` or `RIGHT JOIN`, keeps `NOT_NULL` while every row holds `NULL`.  So does such a column when the outer join is inside a view's own definition.  A first release needs a gate that widens these columns ([Column nullability](#column-nullability)).
- **MariaDB's traps.**  MariaDB flags a column of `GROUP BY ... WITH ROLLUP` `NOT NULL` while the rollup rows hold `NULL`, a wrong "not null" on all three versions tested.  Its `EXPLAIN` executed a stored function with side effects, so no plan can be a proof on MariaDB.  `INSERT ... RETURNING` prepares with no columns.

The research was done on 2026-11-29.  Everything marked **verified** was measured on macOS arm64 (Docker 29.8.2, .NET SDK 10.0.401) with the same schema and the same probes on each of these servers:

| Label | Image (exact tag) | Server's version | Role proposed |
|----|----|----|----|
| My 8.4 | `mysql:8.4.13.1` | `VERSION()` = `8.4.13` | MySQL floor |
| My 9.7 | `mysql:9.7.4.1` | `9.7.4` | MySQL default |
| My 26.10 | `mysql:26.10.0.1` | `26.10.0` | MySQL Innovation, an optional "ahead" job |
| Ma 10.11 | `mariadb:10.11.20` | handshake `5.5.5-10.11.20-MariaDB-ubu2204`, `VERSION()` `10.11.20-MariaDB-ubu2204` | MariaDB floor |
| Ma 11.8 | `mariadb:11.8.10` | `11.8.10-MariaDB-ubu2404` | MariaDB nightly |
| Ma 12.3 | `mariadb:12.3.4` | `12.3.4-MariaDB-ubu2404` | MariaDB default |

The drivers were `MySqlConnector` 3.0.0 (MIT) and Oracle's `MySql.Data` 26.10.0 (GPL-2.0 with the Universal FOSS exception).  `mariadb:11.4.14`, the other nightly proposed, was not run; 10.11 and 11.8 bracket it.  The probe programs were throwaway and are not kept: a .NET 10 console over both drivers, a 193-line client of the raw protocol, and a check of batches.  Their SQL and condensed results are quoted where they support a claim.  The probes' database is named `spike`.

## How much the two engines share

**MySQL and MariaDB are best built as two engines over a shared core**, rather than as two separate systems or as one system with switches.  About 85-90% of the measured behaviour is identical, so two separate systems would duplicate most of the code.  One engine with switches would break the codebase's rule that one describable dialect is one `DatabaseEngine` and that a sidecar's `engine` names the dialect, and the measured differences make a MySQL sidecar wrong for MariaDB.

### What is the same

Verified on all six servers unless stated.

- **The describe mechanism.**  `COM_STMT_PREPARE` has the same response layout, the same column-definition packet and the same flags on both.  Prepare executes nothing, and both servers refuse `;`-separated text with error 1064.
- **The driver.**  `MySqlConnector` serves both, with the same code for `Prepare`, its statement splitter, `DbBatch`, `SchemaOnly` (dangerous on both), its exceptions and its connection strings.
- **Base columns' wire types and flags.**  For `SELECT * FROM customers`, all 36 columns have the same wire type, length, decimals and flags on MySQL 9.7 and MariaDB 12.3, except `JSON` (below), the charset id of text columns, and an `UNSIGNED` flag that MariaDB puts on `TIMESTAMP`.
- **Origins** of base columns, outer-joined columns and view columns: `schema`, `org_table` and `org_name`.
- **Nullability.**  In the first set of probes, the same `NOT_NULL` flag on 169 of the 174 columns that MySQL 9.7 and MariaDB 12.3 both accepted, `SELECT *` included.  The five that differ are three `ROLLUP` columns, a plain column beside a window function, and `UUID()`.  Both engines also share the wrong `NOT_NULL` of a literal or `COALESCE` column on the nullable side of an outer join, and differ on arithmetic and `CASE` there (below).
- **Error numbers and SQLSTATEs** of the common failures: 1064/42000 syntax, 1054/42S22 unknown column, 1146/42S02 unknown table, 1052/23000 ambiguous column, 1045/28000 access denied, 1048 `NULL` into a `NOT NULL` column.
- **`DbBatch`**: an unprepared batch stops at the first error (verified on all six servers), and the exception's `BatchCommand` is `null` (observed on My 8.4, My 9.7, Ma 10.11 and Ma 12.3 by a check whose output was not kept; [Generator side](#generator-side)).
- **One schema** for the common part: the probes' schema ran unchanged on all six servers.

### What differs

Verified unless marked.

| Area | MySQL (8.4, 9.7, 26.10) | MariaDB (10.11, 11.8, 12.3) | Consequence |
|----|----|----|----|
| Parameter types at prepare | Inferred, coarse: an integer is `LONGLONG` with the column's signedness, a string `VAR_STRING(65532)`, a decimal `NEWDECIMAL(67,30)`; also `DATETIME(6)`, `YEAR`, `BIT(64)`, `JSON`; `LIMIT ?` is `BIGINT UNSIGNED` and `SELECT ?` `VAR_STRING` | Always type `NULL`, length 0 | MariaDB needs the describer's own inference or declarations; MySQL gets exact types from the same inference |
| `INSERT`/`DELETE ... RETURNING` | Not supported (1064) | Supported, but prepare reports 0 columns; the columns appear only at execution | MariaDB only: describe `RETURNING` by a rewrite, or refuse it |
| Nullability under `WITH ROLLUP` | A grouped column is nullable (correct) | A grouped plain column is flagged `NOT_NULL` while rows hold `NULL` (wrong) | MariaDB only: a widening rule, gated on the word `ROLLUP` |
| A computed column of a view, derived table or CTE on the nullable side of an outer join | Wrong `NOT_NULL` for a literal, arithmetic, `COALESCE` with a literal default and a `CASE` of literals | Wrong `NOT_NULL` for a literal and `COALESCE` with a literal default; arithmetic and `CASE` are wrong only when the view is inner-joined inside a parenthesised group on the nullable side | Both engines: an outer-join gate widens such columns |
| A plain column beside a window function | `NOT_NULL` kept | Flag dropped (over-nullable) | Noise only |
| `UUID()` | Nullable | Nullable on 10.11, `NOT_NULL` on 11.8 and 12.3 | Version-dependent sidecar |
| An outer join made inner by a null-rejecting `WHERE` | Nullable at prepare and at execution | Nullable at prepare, `NOT_NULL` in the execution metadata | Neither narrows at prepare; a proof from the text is needed for both |
| Origin of a column of a derived table or CTE | The base table (`spike.customers.id`) | The alias as if it were a table (`spike.x.id`) | MariaDB: check `org_table` against the catalog before trusting it |
| `JSON` column's wire type | `JSON` (245) | `LONGTEXT` (`BLOB`, 252) with extended format `json`, plus a `json_valid()` check constraint | One C# type (`string`); MariaDB's sidecar name needs the catalog |
| Extended type info (`MARIADB_CLIENT_EXTENDED_TYPE_INFO`) | n/a (a capability of MariaDB's) | Offered and granted: `uuid`, `inet4`, `inet6`, `point`, format `json` | `MySqlConnector` does not request it, so these arrive as `CHAR` or `LONGTEXT`; base columns use the catalog |
| `UUID`, `INET4`, `INET6` | Not types (1064) | Types (10.11 and later) | MariaDB-only rows of the map |
| `VECTOR(n)` | Wire type 242 (9.x; not in 8.4), read by `MySqlConnector` as `ReadOnlyMemory<float>` | `VARBINARY` with no extended name (11.8 and later; not in 10.11), read as `byte[]` | Flavour rows; MariaDB needs the catalog (`COLUMN_TYPE` = `vector(3)`) |
| An integer literal, `LENGTH()`, `TRUE` | `BIGINT` | `INT` | The same SQL gives `long` on MySQL and `int` on MariaDB: sidecars are per engine |
| `NOW()` | `DATETIME` | `DATETIME` on 10.11, `TIMESTAMP` on 11.8 and 12.3 | Version-dependent sidecar, same C# type |
| Default `sql_mode` | `ONLY_FULL_GROUP_BY, STRICT_TRANS_TABLES, NO_ZERO_IN_DATE, NO_ZERO_DATE, ERROR_FOR_DIVISION_BY_ZERO, NO_ENGINE_SUBSTITUTION` | `STRICT_TRANS_TABLES, ERROR_FOR_DIVISION_BY_ZERO, NO_AUTO_CREATE_USER, NO_ENGINE_SUBSTITUTION` (no `NO_ZERO_DATE`) | MariaDB returns `0000-00-00`, which both drivers refuse to convert to `DateTime` by default |
| Default collation | `utf8mb4_0900_ai_ci` | `utf8mb4_general_ci` (10.11), `utf8mb4_uca1400_ai_ci` (11.8 and later; wire id 224) | Read at open as a setting |
| Syntax of one engine only | `LATERAL`, `->>`, `TABLE t`, `VALUES ROW(...)`, `GROUPING()`; `$...$` strings (a rule of the lexer, not probed) | `RETURNING`, `CREATE SEQUENCE` and `NEXT VALUE FOR`, `FOR SYSTEM_TIME`, `/*M! */` | Realistic corpora and lexer cases per engine; the lexer already tells the two apart |
| `EXPLAIN` | `TRADITIONAL` and JSON format 1 on 8.4; `TREE` and JSON format 2 on 9.7 and 26.10 (`@@explain_json_format_version`); no side effect observed | A JSON format of its own, no `TREE`; `EXPLAIN` executed `f_side()` in a derived table | No `EXPLAIN` on MariaDB; two formats on MySQL already |
| Keywords (`information_schema.KEYWORDS`) | 760 (9.7) | 696 (12.3) | 580 shared, 180 MySQL-only, 116 MariaDB-only: two renaming vocabularies |
| Version string | `9.7.4` | `5.5.5-10.11.20-MariaDB-...` in the handshake before 11.0, `12.3.4-MariaDB-...` after; MariaDB also clears the `CLIENT_MYSQL` capability bit | Reliable detection of the engine at open |
| Error messages | `Unknown column 'x' in 'field list'` | `... in 'SELECT'` | Never key on text; numbers above about 1900 diverge (MariaDB's 4161 "Unknown data type") |

### The recommendation and its seams

**Tool: one describer, registered twice.**

- One namespace, `SqlSource.Tool.Describing.MySql`, holds one `MySqlFamilyDescriber(SqlDialect dialect)`, and [`ToolHost`](../../../src/SqlSource.Tool/ToolHost.cs) registers `new MySqlFamilyDescriber(SqlDialect.MySql)` and `new MySqlFamilyDescriber(SqlDialect.MariaDb)`.  [`DescriberRegistry`](../../../src/SqlSource.Tool/Describing/Describers/DescriberRegistry.cs) allows this as it is: it refuses only two describers of one dialect.
- [`CallRecordTests`](../../../tests/SqlSource.Tool.Tests/Describing/Capture/CallRecordTests.cs)' `Under` gains the one namespace.
- **The facts that differ live in one record, `MySqlFlavour`**, chosen by the dialect and checked against the server at open, in place of `if (mariadb)` spread through the code.  A new difference becomes a new member, with a fixture on each engine.  Its members:
  - where parameter types come from (the server, or nowhere);
  - whether `RETURNING` is rewritten;
  - the `ROLLUP` widening rule;
  - how the origin of a derived table's column is recognised;
  - the rules for the names of `JSON`, `UUID`, `INET4`, `INET6` and `VECTOR`;
  - the error numbers of one engine only;
  - the settings read at open: `@@sql_mode`, the collation, and `@@explain_json_format_version` if `EXPLAIN` is ever used.
- **The call names and records are shared.**  A capture's `engine` already tells the two apart, and replay keys on the request, so one vocabulary of calls serves both.  Fixtures are recorded per engine, under `tests/SqlSource.Tool.Tests/Fixtures/Describers/mysql/` and `.../mariadb/`, beside the existing `postgres/` and `mssql/`.
- **Renaming has one `IEngineRenaming` class with a flavour parameter**, and [`EngineRenamings.For`](../../../src/SqlSource.Tool/Bundles/Renaming/EngineRenamings.cs) returns one instance for each engine, since it keys on `DatabaseEngine` and [`IEngineRenaming`](../../../src/SqlSource.Tool/Bundles/Renaming/IEngineRenaming.cs)'s `Dialect` is one value.  The field rules are shared, since the call records are.  There are two vocabularies, each generated from its engine's floor and default images' `information_schema.KEYWORDS` (verified: 734 words on MySQL 8.4, 760 on 9.7, 696 on MariaDB 10.11 and 12.3) and, on MariaDB, `information_schema.SQL_FUNCTIONS` (read; its size was not recorded), and checked by a `VocabularyTests` in each engine's database tests, as [`SqlServerVocabulary`](../../../src/SqlSource.Tool/Bundles/Renaming/SqlServer/SqlServerVocabulary.cs) is.  [Bundles and replay](../../architecture/bundles.md#the-engines-contract) has the engine's part of the renaming.

**Generator: two `DatabaseEngine` members over shared implementations.**  The recipe is [adding a database engine](../../architecture/generator.md#adding-a-database-engine); what MySQL and MariaDB change in it:

- **[`DatabaseEngine`](../../../src/SqlSource/Settings/DatabaseEngine.cs) gains `MySql` and `MariaDb`.**  That keeps every existing rule:
  - [`SqlDescribableDialects`](../../../src/SqlSource/Parsing/SqlDescribableDialects.cs)' `DialectOf` stays one-to-one, `EngineOf` moves `MySql` and `MariaDb` out of the arm that gives undescribable dialects PostgreSQL's rules, and `EngineOf_DescribableDialects_EachHasAnEngineOfItsOwn` in [`SqlDescribableDialectsTests`](../../../tests/SqlSource.Tests/Parsing/SqlDescribableDialectsTests.cs) passes.
  - [`SidecarChecker`](../../../src/SqlSource/Generation/Sidecars/SidecarChecker.cs)'s rule that an entry's `engine` is the dialect's canonical name (`mysql`, `mariadb`) holds.
  - The renaming's `Dialect` is one value per instance.
  - The site's folder of five pages per database holds.
- **Each switch that IDE0072 lists gets `DatabaseEngine.MySql or DatabaseEngine.MariaDb => <shared>`.**  The build lists every one, and the [recipe](../../architecture/generator.md#adding-a-database-engine) names most of them.  Among them are [`ParameterBinder.For`](../../../src/SqlSource/Generation/Emitting/ParameterBinder.cs), [`ExecutionCapabilityRules.Of`](../../../src/SqlSource/Generation/Emitting/QueryMethods/ExecutionCapabilityRules.cs), [`ListWriter.LimitOf`](../../../src/SqlSource/Generation/Emitting/QueryMethods/Lists/ListWriter.cs), [`ListNames`](../../../src/SqlSource/Generation/Methods/ListNames.cs) (identifiers of up to 64 characters on both, read in the docs), [`PropertyNames`](../../../src/SqlSource/Generation/Models/PropertyNames.cs) (no default schema on either: a database is a schema), [`TypeKeys`](../../../src/SqlSource/Settings/TypeOverrides/TypeKeys.cs) (one normalizer) and [`ConverterTargets`](../../../src/SqlSource/Generation/Converters/ConverterTargets.cs); `DriverProbes.Of`, `LibraryRows`, `LibraryProbe`, `QueryTyper`, `ConversionPlanner`, `ReportDrivers`, `SidecarChecker.HasTypeMap`, `TypeOverrideGrammar`, `TypeDiagnostics`, `MethodPlanner`, `SqlSourceGenerator`, `BundleDescribers` and `SampleSql` have arms too, as do `DatabaseEngineExtensions`' `DriverName` and `ConnectionTypeText`, which give `MySqlConnector` and `MySqlConnector.MySqlConnection` for both engines.
- **One type map, `MySqlTypeMap`**, in `src/SqlSource/Generation/Types/Maps/`, takes the engine for its few flavour rows: `uuid`, `inet4`, `inet6` and `vector`.
- **The sidecar has one `MySqlType` record and one `$defs/mysqlType`** in [`schemas/sidecar-v1.schema.json`](../../../schemas/sidecar-v1.schema.json), beside `postgresType` and `mssqlType`, selected for `engine` = `mysql` or `mariadb`.  [`SidecarTypeReader`](../../../src/SqlSource/Snapshot/Reading/SidecarTypeReader.cs), which switches on the entry's engine string, gains one arm for `mysql` and `mariadb` that reads the shared record.  [`SidecarWriter`](../../../src/SqlSource/Snapshot/SidecarWriter.cs)`.WriteType` and [`SidecarComparer`](../../../src/SqlSource/Snapshot/SidecarComparer.cs)`.Type` switch on the record's type (`PostgresType`, `SqlServerType`), so each gains one `MySqlType` arm and no engine string.
- **`DriverEngineOf` must change.**  The private `DriverEngineOf` of [`ConnectionResolver.Resolving.cs`](../../../src/SqlSource/Generation/Repositories/ConnectionResolver.Resolving.cs) maps a driver's namespace to one engine (`Npgsql.` to PostgreSQL, `Microsoft.Data.SqlClient.` to SQL Server).  `MySqlConnector.` serves both engines, as `MySql.Data.MySqlClient.` would if that driver were ever accepted.
  - The smallest change returns the existing `[Flags]` [`MethodEngines`](../../../src/SqlSource/Generation/Methods/MethodEngines.cs): `MySqlConnector.` gives `MethodEngines.MySql | MethodEngines.MariaDb`.
  - Its two callers then test membership, with `MethodEngines.None` in place of today's `null` for a type of neither driver:
    - the candidate check in `ConnectionResolver.Resolving.cs`, which refuses a candidate of another engine's driver, tests `engines != MethodEngines.None && (engines & database.Engine.ToMethodEngines()) == 0` in place of `other != database.Engine`;
    - `IsForDatabase` in [`ConnectionResolver.SharedTiers.cs`](../../../src/SqlSource/Generation/Repositories/ConnectionResolver.SharedTiers.cs), which accepts a shared mark, tests `engines == MethodEngines.None || (engines & database.Engine.ToMethodEngines()) != 0` in place of `engine == database.Engine`.
  - That is a few dozen lines with tests (inferred).  A wanted consequence: a repository whose connection is a `MySqlConnector.MySqlConnection` may hold both MySQL and MariaDB queries.
- **`MethodEngines` gains two bits**, given by `DatabaseEngineExtensions`, and the check that a type's queries have their driver (`SQLSRC273`) maps both to the `MySqlConnector` assembly.
- **[`DriverProbes`](../../../src/SqlSource/Generation/Types/Drivers/IDriverProbe.cs)`.Of`** gains one `MySqlConnector` probe that both arms use.

**Why not the alternatives.**

- *Two separate systems*: the protocol, driver, base column types, flags, origins, error numbers and batch behaviour are the same, so the second describer would copy 85-90% of the first, and the two would drift.
- *One engine with switches*: it requires changing `SqlDescribableDialects.DialectOf` and its test, the renaming's `Dialect`, and `SidecarChecker`'s rule that an entry's engine is the dialect's name.  It would also record one sidecar for both servers, which the differences above make wrong: parameter types, the types of expressions (`long` against `int` for a literal), `RETURNING` and the `ROLLUP` flag.

**What exists twice under this split** is only what is written in each engine's idiom or recorded on each server: the realistic corpora, the describer fixtures, the golden corpus's rows, the site's folders, the example projects, the images and CI legs, and the renaming vocabularies.

## Testing

### Versions and lifecycles

As of 2026-11-29, read in the sources listed at the end.

- MySQL moved to calendar versions (YY.M) after 9.7, the last sequentially numbered line; only 9.7 upgrades into 26.x.
- **MySQL 8.4 LTS**: released 2024-04-30, premier support to 2029-04-30, extended to 2032-04-30.  Latest 8.4.13.
- **MySQL 9.7 LTS**: released 2026-04-21, premier support to 2031-04-30, extended to 2034-04-30.  Latest 9.7.4, Docker Hub's `lts`.
- **MySQL 26.10 Innovation**: released 2026-10-20, supported until the next Innovation release; Docker Hub's `latest` and `innovation`.  26.7 reached its end of life on 2026-10-20.
- **MySQL 8.0** reached its end of life on 2026-04-30; Docker Hub dropped its tags, and the last image is `mysql:8.0.46`.
- MariaDB's LTS releases now get 3 years of support; 11.4 and earlier kept 5.

| MariaDB LTS | Released | End of life | Latest tag |
|----|----|----|----|
| 10.6 | 2021-07-06 | 2026-07-06 (ended); final release 10.6.28 | `mariadb:10.6.28` |
| 10.11 | 2023-02-16 | 2028-02-16 | `mariadb:10.11.20` |
| 11.4 | 2024-05-29 | 2029-05-29 | `mariadb:11.4.14` |
| 11.8 | 2025-06-04 | 2028-06-04 | `mariadb:11.8.10` |
| 12.3 | 2026-05-28 | 2029-06-12 | `mariadb:12.3.4` (`lts`) |

MariaDB's own maintenance table and endoflife.date both give 2029-06-12 for 12.3's community end of life, a little over three years after its GA (checked on 2026-11-29).

MariaDB's rolling line is 13.1 (`latest`, end of life 2027-03-31), with 13.2 at release candidate.

### Images proposed

| Engine | Floor | Default | Nightly | Excluded |
|----|----|----|----|----|
| MySQL | `mysql:8.4.13.1` | `mysql:9.7.4.1` | None: no supported major lies between the two LTS lines.  An optional "ahead" job on `mysql:26.10.0.1` catches 26.x drift, at the cost of a pin that changes every quarter | 8.0 (ended) |
| MariaDB | `mariadb:10.11.20` | `mariadb:12.3.4` | `mariadb:11.4.14`, `mariadb:11.8.10` | 10.6 (ended); the rolling 13.x, which could be an optional "ahead" job |

Measured (verified on arm64; start-up is from `docker run`, after the pull, until a query over TCP succeeds):

| Image | amd64 / arm64 | Compressed size | Start-up | RAM |
|----|----|----|----|----|
| `mysql:8.4.13.1` (same digest as `8.4.13`) | yes / yes | 231 / 226 MB | 15 s | about 434 MiB |
| `mysql:9.7.4.1` (also `9.7.4`, `9.7`, `lts`) | yes / yes | 263 / 259 MB | 17 s | about 440 MiB |
| `mysql:26.10.0.1` (also `latest`, `innovation`) | yes / yes | 292 / 288 MB | not timed | not measured |
| `mariadb:10.11.20` | yes / yes (also ppc64le, s390x) | about 100 MB | 8 s | about 78 MiB |
| `mariadb:12.3.4` | yes / yes (also ppc64le, s390x) | about 100 MB | 10 s | about 101 MiB |

All six images started cleanly on arm64.

### Pinning

- **MySQL has four-part hotfix tags.**  The three-part tag `8.4.13` was re-pointed to the `8.4.13.1` build, yet `VERSION()` still says `8.4.13`.  A pin names the four-part tag when one exists.  A test that compares an image with the build its server reports, as `SqlServerContainer.ImageBuilds` in [`SqlServerContainer.cs`](../../../tests/DatabaseTests/TestHarness/SqlServerContainer.cs) does, cannot see the hotfix.
- MySQL images are Oracle Linux 9 by default; `-oraclelinux9` and `-oracle` variants exist.
- **MariaDB's version string carries the base OS** (`-ubu2204` on 10.11, `-ubu2404` on 11.x and 12.x, 13.x on "resolute"), so a check of the version parses it.  Before 11.0 the handshake's version starts with `5.5.5-`, while `VERSION()` does not.

### Packages and drivers

- `Testcontainers.MySql` 4.17.0 and `Testcontainers.MariaDb` 4.17.0, both MIT, are the latest on NuGet.  The repository pins `Testcontainers.PostgreSql` and `Testcontainers.MsSql` at 4.16.0 in [`Directory.Packages.props`](../../../Directory.Packages.props), and the modules share the `Testcontainers` core package, so the new modules and the existing ones must be pinned at one version: either the new ones at 4.16.0 or all of them moved to 4.17.0.
- **`MySqlConnector`** 3.0.0: MIT, 282.0M downloads, targets net8.0, net10.0, netstandard2.0 and 2.1 among others.  Its own integration tests cover MySQL 8.4, 9.7 and 26.10, and MariaDB 10.11, 11.4, 11.8 and 12.3.
- **`MySql.Data`** 26.10.0 (Oracle): 160.6M downloads, licence `GPL-2.0-only WITH Universal-FOSS-exception-1.0`, and it pulls in BouncyCastle, Google.Protobuf, K4os LZ4, ZstdSharp and System.Configuration.ConfigurationManager.  It does not target MariaDB.  Shipping a GPL component in an MIT tool that closed-source users run is a licensing question that `MySqlConnector` avoids.
- **Recommendation: `MySqlConnector`** for the describer and for generated code (reasons in [Generator side](#generator-side)).

### Setup quirks

Verified.

- MySQL images run with binary logging on, so `CREATE FUNCTION` needs `SET GLOBAL log_bin_trust_function_creators = 1` or a `DETERMINISTIC` or `READS SQL DATA` declaration.
- `mariadb:10.11.20` serves no TLS, so `MySql.Data` with `SslMode=Required` fails to connect.
- MySQL 9.x removed `mysql_native_password` (read); MariaDB's root uses it.  A client of the raw protocol needs `caching_sha2_password` for MySQL (its fast path, after a cached login, was verified).

### The harness and CI

- **One `MySqlFamilyContainer` base** in `tests/DatabaseTests/TestHarness/` with each engine's images, beside [`DefaultImages`](../../../tests/DatabaseTests/TestHarness/DefaultImages.cs) and [`EngineImage`](../../../tests/DatabaseTests/TestHarness/EngineImage.cs).
- **One database-test project per engine** fits [`TestScopes`](../../../tests/SqlSource.Repository/TestScopes.cs) and [`CiTestProjectsTests`](../../../tests/SqlSource.Repository.Tests/CiTestProjectsTests.cs), which name engines.  One project run twice with an engine variable fits the shared describer better, but the scope grammar of [`tools/test-scopes.txt`](../../../tools/test-scopes.txt) (`none`, `postgres`, `sqlserver`, `both`) and its tests would have to grow either way.
- **Fixtures**: `tools/record-fixtures.sh mysql` and `mariadb` ([`record-fixtures.sh`](../../../tools/record-fixtures.sh)), the 18 canaries of [Describing without executing](#describing-without-executing) in each engine's `Describer/SafetyTests.cs` as in [SQL Server's](../../../tests/DatabaseTests/SqlServer/Describer/SafetyTests.cs) (the versioned-comment pair differs by engine), a `ROLLUP` case pinned on MariaDB, a wrong-server case, and a versioned-comment case for the `check` step.
- **Realistic corpora differ by engine**: `RETURNING`, sequences and system versioning for MariaDB; `LATERAL`, `->>`, `TABLE`, `VALUES ROW` and `GROUPING()` for MySQL.
- **Root [`AGENTS.md`](../../../AGENTS.md) is near its cap**: 15,121 bytes of the 16,384 that [`AgentsFileTests`](../../../tests/SqlSource.Repository.Tests/Documentation/AgentsFileTests.cs) allows on 2026-11-29.  Rule 5 lists every image of each engine, so two more engines' bullets do not fit without restructuring it (inferred).

## Describing without executing

**The mechanism.**  `COM_STMT_PREPARE` returns a statement id, the parameter count, one column-definition packet per parameter, and one column-definition packet per result column.  A column definition holds the schema, the alias table, `org_table`, the alias name, `org_name`, the charset, the length, the wire type, the flags (`NOT_NULL`, `UNSIGNED`, `BINARY`, `ENUM`, `SET`, `BLOB`, `PRI`, `AUTO_INC` and others) and the decimals.  `COM_STMT_CLOSE` frees it.  The layout was read in the MySQL and MariaDB protocol docs and verified by parsing it with a raw client.

**Canaries** (verified on all six servers, each through the raw protocol and through `MySqlConnector`'s `Prepare()`).  The state checked before and after each prepare: the rows of `canary`, the rows of `side_log`, whether `created_by_prepare` exists, the rows of `orders`, whether `GET_LOCK` is held, and the sequence's next value.  `f_side()` is a `MODIFIES SQL DATA` function that inserts into `side_log`, `p_side()` a procedure that does, and an `AFTER INSERT` trigger on `orders` does too.  Each engine's raw prepare accepted 13 of the 18 and refused 5 with 1064: on MySQL the two texts of two statements, the `/*!50000` comment, `NEXT VALUE FOR` (MariaDB's syntax) and `SET`; on MariaDB the same, but `/*M!` in place of `NEXT VALUE FOR`.  No canary had a side effect, prepared or refused.

| Text prepared | Raw `COM_STMT_PREPARE` | `MySqlConnector.Prepare()` | Side effect |
|----|----|----|----|
| `SELECT 1; DROP TABLE canary` | 1064 on all six | Split client-side into 2 statements, both prepared | None |
| `SELECT id FROM customers WHERE id = @id; INSERT INTO canary VALUES (99)` | 1064 | 2 statements prepared | None |
| `SELECT 1 /*!50000 ; DROP TABLE canary */` | 1064: the server reads the versioned comment as SQL | 1064 | None |
| `SELECT 1 /*M! ; DROP TABLE canary */` | MySQL: prepared (a plain comment); MariaDB: 1064 | Same | None |
| `INSERT INTO canary VALUES (1)`, `DROP TABLE canary`, `CREATE TABLE created_by_prepare (id INT)`, `CALL p_side()`, `INSERT INTO orders (customer_id, total) VALUES (1, 1)` | Prepared | Prepared | None: no rows, the table still exists, no new table, the trigger did not fire |
| `SELECT f_side() AS x`, `SELECT id FROM customers WHERE id = (SELECT f_side())`, `SELECT x FROM (SELECT f_side() AS x) d`, `INSERT INTO canary SELECT f_side()` | Prepared | Prepared | None: `side_log` stayed empty |
| `SELECT SLEEP(3) AS s`, `SELECT id FROM customers WHERE id = (SELECT SLEEP(3))` | Prepared in 0 ms | Prepared | None |
| `SELECT GET_LOCK('spike_lock', 0) AS l` | Prepared | Prepared | Lock not held |
| `SELECT NEXT VALUE FOR seq1 AS n` (MariaDB) | Prepared | Prepared | The sequence moved only by the checker's own reads, one per check |
| `SET @spike_v = f_side()` | 1064 | 1064 | None (an artifact: the probe rewrote `@spike_v` to `?`) |
| DDL prepared inside an open transaction that holds an uncommitted `INSERT` | n/a | Prepared | No implicit commit: the `INSERT` rolled back with the transaction |

**What does execute** (verified; the describer must never use it):

- **`ExecuteReader(CommandBehavior.SchemaOnly)`** runs the statement under `SET STATEMENT sql_select_limit=0 FOR ...` or after `SET sql_select_limit=0;` (read in `MySqlConnector`'s `SingleCommandPayloadCreator`).  A canary `INSERT` ran through `MySqlConnector` on all six servers, and through `MySql.Data` on My 8.4, 9.7 and 26.10 and Ma 11.8 and 12.3.  On Ma 10.11, `MySql.Data` did not connect, because it required TLS.
- **MariaDB's `EXPLAIN`** ran `f_side()` inside a one-row derived table and wrote a `side_log` row, on all three versions.  The plan shows `access_type: system`: the derived table was materialised during optimisation.  MySQL's `EXPLAIN` of the same three function canaries had no side effect, which was observed, not proven.

```sql mariadb
EXPLAIN FORMAT=JSON SELECT x FROM (SELECT f_side() AS x) d
-- side_log rows before -> after: MySQL 8.4, 9.7, 26.10: 0 -> 0; MariaDB 10.11, 11.8, 12.3: 0 -> 1
```

**The argument that nothing runs.**  The describer's case, as [SQL Server's](../../architecture/sqlserver-describer.md#why-a-query-cannot-run-a-statement) and [PostgreSQL's](../../architecture/postgres-describer.md#why-a-query-cannot-run-a-statement) are made:

1. The user's text reaches the server only through `COM_STMT_PREPARE`, by `MySqlCommand.Prepare()` with `CommandType.Text`, never through `COM_QUERY` or `COM_STMT_EXECUTE`.
2. Before sending, a check of the lexer refuses a second statement (`SQLSRC230`, [query holds more than one statement](../../../site/diagnostics.md#sqlsrc230)).
3. After preparing, the describer refuses unless `MySqlConnector` produced exactly one prepared statement.  The splitter is the driver's, not the server's, but each piece goes to a prepare of its own, and prepare executes nothing.
4. The server refuses text of more than one statement within one prepare, independently.
5. The describer forces `IgnorePrepare=false` in its own connection string.  When the user's says `true`, `Prepare()` does nothing and nothing is learnt, so the describer treats a missing prepared statement as a bug, never as "no columns".
6. No `EXPLAIN` on MariaDB.  On MySQL, `EXPLAIN` only if a later decision adds a proof from the plan, with canaries of its own.
7. Optionally, the session runs in a transaction that is rolled back, as PostgreSQL's does.  It is not needed for safety, since prepare has no side effects and DDL's prepare does not commit, but it is cheap.
8. Every statement is closed (`COM_STMT_CLOSE`, or a reset or close of the connection): `max_prepared_stmt_count`, 16,382 by default across the server (read in the docs), is a shared resource.

## Parameter types

Verified, from the parameter column definitions of `COM_STMT_PREPARE`:

| Probe | MySQL 8.4 | MySQL 9.7 and 26.10 | MariaDB (all three) |
|----|----|----|----|
| `SELECT @p` | `VAR_STRING(65532)` | Same | `NULL` |
| `id = @id` (`INT`) | `LONGLONG`, signed | Same | `NULL` |
| `name = @name` (`VARCHAR(100)`) | `VAR_STRING(65532)` | Same | `NULL` |
| `price > @price` (`DECIMAL(10,2)`) | `NEWDECIMAL(67,30)` | Same | `NULL` |
| `created < @created` (`DATETIME(6)`) | `DATETIME(104,6)`, no `BINARY` flag | `DATETIME(26,6) BINARY` | `NULL` |
| `status = @status` (`ENUM`) | `VAR_STRING` | Same | `NULL` |
| `big = @big` (`BIGINT UNSIGNED`) | `LONGLONG UNSIGNED` | Same | `NULL` |
| `active = @active` (`TINYINT(1)`) | `LONGLONG` | Same | `NULL` |
| `doc = @doc` (`JSON`) | `JSON` | Same | `NULL` |
| `LIMIT @lim` | `LONGLONG UNSIGNED` | Same | `NULL` |
| `INSERT ... VALUES (@score, @yr, @bits)` (`INT UNSIGNED`, `YEAR`, `BIT(8)`) | `LONGLONG UNSIGNED`, `YEAR`, `BIT(64)` | Same | `NULL` |
| `id + @a`, `CONCAT(name, @b)`, `COALESCE(@c, 0)` | `LONGLONG`, `VAR_STRING`, `LONGLONG` | Same | `NULL` |
| `CALL p_orders(@cid)` (`IN cid INT`) | `LONGLONG` | Same | `NULL` |

- **MySQL infers a category, not the column's facets.**  Every integer is `BIGINT` with the column's signedness, every decimal is `DECIMAL(65,30)`, and every string is the longest `VARCHAR`.  `TINYINT(1)` is not recognised as a boolean.  This is the resolution of parameter types at prepare introduced in MySQL 8.0.22 (read in its release notes, not fetched).
- **MariaDB gives nothing.**  A MariaDB describer takes types from `-- param:` declarations or infers them itself.  Validating a declared type by preparing `SELECT CAST(? AS <declared>)` was not tested, and `CAST` accepts only some type names (`SIGNED`, `CHAR(n)`, `DECIMAL(p,s)` and so on), so declared column types such as `INT UNSIGNED` or `VARCHAR(100)` would need a mapping.
- **Recommended: a shared reader of each parameter's context, in the shared core** (inferred design).
  - It recognises `<column> <comparison> @p`, `@p <comparison> <column>`, `<column> IN (@p, ...)`, `INSERT INTO t (cols) VALUES (@p, ...)`, `UPDATE ... SET col = @p`, and `LIMIT` and `OFFSET @p`.
  - It resolves `<column>` through the prepared statement's own column origins and `information_schema.COLUMNS.COLUMN_TYPE`, and falls back to the server's answer on MySQL, or to a refusal or a request for a declaration on MariaDB.
  - On MySQL it narrows `BIGINT` to the column's `INT`, and `DECIMAL(65,30)` to `DECIMAL(10,2)`.
  - About 1.5-2.5k lines (inferred).  It is the main cost that MariaDB adds, and it serves MySQL too.

**Placeholders.**  `MySqlConnector` accepts `@name`, `?name` and positional `?`, and rewrites `@name` itself.  Unprepared commands, which generated code sends, have their values interpolated client-side as literals into `COM_QUERY`; prepared commands have the text rewritten to `?`.

- `@name` collides with MySQL's user variables.  With `AllowUserVariables=false`, the default, an unbound `@x` throws "Parameter '@x' must be defined", which protects generated code; the cost is that SqlSource's queries cannot use user variables.  `SELECT ... INTO @var` cannot be expressed either, since `@var` is read as a parameter.
- **`MySqlConnector` does not look inside comments** (verified).  `SELECT 1 /*!50000 + @p */` is sent with `@p` untouched; the server runs the versioned comment and reads the user variable `@p`, which is `NULL`, so the query returned `NULL` on MySQL 9.7.  `/*M! + @p */` on MariaDB did the same.  SqlSource's lexer reads both comments as SQL (`CreateMySqlFamily` in [`SqlDialectRules`](../../../src/SqlSource/Parsing/SqlDialectRules.cs)), so the lexer and the driver disagree.
- **The describer therefore needs a `check` step**, as PostgreSQL's [check against Npgsql](../../architecture/postgres-describer.md#the-check-against-npgsql) is.  The parameter names that `MySqlConnector` parsed are readable by reflection as `ParsedStatement.ParameterNames` (verified); the check compares them with the lexer's and refuses on disagreement (`SQLSRC231`, [parameters are read differently](../../../site/diagnostics.md#sqlsrc231)).

Parameter lexing, `@p` bound to 7 (verified on MySQL 9.7, and on MariaDB where stated; "names" is what `MySqlConnector` parsed, "exec" the text protocol's result):

| SQL | Names | Exec |
|----|----|----|
| `SELECT 1 /*!50000 + @p */ AS x` | none | `NULL`: the server ran the comment, `@p` a user variable (MariaDB the same) |
| `SELECT 1 /*M! + @p */ AS x` | none | MySQL `1`; MariaDB `NULL` |
| `SELECT 'it\'s @p' AS x, @p AS y` | `@p` | `it's @p`, `7` |
| `SELECT 1 AS x --@p` | `@p` | 1064: `--` without a space is no comment; the driver substituted the value |
| `SELECT 1 AS x # @p` | none | `1` |
| `SELECT "@p" AS x, @p AS y` | `@p` | `@p`, `7` |

Backslash escapes, `#` comments, and backtick and `"` strings agreed.  The lexer already has options for the SQL modes that change them, `AnsiQuotes` and `NoBackslashEscapes` in [`SqlDialectOptions`](../../../src/SqlSource/Parsing/SqlDialectOptions.cs); comparing them with the `@@sql_mode` read at open is a check the describer could add (inferred).

## Column types

Wire metadata verified on all six servers; the C# type is `MySqlConnector`'s runtime type, verified with `GetFieldType` and `GetFieldValue<T>` on MySQL 9.7 and MariaDB 12.3.  The proposed map:

| SQL type | Wire | C# (`MySqlConnector`) | Notes |
|----|----|----|----|
| `TINYINT(1)`, `BOOL` | `TINY`, length 1 | `bool` | The two are indistinguishable.  Depends on `TreatTinyAsBoolean` (default true) in the user's connection string; `GetFieldValue<bool>` and `<sbyte>` both work |
| `TINYINT`, `TINYINT UNSIGNED` | `TINY` length 4, or 3 with `UNSIGNED` | `sbyte`, `byte` | |
| `SMALLINT`, `MEDIUMINT`, `INT`, `BIGINT`, each also `UNSIGNED` | `SHORT`, `INT24`, `LONG`, `LONGLONG` | `short`, `int`, `int`, `long`; `ushort`, `uint`, `uint`, `ulong` | `MEDIUMINT` is `int` in `MySql.Data` too |
| `BIT(n)`, `BIT(1)` | `BIT` with `UNSIGNED` | `ulong` in both drivers | `BIT(1)` is not `bool` |
| `DECIMAL(p,s)` | `NEWDECIMAL`, length p+2 | `decimal` | A value of `DECIMAL(65,30)` overflows `System.Decimal`: `FormatException` in `MySqlConnector`, `OverflowException` in `MySql.Data`, even through `GetString`.  Precision above 28 needs `MySqlDecimal` (`MySqlConnector` 2.1 and later) or a cast to text |
| `FLOAT`, `DOUBLE` | Decimals 31 | `float`, `double` | |
| `DATE` | `DATE` | `DateOnly` (`MySqlConnector` 2.0 and later); `DateTime` also reads | `MySql.Data`'s `GetFieldValue<DateOnly>` throws `InvalidCastException` |
| `TIME(fsp)` | `TIME`, decimals = fsp | `TimeSpan` | `TimeOnly` reads through `MySqlConnector`, but `TIME` ranges over ±838 hours, so `TimeSpan` is the safe map |
| `DATETIME(fsp)` | `DATETIME`, decimals = fsp | `DateTime`, kind unspecified | |
| `TIMESTAMP(fsp)` | `TIMESTAMP` (MariaDB adds `UNSIGNED`) | `DateTime`; `DateTimeOffset` also reads | The session's time zone governs the value |
| `YEAR` | `YEAR` with `UNSIGNED, ZEROFILL` | `int` (`MySql.Data`: `short`) | `GetFieldType` gives `Int32` (`MySql.Data`: `Int16`) on both engines.  `GetFieldValue<int>` and `<short>` read a value in both drivers on MySQL; on MariaDB the value was not read, since its probe, `CAST(2024 AS YEAR)`, is a syntax error (1064) there |
| `CHAR`, `VARCHAR`, `TEXT` | `STRING`, `VAR_STRING`, `BLOB`, with a charset id | `string` | The length is in bytes (`VARCHAR(100)` in utf8mb4 is 400); `TEXT` arrives as `BLOB` without `BINARY` |
| `BINARY`, `VARBINARY`, `BLOB` | The same, with `BINARY` (charset 63) | `byte[]` | `CHAR(36)` reads as `Guid` under `MySqlConnector`'s default `GuidFormat`; `BINARY(16)` stays `byte[]` |
| `ENUM`, `SET` | `STRING` with the `ENUM` or `SET` flag | `string` | The labels are not on the wire: read `information_schema.COLUMNS.COLUMN_TYPE` through the origin |
| `JSON` | MySQL `JSON`; MariaDB `LONGTEXT`, with format `json` only under extended type info | `string` | `MySql.Data` reports `VARCHAR` |
| `GEOMETRY`, `POINT` and the other spatial types | `GEOMETRY` (MariaDB's extended name: `point`) | `byte[]` (SRID and WKB) | No NetTopologySuite integration in `MySqlConnector`; a library row would decode the WKB |
| `UUID` (MariaDB) | `STRING(144)`, extended `uuid` | `Guid` (read as `CHAR(36)`) | |
| `INET4`, `INET6` (MariaDB) | `STRING`, extended `inet4`, `inet6` | `string` | |
| `VECTOR(n)` | MySQL wire type 242; MariaDB `VARBINARY` | MySQL `ReadOnlyMemory<float>` (`MySqlConnector` 2.5 and later; `MySql.Data`: `byte[]`); MariaDB `byte[]` | |

Selected raw metadata (verified):

```text
SELECT * FROM customers, My 9.7 vs Ma 12.3: identical except
  doc  JSON(4294967295)  vs  BLOB(4294967295) ext=/json
  ts   MariaDB adds UNSIGNED
  text columns' charset id 45 vs 224 (45 on Ma 10.11)
maria-types  u: STRING(144) UNSIGNED,BINARY ext=uuid | i4: STRING(60) ext=inet4 | i6: STRING(156) ext=inet6 | j: BLOB ext=/json
vector.v     My 9.7/26.10: VECTOR(12,31) BLOB,BINARY    Ma 11.8/12.3: VAR_STRING(12,0) BINARY (no ext)
SELECT 1     My: LONGLONG(2) NOT_NULL                   Ma: LONG(1) NOT_NULL
NOW()        My: DATETIME(19)   Ma 10.11: DATETIME(19)  Ma 11.8/12.3: TIMESTAMP(19)
MariaDB JSON functions (ext info): JSON_EXTRACT t251 ext=/json | JSON_UNQUOTE t251 no ext | JSON_OBJECT t253 ext=/json (nullable) | JSON_ARRAYAGG t252 ext=/json
```

Lossy or surprising cases (verified):

- A `DECIMAL` of more than 28 digits overflows `System.Decimal`.
- On MariaDB, zero dates (`0000-00-00`) are legal, and converting one to `DateTime` throws unless the user's connection string says `ConvertZeroDateTime` or `AllowZeroDateTime`.  `CAST('0000-00-00' AS DATE)` is `NULL` on MySQL and a zero date on MariaDB.
- `TINYINT(1)` and `CHAR(36)` change their CLR type with the user's connection string (`TreatTinyAsBoolean`, `GuidFormat`).
- The facets of an expression's type differ by engine: `SELECT 1` is `BIGINT` on MySQL and `INT` on MariaDB.

Generated code reads with `GetFieldValue<T>` of a type that works under the default options, and the manual says which options change it.

## Column nullability

Verified with two sets of probes on all six servers.  The first set has 154 (My 8.4) or 155 (My 9.7, 26.10) MySQL columns and 144 (Ma 10.11) or 145 (Ma 11.8, 12.3) MariaDB columns, each compared with a hand-written truth.  The second set, of 153 columns on every server, covers the columns of views, derived tables and CTEs read through outer joins; its truth is whether a `NULL` was seen when the statement ran, on data where the nullable side never matches, so that each of its columns is `NULL` on every row.  "Exact" means the flag matches the truth; "over-nullable" is noise, a nullable answer for a column that is never `NULL`; "wrong `NOT_NULL`" is the unsafe direction.

| Server | First set: exact / over-nullable / wrong | Second set: exact / over-nullable / wrong |
|----|----|----|
| MySQL 8.4 | 137 / 17 / 0 | 99 / 7 / 47 |
| MySQL 9.7, 26.10 | 138 / 17 / 0 | 99 / 7 / 47 |
| MariaDB 10.11 | 124 / 17 / 3 (`ROLLUP`) | 120 / 7 / 26 |
| MariaDB 11.8, 12.3 | 126 / 16 / 3 (`ROLLUP`) | 120 / 7 / 26 |

The first set read only base columns through outer joins, so its count of wrong flags missed the class the second set found.

Probe by probe, the same on every server of an engine unless stated:

| Probe | Answer |
|----|----|
| Plain table column | Exact |
| `NOT NULL` base column through `LEFT` or `RIGHT JOIN` | Correctly nullable: for a base column, the server propagates outer joins, also through a view (`v_cust_orders.total`), a derived table, a CTE, `LEFT JOIN LATERAL` (MySQL) and a `LEFT JOIN` to a view |
| Computed column of a view, derived table or CTE through `LEFT` or `RIGHT JOIN` | **Wrong `NOT_NULL` on both engines** for some kinds of column: see [outer joins and computed columns](#outer-joins-and-computed-columns) |
| Outer join made inner by `WHERE o.id IS NOT NULL` or `o.total > 0` | Over-nullable at prepare on both.  MariaDB's execution metadata says `NOT NULL`; MySQL's does not |
| `COUNT(*)`, `COUNT(col)` | `NOT NULL` (exact) |
| `SUM`, `MAX`, `MIN`, `AVG`, `GROUP_CONCAT` without `GROUP BY` | Nullable (exact) |
| The same with `GROUP BY`, on `NOT NULL` input | Nullable (noise) |
| `COALESCE(x, 'lit')`, `IFNULL(x, '')`, `IF(..., 'a', 'b')`, `CASE ... ELSE <lit>` | `NOT NULL` (exact) |
| `COALESCE(email, email)`, `NULLIF`, `CASE` without `ELSE`, `GREATEST(id, NULL)`, `ELT` | Nullable (exact) |
| Literals | Exact, except `UUID()`: nullable on MySQL and MariaDB 10.11 (noise), `NOT NULL` on 11.8 and later |
| Arithmetic on `NOT NULL` (`id + 1`, `id * price`, `-id`, `LENGTH(name)`) | `NOT NULL` (exact) |
| `/`, `DIV`, `%` | Nullable (exact: division by zero is `NULL`) |
| `CONCAT(name, 'x')`, `UPPER(name)`, `CAST(id AS CHAR)`, `CONVERT(name, CHAR(5))`, `CAST(created AS DATE)` | Nullable (noise) |
| `UNION`, `UNION ALL`, `INTERSECT` | Exact (merged per column) |
| Scalar subquery | Nullable, `(SELECT COUNT(*) ...)` included (noise); `EXISTS` is `NOT NULL` |
| Derived table, CTE, view, read without an outer join | Exact (passed through) |
| Recursive CTE | Nullable (noise) |
| Window: `ROW_NUMBER`, `RANK`, `COUNT(*) OVER` | `NOT NULL` |
| Window: `SUM ... OVER`, `FIRST_VALUE` | Nullable (noise) |
| Window: `LAG`, `LEAD`, `NTH_VALUE` | Nullable (exact) |
| Window: a plain column in a windowed query | MySQL exact; MariaDB drops `NOT NULL` (noise) |
| Generated columns | Nullable unless declared `NOT NULL` (exact) |
| `GROUP BY ... WITH ROLLUP` | MySQL exact.  **MariaDB flags grouped plain columns `NOT NULL` while the super-aggregate rows hold `NULL`: wrong on 10.11, 11.8 and 12.3.**  A grouped expression (`UPPER(name)`) is correctly nullable |
| `JSON_TABLE` column | Nullable (exact) |
| `NEXT VALUE FOR seq` (MariaDB) | Nullable (noise) |
| MariaDB `RETURNING` | No columns at prepare ([Statements without rows](#statements-without-rows-and-other-shapes)) |

The rows that differ from the truth (`!` a wrong `NOT_NULL`, `~` over-nullable, `x` refused by the server):

```text
probe.column                   truth  My8.4 My9.7 My26  Ma10.11 Ma11.8 Ma12.3
left-join-where-notnull.total  NN     N~    N~    N~    N~      N~     N~     (MariaDB execution metadata: NN)
agg-group.s / .mx              NN     N~    N~    N~    N~      N~     N~
rollup.status                  N      N     N     N     NN!     NN!    NN!    (NULL observed in the rollup row)
literals.u (UUID())            NN     N~    N~    N~    N~      NN     NN
expr-notnull.b/.e/.g           NN     N~    N~    N~    N~      N~     N~     (CONCAT, UPPER, CAST AS CHAR)
cast-conv.c/.d                 NN     N~    N~    N~    N~      N~     N~
scalar-subquery.n (COUNT)      NN     N~    N~    N~    N~      N~     N~
cte-recursive.n                NN     N~    N~    N~    N~      N~     N~
window.id                      NN     NN    NN    NN    N~      N~     N~
window.s / .fv                 NN     N~    N~    N~    N~      N~     N~
json.jo (JSON_OBJECT)          NN     N~    N~    N~    x       x      x
t-rollup-2.status / .name      N      N     N     N     NN!     NN!    NN!
t-rollup-2.s                   NN     N~    N~    N~    N~      N~     N~
t-left-nullreject.total        NN     N~    N~    N~    N~      N~     N~     (MariaDB execution metadata: NN)
t-rollup-mysql-grouping.g      NN     N~    N~    N~    x       x      x
seq-nextval.n                  NN     x     x     x     N~      N~     N~
```

The probes behind the wrong flags and the outer-join noise:

```sql mariadb
SELECT status, COUNT(*) AS n FROM customers GROUP BY status WITH ROLLUP;
SELECT status, name, COUNT(*) AS n, SUM(price) AS s FROM customers GROUP BY status, name WITH ROLLUP;
SELECT c.id, o.total FROM customers c LEFT JOIN orders o ON o.customer_id = c.id WHERE o.total > 0;
```

The flags at prepare and in the execution metadata of the text protocol were identical on every probe, except the two null-rejected outer joins on MariaDB.

### Outer joins and computed columns

Verified on all six servers with `MySqlConnector` 3.0.0, reading `PreparedStatement.Columns` by reflection and testing bit 1 of the column's flags.  The schema: `customers (id INT NOT NULL PRIMARY KEY, name VARCHAR(100) NOT NULL, email VARCHAR(100) NULL)`, three rows; `orders (id INT NOT NULL PRIMARY KEY, customer_id INT NOT NULL, total DECIMAL(10,2) NOT NULL)`, three rows; and a view over every kind of column:

```sql mysql
CREATE VIEW v_c AS
SELECT id, name, 'k' AS lit, id + 1 AS ar, UPPER(name) AS up, CONCAT(name, 'x') AS cc,
       COALESCE(email, 'none') AS ce, CASE WHEN id > 0 THEN 'a' ELSE 'b' END AS cs
FROM customers;

-- The nullable side never matches, so each of its columns is NULL on every row.
SELECT v.id, v.name, v.lit, v.ar, v.up, v.cc, v.ce, v.cs
FROM orders o LEFT JOIN v_c v ON v.id = o.id + 1000;
```

The same eight columns were read on the nullable side of a `LEFT` and of a `RIGHT JOIN` to the view, to a derived table of the same `SELECT`, and to a CTE of it, and through two derived tables nested, a derived table over the view, and the view inner-joined inside a parenthesised group (`LEFT JOIN (customers c2 JOIN v_c v ON v.id = c2.id) ON ...`).  The answer was the same in every one of those forms, except the parenthesised group on MariaDB:

| Column | Truth | MySQL 8.4, 9.7, 26.10 | MariaDB 10.11, 11.8, 12.3 |
|----|----|----|----|
| `id`, `name` (`NOT NULL` base columns) | Nullable | Nullable (exact) | Nullable (exact) |
| `'k'` (a literal) | Nullable | **`NOT_NULL` (wrong)** | **`NOT_NULL` (wrong)** |
| `id + 1` | Nullable | **`NOT_NULL` (wrong)** | Nullable (exact); **`NOT_NULL` (wrong)** in the parenthesised group |
| `UPPER(name)`, `CONCAT(name, 'x')` | Nullable | Nullable (exact) | Nullable (exact) |
| `COALESCE(email, 'none')` | Nullable | **`NOT_NULL` (wrong)** | **`NOT_NULL` (wrong)** |
| `CASE WHEN id > 0 THEN 'a' ELSE 'b' END` | Nullable | **`NOT_NULL` (wrong)** | Nullable (exact); **`NOT_NULL` (wrong)** in the parenthesised group |

More cases, each the same on every server of an engine:

| Case | MySQL | MariaDB |
|----|----|----|
| The outer join inside the view's own definition (`CREATE VIEW v_lj AS SELECT c.id, d.lit, d.ar, d.ce FROM customers c LEFT JOIN (SELECT id, 'k' AS lit, id + 1 AS ar, COALESCE(email, 'none') AS ce FROM customers) d ON ...`, then `SELECT id, lit, ar, ce FROM v_lj`) | `lit`, `ar`, `ce` wrong | `lit`, `ce` wrong |
| The same outer join inside a CTE or a derived table that the outer query reads without a join | `lit`, `ar`, `ce` wrong | `lit`, `ce` wrong |
| Outer `SELECT` over the nullable side: `CONCAT(v.lit, 'z')`, `v.ar * 2` | Nullable (exact) | Nullable (exact) |
| Outer `SELECT` over the nullable side: `v.cs` passed through | Wrong | Exact |
| Outer `SELECT`: `COALESCE(v.lit, 'z')`, `v.lit IS NULL`, `IFNULL(v.ce, 'q')` (truly not null) | Exact | Exact |
| Controls, the nullable side materialised: an `ALGORITHM=TEMPTABLE` view, a derived table with `GROUP BY`, a derived table of `UNION ALL` | Every column nullable (exact) | Every column nullable (exact) |
| Controls, no outer join on the view's side: an inner join to the view; the view or a derived table on the preserved side of a `LEFT JOIN` | Exact, except `UPPER` and `CONCAT` (noise) | Exact, except `UPPER` and `CONCAT` (noise) |

So the server propagates an outer join to the base columns under a merged view, derived table or CTE, and to some functions of them, but a column whose value does not depend on a base column (a literal, `COALESCE` with a literal default, a `CASE` of literals) keeps the `NOT_NULL` it has inside, and on MySQL so does arithmetic.  Materialising the nullable side gives the right answer.

**The gate the evidence supports.**  A column is reported nullable when the statement's text, or the definition of a view it reads (`information_schema.VIEWS.VIEW_DEFINITION`, followed through the views that view reads), holds `LEFT JOIN` or `RIGHT JOIN`, and the column's `org_table` is not a base table in `information_schema.TABLES` or it has no `org_name`.  Its `nullableSource` is `heuristic`.  Evaluated on the second set:

| Rule | Wrong `NOT_NULL` left (MySQL / MariaDB) | Exact answers widened (MySQL / MariaDB) |
|----|----|----|
| The server's flag alone | 47 / 26 | 0 / 0 |
| The gate on the statement's text only | 3 / 2 (the outer join inside the view `v_lj`) | 20 / 22 |
| **The gate on the text and the definitions of the views read** | **0 / 0** | **21 / 23** |
| Widening only the columns whose alias (the column definition's `table`) is on the nullable side of the outer query's join | 9 / 6 (outer joins inside a view, a CTE or a derived table) | 0 / 0 |

- The recommended gate leaves no wrong flag in the second set, at the cost of 21 (MySQL) or 23 (MariaDB) of its 153 columns that the server answered correctly and that become nullable.  The columns widened are the computed columns of a statement with an outer join that are not on its nullable side: a view's columns on the preserved side (base columns too, since a view's column reports the view as `org_table`), a derived table's computed columns on the preserved side (on MariaDB its base columns too, since it reports the alias), and computed columns of the outer `SELECT`, such as `COALESCE(v.lit, 'z')`.  Base columns whose `org_table` is a base table are never widened.
- Narrowing the widened columns needs to know which side of which join each column comes from, through nested derived tables, CTEs and view definitions: the alias rule alone missed every outer join below the outer query.  That is the work of the later proof reader, not of the gate.
- `VIEW_DEFINITION` held the view's `left join` on My 8.4 and 9.7 and on Ma 10.11 and 12.3 (verified, as root).  `information_schema.VIEWS` shows a definition only to a user with `SHOW VIEW` or the view's definer (read), so the gate treats a view whose definition it cannot read as holding an outer join.
- The gate's own size is 0.2-0.5k lines (inferred): a lexer check for the two joins, a read of the definitions of the views a statement reads, and the base-table lookup that the table match already makes.

**Does the describer need proofs?**  Yes, but, as for SQL Server's [proofs of not null](../../architecture/sqlserver-describer.md#proofs-of-not-null), to narrow over-nullable answers, not because the server is blind.

- **A first release** can ship the server's flag, plus the catalog for origins, two gates and a noise budget.  The **outer-join gate**, on both engines, is the one above (0.2-0.5k lines, inferred).  The **MariaDB `ROLLUP` gate** is a lexer check for the word `ROLLUP` that makes every column nullable, with `nullableSource` = `heuristic` (about 0.3k lines, inferred).  Without the outer-join gate, the server's flag is wrong for a literal or computed column of a view, derived table or CTE on the nullable side of an outer join on both engines.
- **A later proof reader over the SQL text** narrows null-rejected outer joins, the columns the outer-join gate widened that are not on a nullable side, aggregates of `NOT NULL` input under `GROUP BY`, total functions of `NOT NULL` arguments (`CONCAT`, `UPPER`, `CAST AS CHAR`), `COUNT` in a scalar subquery, and the anchors of a recursive CTE.  It is one reader of the MySQL family's `SELECT`, shared by both engines, with flavour switches for the syntax of one engine (`LATERAL`, `->>`, `RETURNING`).  It is smaller than SQL Server's 5.4k lines of [`Proofs/`](../../../src/SqlSource.Tool/Describing/SqlServer/Proofs/), since the server already propagates outer joins to base columns, the hard part, and the gate makes the rest safe before the reader exists: 1.5-3k lines (inferred).
- **A layer reading the plan is not recommended.**  MySQL has two JSON formats between its floor and its default, and MariaDB a third; MariaDB's `EXPLAIN` is unsafe.  MySQL exposes the optimiser's rewritten SQL, which shows a `left join` simplified to `join` (verified, for `EXPLAIN` followed by `SHOW WARNINGS`): as Note 1003 of `SHOW WARNINGS` on 8.4 and 26.10, and as the JSON plan's `"query"` on 9.7 and 26.10, where 9.7's `SHOW WARNINGS` gave no note.  MariaDB returned no Note 1003 after `EXPLAIN` on any of the three versions, so it gives no rewritten SQL that way, and its `EXPLAIN` is unsafe in any case.

## Column origin

Verified.

- Every column of a base table, of an outer join and of a view carries `schema`, `org_table` and `org_name`.
- **A view's column reports the view** as `org_table`, not the base table, on both engines.  It needs a catalog step (`information_schema.VIEW_COLUMN_USAGE` on MySQL 8.0.13 and later, read, not tested; nothing equivalent was found on MariaDB) or stays a view's origin, as PostgreSQL's `view` provenance does.
- **Derived tables and CTEs differ.**  MySQL reports the base table; MariaDB reports the alias as a table.  The describer looks `org_table` up in `information_schema.TABLES` before trusting it.
- Expressions, aggregates and `UNION` columns have no origin.  MariaDB keeps `org_name` on a `UNION` column but empties its table.

```text
derived  SELECT x.id, x.email FROM (SELECT id, email FROM customers) x
         My: spike.customers.id (alias x)    Ma: spike.x.id (alias x)
cte      WITH c AS (SELECT id, name, email FROM customers) SELECT id, name, email FROM c
         My: spike.customers.id (alias c)    Ma: spike.c.id (alias c)
view     both: spike.v_customers.id
union    SELECT id, name FROM customers UNION SELECT id, note FROM orders
         My: no origin                       Ma: org_name "name", no table
```

The origins give the table match and the catalog lookups that the parameter and type sections need: `COLUMN_TYPE` for the labels of `ENUM` and `SET`, MariaDB's names of `UUID`, `INET4`, `INET6`, `VECTOR` and `JSON`, and generated or identity columns from `EXTRA`.

## Statements without rows and other shapes

Verified at prepare on both engines unless stated.

- **`INSERT`, `UPDATE`, `DELETE`, `INSERT ... SELECT` and `ON DUPLICATE KEY UPDATE`** prepare with 0 columns, which maps to `ResultKind.None`.  MySQL warns (a warning count of 1) on `VALUES(name)` in `ON DUPLICATE KEY UPDATE`, which is deprecated; the describer could surface the warning count.
- **`RETURNING` (MariaDB only) prepares with 0 columns**, although execution returns `id, total, note` with correct metadata.  The describer rewrites `... RETURNING <list>` into something describable, such as a prepare of `SELECT <list> FROM <target table>`, which gives types, origins and flags (the target's `NOT NULL` is correct for `RETURNING`), or refuses with a diagnostic of MariaDB's.  This is the main describer feature of MariaDB alone: 300-600 lines with its checks (inferred).

```sql mariadb
INSERT INTO orders (customer_id, total) VALUES (@cid, @total) RETURNING id, total, note
-- prepare: 0 columns; execution: id NOT NULL, total NOT NULL, note nullable
```

- **`CALL proc(@p)`** prepares with 0 columns on both engines.  A procedure's result sets are unknown at prepare, so `CALL` is refused or described as returning no rows, as PostgreSQL does ([D-0002](../../deferred/D-0002-describing-call-and-data-definition.md)).
- **Multiple result sets** cannot come from one prepared statement, since the server refuses text of more than one statement.
- **Utility statements.**  `SHOW TABLES` prepares, with columns from `information_schema`.  A check of the statement's shape refuses utility statements (`SHOW`, `SET`, DDL) before preparing, as PostgreSQL's [`StatementShape`](../../../src/SqlSource.Tool/Describing/Postgres/Statements/StatementShape.cs) does.
- **`TABLE orders` and `VALUES ROW(...)`** (MySQL only) prepare with columns; MariaDB refuses them with 1064.

## Connection, errors and secrets

- **The connection string** is `MySqlConnectionStringBuilder`'s.  Verified re-serialisation: `server=h;uid=u;pwd=secret;database=d;Port=3307` becomes `Server=h;Port=3307;User ID=u;Password=secret;Database=d`.
  - `SecretsOf`: `Password` (and its aliases such as `pwd`) and `CertificatePassword`.
  - `RewriteOf`: the builder's `ConnectionString`.
  - `MySqlConnector` reads no password from the environment or an option file: a search of the 3.0.0 source for `MYSQL_PWD` and `GetEnvironmentVariable` found none.  `ProvidePasswordCallback` is set only from code.
- **Errors**: `MySqlException.Number` (the server's error number), `.SqlState`, and `.ErrorCode` (the `MySqlErrorCode` enum: `ParseError`, `BadFieldError`, `NoSuchTable`, `NonUnique`, `AccessDenied` and so on).  Map by number; messages differ by engine.

```text
syntax          ParseError 1064/42000 (both)
unknown column  BadFieldError 1054/42S22: MySQL "in 'field list'", MariaDB "in 'SELECT'"
unknown table   NoSuchTable 1146/42S02
ambiguous       NonUnique 1052/23000
bad password    AccessDenied 1045/28000: Access denied for user 'root'@'192.168.215.1' (using password: YES)
refused port    UnableToConnectToHost 1042: Unable to connect to any of the specified MySQL hosts.
```

- Access denied names the user and the client's host, so it needs the fixed text of [`ConnectionTexts`](../../../src/SqlSource.Tool/Describing/Describers/ConnectionTexts.cs).  `MySql.Data`'s message also names the host and the authentication plugin.
- **Detecting the engine at open** (verified):
  - the version string contains `MariaDB`, and in the handshake starts with `5.5.5-` before 11.0;
  - the handshake's `CLIENT_MYSQL` capability bit (bit 0) is clear on all three MariaDB servers and set on all three MySQL servers (capabilities `DFFFFFFF` on MySQL; `1D81FFF7FE` on Ma 10.11, `3D81FFFFFE` on 11.8 and 12.3);
  - `MySqlConnection.ServerVersion` is public and returns the raw string; `MySqlConnector`'s parsed `IsMariaDb` is internal.
- **A file of one dialect described against the other engine's server is refused at open**, by a new diagnostic in the style of `SQLSRC235` ([server version is not supported](../../../site/diagnostics.md#sqlsrc235)).  On the wrong server the parameter types change (inferred against none), expression types change (`BIGINT` against `INT` literals), `RETURNING`, `LATERAL` and `->>` fail or describe differently, the `ROLLUP` flag is wrong, and the lexer's rules of versioned comments (`/*M!`, MariaDB's six-digit `/*!` versions) differ.  A `mysql` sidecar recorded on MariaDB would be wrong and still pass `--check` on the same server.
- **Capture and replay** ([capture and replay](../../architecture/postgres-describer.md#capture-and-replay)).  Everything the describer reads is strings and integers: column definitions, catalog rows, error numbers and the server's version, so the call records fit the existing rules.  A prepared statement's id is assigned by the server, so it is never recorded; a counter within the session is.  No driver object needs serialising.
- **Driver logging**: `MySqlConnector` logs through `Microsoft.Extensions.Logging` (`MySqlConnectorLoggingConfiguration`, or the data source's builder).  An allowlist like [`NpgsqlRunLogger`](../../../src/SqlSource.Tool/Describing/Postgres/NpgsqlRunLogger.cs)'s is needed.  Not examined in detail.

## Reading prepare's metadata

`MySqlConnector` reads the parameter and column definitions of `COM_STMT_PREPARE` and keeps them internal.  Three ways to get them:

1. **Reflection into `MySqlConnector`** (recommended): `MySqlConnection.Session`, then `ServerSession.TryGetPreparedStatement(text)`, then `PreparedStatement.Columns` and `.Parameters`, each a `ColumnDefinitionPayload`, all internal.  Verified working on 3.0.0.  A test pins it to the driver's version, as [`RowDescriptions`](../../../src/SqlSource.Tool/Describing/Postgres/RowDescriptions.cs) and its tests pin [the reflection into Npgsql](../../architecture/postgres-describer.md#reflection-into-npgsql).  The same route reads `ParsedStatement.ParameterNames` for the `check` step.
2. **A protocol client of the describer's own.**  The probes' 193 lines did no TLS and only the fast path of authentication.  A real one needs TLS, the full `caching_sha2_password` exchange, `ed25519` and MariaDB's `parsec`: a security surface of its own.  It could request MariaDB's extended type info, which `MySqlConnector` does not.
3. **A public API for prepared metadata from upstream** (not explored).

## Generator side

- **Driver: `MySqlConnector` only.**  Verified reasons against `MySql.Data` 26.10:
  - `CanCreateBatch` is false and `CreateBatch()` throws `NotSupportedException`, while generated collection methods use `DbBatch` without checking `CanCreateBatch` ([`BatchWriter`](../../../src/SqlSource/Generation/Emitting/QueryMethods/CollectionMethods/BatchWriter.cs));
  - `GetFieldValue<DateOnly>` and `<TimeOnly>` throw `InvalidCastException`;
  - `YEAR` reads as `short` and `VECTOR` as `byte[]`;
  - its licence is GPL with an exception.
- **A refusal for `MySql.Data`.**  A repository whose connection type is `MySql.Data.MySqlClient.MySqlConnection` falls through `DriverEngineOf` as "neither driver", compiles against `DbConnection`, and fails at run time on collection methods, so a diagnostic that refuses it is worth adding.
- **Types**: `MySqlConnector.MySqlConnection`, `MySqlCommand`, `MySqlParameter`, `MySqlBatch` and `MySqlBatchCommand`.  `GetFieldValue<T>` works for every type in the map except a `DECIMAL` of more than 28 digits.  Synchronous and asynchronous calls are both supported.
- **`DbBatch`**, with items `INSERT 1`, `INSERT NULL`, `INSERT 3`.  The unprepared batch was verified on all six servers by the probe whose output is kept here: `CanCreateBatch` true, error 1048, one row after.  The rest comes from a check on My 8.4, My 9.7, Ma 10.11 and Ma 12.3 whose output was not kept; its results were noted at the time and are quoted below, and are worth running again before relying on them.
  - `CanCreateBatch` is true.
  - An unprepared batch is sent as one `COM_QUERY` of several statements and **stops at the first error**; earlier items stay committed under autocommit.
  - `MySqlException.BatchCommand` is **`null`** (from the check's notes), so generated code finds the failed item by counting the completed results: the existing flag `FindsFailedItemByCompletion` of [`ExecutionCapabilities`](../../../src/SqlSource/Generation/Emitting/QueryMethods/ExecutionCapabilities.cs).
  - A **prepared** batch executes each item separately and **continues after a failure** (rows 1 and 3 committed after item 2 failed; from the check's notes), so generated code must not call `Prepare()` on a batch.
  - The behaviour is the same on both engines: one row of `ExecutionCapabilityRules`.  A full audit of the other hazards (an isolation level leaking across pooled sessions, the state of a transaction after an error) was not done.  `MySqlConnector` resets a pooled connection with `COM_RESET_CONNECTION` (read in `ServerSession`).

```text
# from the notes of the check whose output was not kept
8.4.13, 9.7.4, 10.11.20, 12.3.4  prepare=False tx=False: 1048 batchCommand=null rowsAfter=1
                                 prepare=True  tx=False: 1048 batchCommand=null rowsAfter=1,3
MySql.Data (9.7.4, 12.3.4): CanCreateBatch=False; CreateBatch -> NotSupportedException
```

- **The driver probe's columns** (read in `MySqlConnector`'s version history): 2.0 added `DateOnly`, `TimeOnly` and the .NET 6 `DbBatch` API; 2.1 `MySqlDecimal`; 2.5 `VECTOR` as `ReadOnlyMemory<float>`.  3.0 dropped the net6.0 and net7.0 targets, so such an app gets `netstandard2.1`, without `DbBatch` or `DateOnly`.  A floor in 2.x suits a user of the generator on net8.0; the exact floor is a decision.
- **`ParameterBinder`**: `MySqlConnector` interpolates values client-side, so `AppendByValue` (untyped) works for most types.  A typed binder (`MySqlDbType`) matters where the CLR value alone is ambiguous: a `Guid` stored as `CHAR(36)` or as `BINARY(16)` (governed by `GuidFormat`), `DateOnly`, JSON, and `bool` against `BIT`.  One binder serves both engines.
- **Limit of parameters**: 65,535 per prepared statement (the protocol, read).  Unprepared interpolation is bounded by `max_allowed_packet` (read).  `ListWriter.LimitOf` can use 65,535 for both engines.

## Difficulty and risks

**Size of the describer** (inferred).  The scope is the describer's source lines only, the scope of SQL Server's describer, `src/SqlSource.Tool/Describing/SqlServer/`, at 9,696 lines; the renaming, the generator and the tests are below the table.

| Part | First release | With proofs |
|----|----|----|
| Shared core: session, calls, live, connection, errors, events, logging allowlist, statement checks, prepare by reflection, catalog, types, origins, table match, flavour record | 4.5-5.5k | 4.5-5.5k |
| Inference of parameter types from context (needed by MariaDB, a refinement for MySQL) | 1.5-2.5k | 1.5-2.5k |
| Nullability: the outer-join gate (both engines, 0.2-0.5k) and the `ROLLUP` gate (MariaDB, 0.3k), then a proof reader over the text | 0.5-0.8k | 0.5-0.8k + 1.5-3k |
| MariaDB only: the `RETURNING` rewrite, the check of a derived alias's origin, extended types from the catalog | 0.6-1k | 0.6-1k |
| **Both engines, one describer** | **7.1-9.8k** | **8.6-12.8k** |

- **The first release** (the server's flag, the catalog, the outer-join gate and the `ROLLUP` gate) is somewhat smaller than SQL Server's describer; **with the proof reader**, which gives the narrower answers SQL Server's `Proofs/` gives, it is about SQL Server's size.
- **A describer for each engine** would repeat the core and the inference and need the outer-join gate and the proof reader twice: about 13.3-18.3k for a first release and 16.3-24.3k with proofs, mostly duplicated (computed from the same parts).
- **The renaming** comes on top.  It was not estimated; SQL Server's part is 1,823 lines, and one class with a flavour parameter serves both engines here, but the two vocabularies are generated for each engine (inferred).
- **The generator** comes on top: about one engine's worth (map, binder, probe, sidecar record, the `DriverEngineOf` change), plus an arm of every switch keyed by engine, which mostly names both members beside one shared value.  It was not estimated in lines.
- **The tests** come on top.  Both engines' tests together cost about 1.7 times one engine's (inferred: the describer's unit tests over replayed calls and the shared harness are written once, while the database tests, fixtures, realistic corpora, golden rows, examples and site pages are written or recorded for each engine).

**The hardest problems.**

1. Reading prepare's metadata without a public API ([Reading prepare's metadata](#reading-prepares-metadata)).
2. Parameter types: none on MariaDB, coarse on MySQL ([Parameter types](#parameter-types)).
3. Wrong `NOT_NULL` for computed columns of views, derived tables and CTEs through outer joins, on both engines, which the outer-join gate widens at a cost in noise ([Outer joins and computed columns](#outer-joins-and-computed-columns)).
4. MariaDB's own correctness traps: the wrong `ROLLUP` flag, `RETURNING` without columns at prepare, derived tables' origins, `EXPLAIN`'s side effects, and the extended types that `MySqlConnector` does not request.
5. The user's connection-string options change the CLR types at run time: `TreatTinyAsBoolean`, `GuidFormat`, `ConvertZeroDateTime` and `AllowZeroDateTime`.
6. The driver and the lexer disagree about versioned comments, which the `check` step catches.

## Decisions to make first

1. **The driver**: `MySqlConnector` only (recommended), and its floor version.
2. **How to read prepare's metadata**: reflection pinned by a test of the driver's version (recommended), a client of the describer's own, or an upstream API.
3. **MariaDB's parameter types**: inference from context, shared with MySQL (recommended), or mandatory `-- param:` declarations.
4. **The wrong server**: refuse at open (recommended).
5. **Nullability in a first release**: the server's flag, the catalog, the outer-join gate on both engines (including how a view whose definition cannot be read is treated) and MariaDB's `ROLLUP` gate, with proofs later; no `EXPLAIN`.
6. **The generator's model of engines**: two `DatabaseEngine` members and a `DriverEngineOf` that returns `MethodEngines` (recommended).
7. **`DECIMAL` of more than 28 digits**: `MySqlDecimal`, or a kind of conversion through text.
8. **Whether MariaDB's `RETURNING` ships in the first release.**
9. **One database-test project per engine, or one run twice**, and how [`tools/test-scopes.txt`](../../../tools/test-scopes.txt) and root `AGENTS.md` rule 5 make room for two more engines.

## Sources

- MySQL protocol, `COM_STMT_PREPARE` and the column definition (read; the layout verified): https://dev.mysql.com/doc/dev/mysql-server/latest/page_protocol_com_stmt_prepare.html and https://dev.mysql.com/doc/dev/mysql-server/latest/page_protocol_com_query_response_text_resultset_column_definition.html
- MariaDB protocol, `COM_STMT_PREPARE` and extended metadata (read; verified): https://mariadb.com/kb/en/com_stmt_prepare/ and https://mariadb.com/kb/en/result-set-packets/
- MySQL 8.0.22 release notes, parameter types resolved at prepare (not fetched; the behaviour verified): https://dev.mysql.com/doc/relnotes/mysql/8.0/en/news-8-0-22.html
- `explain_json_format_version` (read; the values verified): https://dev.mysql.com/doc/refman/8.4/en/server-system-variables.html#sysvar_explain_json_format_version
- MariaDB's `JSON`, `RETURNING`, `UUID`, `INET4`, `INET6` and `VECTOR` (not fetched; verified): https://mariadb.com/kb/en/json-data-type/ , https://mariadb.com/kb/en/insertreturning/ , https://mariadb.com/kb/en/uuid-data-type/ , https://mariadb.com/kb/en/vector/
- `MySqlConnector` 3.0.0 source, tag `3.0.0`: https://github.com/mysql-net/MySqlConnector/tree/3.0.0 , in particular `src/MySqlConnector/Core/ServerSession.cs` (`PrepareAsync`), `Core/PreparedStatement.cs`, `Core/SingleCommandPayloadCreator.cs` (`SchemaOnly`), `Protocol/Payloads/HandshakeResponse41Payload.cs` (capabilities; no extended type info), `Core/ServerVersion.cs` (`IsMariaDb`), `MySqlBatch.cs` (concatenated against prepared batches) and `docs/content/overview/version-history.md`
- `MySqlConnector` server compatibility: https://mysqlconnector.net/
- Packages: https://www.nuget.org/packages/MySqlConnector/3.0.0 , https://www.nuget.org/packages/MySql.Data/26.10.0 ; versions and dependencies from `https://api.nuget.org/v3-flatcontainer/<id>/index.json` and each version's `.nuspec`
- MySQL release model and calendar versions: https://blogs.oracle.com/mysql/a-more-predictable-mysql-release-model-calendar-versions-lts-and-innovation , https://www.percona.com/blog/meet-mysql-26-7-a-new-versioning-era-begins/ , https://dev.mysql.com/doc/refman/26.10/en/mysql-releases.html
- MySQL lifecycle: https://endoflife.date/mysql (API https://endoflife.date/api/mysql.json)
- MySQL images: https://hub.docker.com/_/mysql
- MariaDB lifecycle: https://mariadb.org/about/#maintenance-policy , https://endoflife.date/mariadb (API https://endoflife.date/api/mariadb.json), https://mariadb.org/mariadb-server-12-3-lts-released/ , https://mariadb.org/mariadb-server-10-6-reaches-end-of-life-on-july-6th/ , https://www.fromdual.com/blog/mariadb-shortens-maintenance-period-from-5-to-3-years/
- MariaDB images: https://hub.docker.com/_/mariadb

# Additional databases

Research of 2026-11-29 into describing queries and generating code for engines beyond PostgreSQL and SQL Server.  It is for whoever implements the next engine: what each engine can tell a describer, how it can be tested, what it costs, and what must be decided first.  The pages record what was found on that date, on the versions they name, and are not kept current.

## The engines studied

The candidates are the five engines after SQL Server and PostgreSQL in the NuGet downloads of their ADO.NET providers, as counted for the [dialect design](https://github.com/mbcrawfo/SqlSource/blob/c4c3454e6ec16f9bb3b96aedc07f1fd1195f561b/docs/superpowers/specs/2026-10-06-sql-dialects-design.md#usage-among-net-developers) on 2026-10-06, with MySQL and MariaDB counted as two engines, and Snowflake, which was included whatever its rank.

| Engine | Provider downloads | Packages counted |
|----|----|----|
| SQLite | 0.7 billion | `Microsoft.Data.Sqlite.Core`, `Microsoft.Data.Sqlite`, `System.Data.SQLite.Core`, `System.Data.SQLite` |
| MySQL and MariaDB | 0.4 billion between them | `MySqlConnector`, `MySql.Data` |
| Oracle | 0.17 billion | `Oracle.ManagedDataAccess.Core`, `Oracle.ManagedDataAccess` |
| BigQuery | 39 million | `Google.Cloud.BigQuery.V2` |
| Snowflake | 38 million | `Snowflake.Data` |

Each engine was first held to a testing gate: a describer must be testable as PostgreSQL's and SQL Server's are, against the real engine at a pinned version, free, in a Docker image or in process, on Linux CI and on macOS arm64.  The engines that passed were then probed hands-on with their ADO.NET providers, with the same kinds of queries on each, against what the describer contract and the generator need.  The probe programs were throwaway and are not kept; each page gives the queries and the answers.

## Verdicts

Sizes count the describer's source alone, as SQL Server's 9.7k lines of `Describing/SqlServer/` do: bundle renaming, generator work and tests come on top, and each page gives them.

| Engine | Testing gate | Feasibility | Size of the describer, against SQL Server's 9.7k lines | Page |
|----|----|----|----|----|
| MySQL and MariaDB | Passes: official images, every tag multi-arch | Feasible, as one describer over a shared core for both engines | About 8.6-12.8k lines for parity for both together, 7.1-9.8k for a first release (inferred) | [MySQL and MariaDB](mysql-and-mariadb.md) |
| SQLite | Passes: in process, the library version pinned by a NuGet package | Feasible, but the engine says the least of any studied | About 6.8-10.5k lines for parity, 3.8-5.5k if users declare what SQLite cannot give (inferred) | [SQLite](sqlite.md) |
| Oracle | Passes with caveats: only 23.26.x (26ai Free) has a free image on both architectures | Feasible, larger than SQL Server, with the hardest safety problem | About 10.5-15k lines for parity, 4-5k for a minimal one (inferred) | [Oracle](oracle.md) |
| BigQuery | Fails: no Google emulator, the community emulators mis-type or refuse parameters, the service has no version to pin | Not studied further | | [Excluded engines](excluded-engines.md#bigquery) |
| Snowflake | Fails: LocalStack's image needs a paid plan, which ruled it out, the free emulators do not answer as Snowflake does, and the service has no version to pin | Not studied further | | [Excluded engines](excluded-engines.md#snowflake) |

## Recommended order

1. **MySQL and MariaDB first.**  The server's prepare describes a statement without running it on every version probed, and gives each column's type, origin and a nullability flag.  For base columns, MySQL's flag was never wrongly not null, and MariaDB's only on the grouped columns of `WITH ROLLUP`.  On both engines, a literal or computed column of a view, derived table or CTE keeps its not-null flag on the nullable side of an outer join, so the first release needs a gate on outer joins as well as MariaDB's `ROLLUP` gate.  Both were nullable where the truth is not null on 16 or 17 of about 150 columns of each server.  MySQL infers parameter types.  One describer serves two engines, and `MySqlConnector` supports `DbBatch`.  The main risk is that `MySqlConnector` keeps the prepare's metadata internal.
2. **SQLite second.**  It has the most users, and testing needs no container, but it gives no parameter types, no types for expression columns and no nullability flag.  A describer needs a reader of the SQL's text for all three.  Building MySQL and MariaDB first settles the shared policy for parameters the server cannot type (below), which SQLite then depends on most.
3. **Oracle last.**  It needs the most new machinery: `:name` parameters through the parser, a guard against statements that run while being parsed, its own nullability reading of expressions, and only one testable major version.

This order is a recommendation of the research, not a decision.

## Findings that apply to every engine

### Nothing a `.sql` file holds may run

The rule that nothing a `.sql` file holds can make the describer run a statement is the first thing each describer must get right, and the obvious path breaks it on all three providers.

- **`CommandBehavior.SchemaOnly` executes.**  `Microsoft.Data.Sqlite` ignores the flag and runs the text; `MySqlConnector` and `MySql.Data` ran a canary `INSERT`; ODP.NET runs every statement that is not a query and commits it outside a transaction.  No describer may hand user text to `SchemaOnly`.
- **Each engine needs a lower-level path**, and each held under the canaries that were run: SQLite's `sqlite3_prepare_v2` of the first statement, never stepped, under an authorizer; MySQL's and MariaDB's server-side prepare (`COM_STMT_PREPARE`); Oracle's `DBMS_SQL` describe of the text wrapped as `SELECT * FROM (<text>)` and passed as a bind value, in a read-only session.
- **Parsing is not always inert.**  Some SQLite `PRAGMA`s take effect when prepared, and Oracle's `DBMS_SQL.PARSE` runs DDL.  On Oracle a SQL macro still runs when a statement that calls it is hard parsed: the read-only session refuses its writes, not the call.  MySQL's and MariaDB's prepare was inert on every server, but MariaDB's `EXPLAIN` ran a function with side effects, so `EXPLAIN` is no source of proofs there.  Each page lists the canaries that a describer's safety tests should hold.

### Parameter types

Only MySQL infers parameter types, and only coarsely.  MariaDB, SQLite and Oracle give none.  A user can already declare a parameter's type with a [`-- param:` marker](../../../site/reference/parameters.md#param-marker), so the fallback exists; the open question is whether a describer infers a type from the SQL around the parameter, such as the column it is compared with, before falling back.  Such inference works on the parser's tokens and the describer's column metadata, so part of it could be shared between engines (inferred).  The MySQL and MariaDB page proposes it first, and SQLite and Oracle need the same.

### Parameter markers

The parser reads only `@name` today, in every dialect (`SqlDialectRules.ParameterPrefix` exists but every dialect sets the at sign), and generated code sends the SQL as written.  `MySqlConnector` and `Microsoft.Data.Sqlite` accept `@name`.  Oracle does not, and `@` means a database link there.  So Oracle needs either a real per-dialect prefix, `:name`, through the parser, list expansion, bundle renaming and the sqlfluff templater's port of the lexer (its stand-ins already map `oracle` to `:`), or generated code that rewrites `@name`; the [Oracle page](oracle.md) weighs the two.

### Generated code

- **No `DbBatch` on two of the providers.**  `Microsoft.Data.Sqlite` throws from `CreateBatch`, and ODP.NET's `CanCreateBatch` is false.  Generated collection methods use `DbBatch` without checking, so each of those engines needs a fallback or a refusal.  `MySqlConnector` supports it, but a failed batch does not say which command failed, and a prepared batch goes on after a failure, so generated code must never prepare one.
- **Async is synchronous** in `Microsoft.Data.Sqlite`, and in ODP.NET before 23.x.
- **Wide decimals overflow `decimal`**: MySQL's `DECIMAL(65,30)` and Oracle's unconstrained `NUMBER`.  Each needs a provider type or a refusal.
- **A user's connection string can change the CLR types a reader returns**: `MySqlConnector`'s `TreatTinyAsBoolean`, `GuidFormat` and zero-date options, and SQLite's storage conventions for dates, GUIDs and decimals.
- **The engine set is closed.**  Adding a member to `DatabaseEngine` makes the build list every place that must handle it, as [adding a database engine](../../architecture/generator.md#adding-a-database-engine) describes.  `DriverEngineOf` maps one driver namespace to one engine, which MySQL and MariaDB, sharing `MySqlConnector`, would change.

### Providers and the tool's package

- **`MySqlConnector`, not `MySql.Data`.**  `MySql.Data` is GPL-2.0 with Oracle's FOSS exception, has no `DbBatch`, and cannot read `DateOnly` or `TimeOnly`.
- **ODP.NET may be redistributed unmodified with its licence file**, under a licence that is not open source.
- **SQLite's providers and the tool's framework.**  The tool targets `net8.0`, and `Microsoft.Data.Sqlite` 11.0.0 supports only `net10.0`; `Microsoft.Data.Sqlite.Core` 10.0.x with `SQLitePCLRaw.bundle_e_sqlite3` 3.0.5 runs on `net8.0`.  Its native libraries for every platform add about 27.5 MB to the tool's package, 55 MB unpacked, unless trimmed to the platforms the tool supports.

### The repository's own limits

- **The root `AGENTS.md` is 15,121 of its 16,384 bytes.**  Its rule 5 names every pinned image of each engine, and a third engine's images will not fit there as written.
- **`src/SqlSource.Tool/Describing/AGENTS.md` is 8,181 of its 8,192 bytes**, so a rule that another describer adds there needs room made first.
- **Each describer has a revision** in `DescriberRevisions`, which a sidecar's entry is compared with to tell whether it is current ([describer revision](../../architecture/sidecar-format.md#describer-revision)).  `DescriberRevisions.Of` gives null for an engine it does not know, so a new engine adds its revision there and the `revision.json` of its fixtures.
- **`tools/test-scopes.txt` names only `postgres`, `sqlserver`, `both` and `none`**, so its grammar and the script that reads it change with a third engine.
- **The test bar is large.**  Each existing engine has, beside its describer, recorded fixtures, a realistic corpus with hand-written truth, end-to-end and oldest-driver projects, golden files, nightly jobs, an examples project, five site pages and a renaming vocabulary.  The [MySQL and MariaDB page](mysql-and-mariadb.md) estimates that the two engines over a shared core cost about 1.7 times one engine's tests between them (inferred).

## Decisions that span engines

Each page lists the decisions its engine needs first.  These are taken once, by the first engine that meets them, and bind the rest.

- **Parameters the server cannot type**: inference from the SQL around the parameter, `-- param:` markers only, or both, and whether inference is shared code.
- **Collection methods on a provider without `DbBatch`**: a fallback that runs the commands one by one, or a refusal.
- **Drivers that serve more than one engine**: `DriverEngineOf` returning the existing `[Flags]` `MethodEngines`, as the MySQL and MariaDB page proposes.
- **Room in the repository for a third engine**: where its pinned images are named, since rule 5 of the root `AGENTS.md` cannot hold them, and the grammar of `tools/test-scopes.txt`.

## Pages

- [MySQL and MariaDB](mysql-and-mariadb.md): what the two engines share, what differs, where each seam goes, and the server-side prepare both describe with.
- [SQLite](sqlite.md): describing below ADO.NET, the authorizer, and what a reader of the SQL's text must supply.
- [Oracle](oracle.md): keeping the user's text from running, `:name` parameters, and testing on one major version.
- [Excluded engines](excluded-engines.md): BigQuery and Snowflake, what was tried, and what would bring each back.

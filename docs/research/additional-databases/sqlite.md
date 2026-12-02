# SQLite

**Verdict: feasible, and SQLite is the engine that tells a describer least.**  Describing without executing is easy and can be made strong: the describer prepares the text with `sqlite3_prepare_v2` through SQLitePCLRaw and never steps it.  The prepared statement gives each column's name, the declared type of a column that comes straight from a table, its origin (database, table, column) and, through the catalog, the table's `NOT NULL` and primary-key facts.  What SQLite does not have at all is a type for anything else: no parameter has a type, and no expression column has a type (`count(*)`, `CAST(x AS INTEGER)` and `coalesce(...)` all have a null declared type).  There is no nullability flag, and origin plus catalog gives a wrong "not null" through outer joins, compound selects, scalar subqueries, views, and the bare columns of an aggregate query without `GROUP BY`, which SQLite fills with `NULL` over an empty set.

**Difficulty: comparable to SQL Server's describer (9,696 source lines, its renaming and all generator work left out) for parity, with the cost moved.**  The calls are much smaller than either existing describer's, but parity needs three things neither has in this form: a parameter-type inferrer, an expression-column typer, and a nullability gate plus a proof layer like PostgreSQL's.  Counted on the same scope, describer source lines alone, the estimate is about 6.8-10.5k lines for parity, or about 3.8-5.5k for a first version that asks the user to declare untyped parameters and expression columns and stops at catalog plus gate.  Renaming (about 1.5k) and the generator (1.5-2.5k) come on top of either ([size](#size)).  Testing is cheaper than for any server engine: there are no containers, and a NuGet package pins the native library.

**Top risks:**

- **Types live in the user's head, not in the engine.**  Every parameter, and every column that is not a bare table column, has no type.  Declared types are free text (`VARCHAR(200)`, `JSON`, `BOOLEAN`, or none), and in a table that is not `STRICT` the stored value need not match the declared type.
- **The obvious nullability is wrong.**  Origin plus `NOT NULL` from the catalog says "not null" for the outer side of a join, for every arm of a `UNION`, for a scalar subquery, for a view's outer-joined column, and for a bare column beside an aggregate in a query without `GROUP BY` (`SELECT name, count(*) FROM authors WHERE id = -1` returns one row whose `name` is `NULL`).  `Microsoft.Data.Sqlite`'s `GetSchemaTable().AllowDBNull` makes exactly this mistake.
- **The ADO.NET path executes, and so can a bare prepare.**  `SqliteCommand.ExecuteReader(CommandBehavior.SchemaOnly)` steps every statement.  Preparing some `PRAGMA`s changes the connection without a step.  The describer must work below ADO.NET, with an authorizer and a check of the unprepared tail.

**Date and versions.**  The research was done on 2026-11-29 on macOS osx-arm64 with the .NET 10 SDK.  The main probes used `Microsoft.Data.Sqlite.Core` 10.0.8 with `SQLitePCLRaw.bundle_e_sqlite3` 3.0.5 on `net8.0` (rolled forward), which loads native SQLite **3.53.4** (source id `2026-07-24 19:02:57 bf7c7f30...`).  A second probe used `System.Data.SQLite` 2.0.4 with `SourceGear.sqlite3` 3.53.4 on `net10.0`.  The `Microsoft.Data.Sqlite` source read is `dotnet/efcore` branch `release/10.0`, `src/Microsoft.Data.Sqlite.Core/`.  The probe programs were throwaway and are not kept; their SQL and condensed results are on this page.

Each finding is marked **verified** (probed hands-on with the versions above), **read** (with its source), or **inferred**.

## Contents

- [Testing](#testing)
- [The probe schema](#the-probe-schema)
- [Describing without executing](#describing-without-executing)
- [Parameter types](#parameter-types)
- [Column types](#column-types)
- [Column nullability](#column-nullability)
- [Column origin](#column-origin)
- [Statements without rows and other shapes](#statements-without-rows-and-other-shapes)
- [Connection, errors and secrets](#connection-errors-and-secrets)
- [Generator side](#generator-side)
- [Difficulty and risks](#difficulty-and-risks)
- [Decisions to make first](#decisions-to-make-first)
- [Sources](#sources)

## Testing

SQLite passes the testability bar without Docker.  A floor, a default and a nightly run are library versions instead of images.

### Libraries and the SQLite they load

Measured with `select sqlite_version()` on osx-arm64 (verified):

| Package reference | SQLitePCLRaw | Native SQLite |
|----|----|----|
| `Microsoft.Data.Sqlite` 11.0.0 (`net10.0` only) | `bundle_e_sqlite3` 3.0.5, which brings the NuGet package `SQLite` 3.53.4 | 3.53.4 |
| `Microsoft.Data.Sqlite` 11.0.0 plus `SQLite` 3.54.1 | 3.0.5 | 3.54.1 |
| `Microsoft.Data.Sqlite.Core` 10.0.8 plus `bundle_e_sqlite3` 3.0.5, `net8.0` | 3.0.5 | 3.53.4 (runs on `net8.0`) |
| `Microsoft.Data.Sqlite.Core` 10.0.8 plus `bundle_e_sqlite3` 2.1.14, `net8.0` | 2.1.14 | 3.54.0 |
| `Microsoft.Data.Sqlite` 10.0.0 | 2.1.11 | 3.49.1 (`NU1903`: GHSA-2m69-gcr7-jv3q) |
| `Microsoft.Data.Sqlite` 9.0.0 | 2.1.10 | 3.46.1 (`NU1903`: the same advisory) |
| `System.Data.SQLite` 2.0.4 plus `SourceGear.sqlite3` 3.53.4 | none | 3.53.4 |
| macOS system `sqlite3` (Darwin 27) | none | 3.54.0 (Apple's build) |

- **In SQLitePCLRaw 3.x the native library is a separate NuGet package named `SQLite`** (author Eric Sink), whose first three version numbers are the SQLite version.  Its published versions are 3.53.4, 3.54.0 and 3.54.1; the `SQLite` versions 3.8 to 3.13 are an unrelated legacy package (read on nuget.org).
- **One `PackageReference Include="SQLite" Version="3.54.1"` pins the SQLite of a test project exactly** (verified).
- Other pinnable native packages are `SQLitePCLRaw.lib.e_sqlite3` 3.50.3 and 3.53.3, and `SourceGear.sqlite3` 3.50.4.x and 3.53.x; this family also names its versions after SQLite (read on nuget.org).
- The native packages ship `linux-x64`, `linux-arm64`, `osx-arm64`, `osx-x64`, `win-*`, musl and more, so CI and a Mac run the same SQLite (read in the package).
- **`System.Data.SQLite` 2.0.x is managed only.**  Without a native package it throws `DllNotFoundException: e_sqlite3`; with `SourceGear.sqlite3` it works (verified).  It adds nothing that `Microsoft.Data.Sqlite` lacks for this purpose.
- **The tool targets `net8.0`, and `Microsoft.Data.Sqlite` 11.0.0 has only a `net10.0` asset.**  The tool can reference `Microsoft.Data.Sqlite.Core` 10.0.x with `SQLitePCLRaw.bundle_e_sqlite3` 3.0.5, verified to run on `net8.0`, or `Microsoft.Data.Sqlite` 10.0.15, which brings bundle 2.1.13 (read in its nuspec on nuget.org; not loaded).
- Licences: `Microsoft.Data.Sqlite` is MIT, SQLitePCLRaw is Apache-2.0, SQLite is public domain, and `System.Data.SQLite`'s nuspec says "Public Domain".  All can be redistributed in the tool (read in the nuspecs).

### Floor, default and nightly

| Role | SQLite | How it is pinned |
|----|----|----|
| Default | 3.53.4 | The SQLite the tool ships: `bundle_e_sqlite3` 3.0.5 and NuGet `SQLite` 3.53.4 |
| Floor | 3.46.1 or 3.49.1 | `SQLitePCLRaw.bundle_e_sqlite3` 2.1.10 or 2.1.11, a change of SQLitePCLRaw major (inferred); anything older needs a self-built amalgamation |
| Nightly | 3.54.1, and a 3.50.x | NuGet `SQLite` 3.54.1 (verified); `SourceGear.sqlite3` 3.50.4.5 (inferred, never loaded) |

- **Only the default and the 3.54.1 nightly pin were verified as native swaps.**  A test project on `Microsoft.Data.Sqlite` 11.0.0 (SQLitePCLRaw 3.0.5) loaded 3.53.4 by default and 3.54.1 with a `PackageReference` to `SQLite` 3.54.1 set by an MSBuild property (verified).  CI would run the matrix the same way, as `dotnet test -p:SqliteNative=<version>` (inferred).
- **The floors 3.46.1 and 3.49.1 were measured only as whole stacks**: `Microsoft.Data.Sqlite` 9.0.0 and 10.0.0, which bring SQLitePCLRaw 2.1.10 and 2.1.11 (verified).  A floor pinned this way changes the SQLitePCLRaw major under the describer and the generated code, from 3.x to 2.1.x, not only the native library (inferred).  Whether the 2.1.x natives load under SQLitePCLRaw 3.x was not tested.
- **`SourceGear.sqlite3` 3.50.4.5 is published** (read in the NuGet index) **but was never loaded**, so the 3.50.x nightly pin is inferred.
- **Both NuGet floors carry the GHSA-2m69-gcr7-jv3q audit warning.**  `NU1903` is already in `WarningsNotAsErrors` in [`Directory.Build.props`](../../../Directory.Build.props), so it does not break the build.
- **A floor older than 3.46.1**, such as 3.37.2 (Ubuntu 22.04) or 3.45.1 (Ubuntu 24.04), means building `sqlite-amalgamation-<ver>.zip` from sqlite.org into a `libe_sqlite3` in CI.  `SQLitePCLRaw.provider.sqlite3` against the system library is not a pin, since each OS has another version (inferred).
- **The floor is the oldest SQLite that users' applications are expected to run on, not the describer's.**  The shipped tool always describes with its own bundled SQLite.  Swapping the native library in tests therefore checks two things: that the describer gives the same answers on other SQLite versions, and, in end-to-end runs, that generated code works on the floor runtime.
- **Root [`AGENTS.md`](../../../AGENTS.md) rule 5 speaks of images** ("names a major and a minor") (read).  It needs a wording for a library version before SQLite is added (inferred).

### What is special about testing SQLite

- **There are no containers**, so the database tests can be ordinary test projects.  Live description is so cheap that most describer tests can run live in a unit-test project; capture and replay fixtures are still worth having for bundles and replay (inferred).
- **A fixture is a DDL script** applied to `:memory:` or to a temporary file (inferred).
- **The realistic corpus's oracle is trivial**: copy the seeded file, or seed `:memory:`, and execute each case to observe which columns hold `NULL`.  The "observed" truth of [the nullability probe](#the-probe) was found this way (verified).
- **The renaming vocabulary comes from the engine** (verified on 3.53.4): `sqlite3_keyword_count()` is 147 keywords (names through `sqlite3_keyword_name`, by P/Invoke), `pragma_function_list` has 168 distinct functions, `pragma_pragma_list` 67 pragmas and `pragma_module_list` 12 modules.  It is generated on the floor and the default, as PostgreSQL's [`VocabularyTests`](../../../tests/DatabaseTests/Postgres/Renaming/VocabularyTests.cs) does.  SQLite compares identifiers case-insensitively in ASCII.
- **An end-to-end `all_types` table** holds one row per convention of the [type map](#a-proposed-c-map), written and read back through generated methods and Dapper, in a `STRICT` and a non-`STRICT` variant, since their storage differs (inferred).
- **The native library is large.**  `sqlite.3.53.4.nupkg` is 27.5 MB (26.3 MiB) packed, and its `runtimes/` folder unpacks to 54.9 MB (52.3 MiB) in 30 RID folders, one native library each (1.4 MB for `linux-x64`, 1.6 MB for `osx-arm64`, 1.9 MB for `win-x64`); 3.54.1 is about the same, 27.6 MB packed and 52 MiB unpacked (verified with `ls` and `du`).  A `dotnet tool` package carries all of it unless trimmed to the supported RIDs (inferred).  A step of [`tools/check-tool-install.sh`](../../../tools/check-tool-install.sh) must prove that `e_sqlite3` loads from the installed tool, as it does for SqlClient's native SNI.
- **The oldest-driver project** is the oldest supported `Microsoft.Data.Sqlite`, for example 8.0.x, with the end-to-end `.sql` files linked in (inferred).
- **[`CallRecordTests`](../../../tests/SqlSource.Tool.Tests/Describing/Capture/CallRecordTests.cs)** lists the describers' namespaces in `Under` (read), so it gains the SQLite describer's (inferred).

## The probe schema

Every probe on this page ran against this schema and seed (verified; the seed is a few rows that leave `bio`, `born`, `rating` and `uid` null in some rows).

```sql sqlite
CREATE TABLE canary(x INTEGER);
CREATE TABLE authors(id INTEGER PRIMARY KEY, name TEXT NOT NULL, bio TEXT, born DATE,
    rating NUMERIC(5,2), active BOOLEAN NOT NULL DEFAULT 1, uid BLOB,
    created INTEGER NOT NULL DEFAULT (unixepoch()));
CREATE TABLE books(id INTEGER PRIMARY KEY AUTOINCREMENT, author_id INTEGER NOT NULL REFERENCES authors(id),
    title VARCHAR(200) NOT NULL, price DECIMAL(10,2), published_at DATETIME, meta JSON, guid TEXT);
CREATE TABLE s(id INTEGER PRIMARY KEY, n INT NOT NULL, t TEXT, r REAL NOT NULL, b BLOB, a ANY) STRICT;
CREATE TABLE w(k TEXT PRIMARY KEY, v INTEGER NOT NULL) WITHOUT ROWID;
CREATE TABLE g(a INTEGER NOT NULL, b INTEGER GENERATED ALWAYS AS (a*2) VIRTUAL,
    c TEXT GENERATED ALWAYS AS (upper('x')) STORED NOT NULL);
CREATE TABLE pk(code TEXT PRIMARY KEY, x INT);
CREATE TABLE notype(a, b);
CREATE VIEW v_books AS SELECT b.id, b.title, a.name AS author FROM books b JOIN authors a ON a.id = b.author_id;
CREATE VIEW v_left AS SELECT a.name, b.title FROM authors a LEFT JOIN books b ON b.author_id = a.id;
CREATE TRIGGER trg AFTER INSERT ON authors BEGIN DELETE FROM canary; END;
```

## Describing without executing

### The mechanism

For each query, on a connection opened as [connection, errors and secrets](#connection-errors-and-secrets) says:

1. **Install an authorizer** (`raw.sqlite3_set_authorizer`) that returns `SQLITE_DENY` for `SQLITE_PRAGMA` (19), `SQLITE_ATTACH` (24), `SQLITE_DETACH` (25), `SQLITE_TRANSACTION` (22) and `SQLITE_SAVEPOINT` (32).  Denying every DDL code as well (`SQLITE_CREATE_*`, `SQLITE_DROP_*`, `SQLITE_ALTER_TABLE`) gives a clean refusal of DDL, like PostgreSQL's [SQLSRC233](../../../site/diagnostics.md#sqlsrc233) (inferred).
2. **Prepare once with `raw.sqlite3_prepare_v2(db, sql, out stmt, out tail)`, and refuse when `tail` holds anything but white space and comments.**  SQLite stops after the first `;`, and a trailing comment comes back as tail, so the tail is checked with SqlSource's own lexer for the `sqlite` dialect (verified: `SELECT 1 -- c\n ; /* c */` leaves the tail `  /* c */`).
3. **Read everything from the prepared statement without calling `sqlite3_step`**: `sqlite3_column_count`, `_name`, `_decltype`, `_database_name`, `_table_name` and `_origin_name`; `sqlite3_bind_parameter_count` and `_name`; `sqlite3_stmt_readonly`; then `sqlite3_table_column_metadata` for each origin, and catalog reads in the describer's own text (`pragma_table_xinfo`, `pragma_index_list`, `sqlite_schema`).
4. **For proofs, optionally switch the same statement object to EXPLAIN mode** with `sqlite3_stmt_explain(stmt, 1)` (bytecode) or `(stmt, 2)` (query plan), SQLite 3.43 and later, and step that.  No second text is prepared, so there is no `"EXPLAIN " + userText` to get wrong.  `sqlite3_stmt_explain(stmt, 0)` restores the statement with its columns intact (verified).  SQLitePCLRaw 3.0.5 does not wrap this function; a `DllImport("e_sqlite3")` P/Invoke works (verified).

### Evidence

All verified.

| Probe | Result |
|----|----|
| `sqlite3_prepare_v2`, never stepped, of `DROP TABLE canary`, `DELETE FROM canary`, `INSERT INTO authors(name) VALUES ('x')`, `CREATE TABLE zz(x)`, `ATTACH '<file>' AS att`, `VACUUM INTO '<file>'`, `SELECT load_extension('nothing')` | All prepare with rc 0.  Afterwards `canary` has its 1 row, `authors` is unchanged, `zz` does not exist, and neither file was created |
| `SELECT 1; DROP TABLE canary` | rc 0, tail `" DROP TABLE canary"`, `readonly=1`, `canary` intact |
| `BEGIN; DELETE FROM canary; COMMIT` | Prepares `BEGIN` alone (`readonly=1`, 0 columns); the tail is the rest |
| Prepares of `DELETE`, `DROP TABLE`, `INSERT ... RETURNING`, `CREATE INDEX` on a `Mode=ReadOnly` connection | The file's SHA-256 and mtime are unchanged; no `-journal` or `-wal` file appears |
| Stepping `EXPLAIN DELETE FROM canary` | 5 bytecode rows, `isexplain=1`, `canary` intact |
| `sqlite3_stmt_explain(stmt, 1)`, then `2`, then `0` on a prepared `RIGHT JOIN` | Bytecode, then the plan, then the normal statement with its columns (`decltype=TEXT`, table `books`) |
| `PRAGMA query_only=1` on a fresh connection, then a stepped `DELETE` | rc 8, "attempt to write a readonly database" |

### Ways the text can act anyway

- **`Microsoft.Data.Sqlite` must never carry user SQL in the tool.**  `SqliteCommand.ExecuteReader(behavior)` ignores every `CommandBehavior` flag but `CloseConnection` (read in `SqliteCommand.ExecuteReader`).  `SqliteDataReader.NextResult` steps each statement and runs one with no columns to completion before it returns, and `Dispose` calls `NextResult` until the end (read in `SqliteDataReader`).  `GetSchemaTable` also runs queries of its own over the user's tables (`SELECT typeof(col) FROM table GROUP BY ...`, read in `SqliteDataReader.GetSchemaTable`).
- **With `SchemaOnly`, all four canaries ran** (verified): `DELETE FROM canary; SELECT 1` deleted; `SELECT 1; DELETE FROM canary` deleted when the reader was disposed; `INSERT INTO canary VALUES (2) RETURNING x` inserted without a single `Read`; `DROP TABLE canary` dropped the table.
- **`System.Data.SQLite` 2.0.4 does honour `SchemaOnly`**: the same four canaries left the table untouched (verified).  That is no reason to use it: it is a large managed provider whose behaviour the describer would have to pin by version, and the raw API is smaller and exact (inferred).
- **`PRAGMA`s act at prepare time.**  Prepared and never stepped, each on a fresh connection (verified):

  | `PRAGMA` prepared | Before | After |
  |----|----|----|
  | `query_only=0` | 1 | 0 |
  | `foreign_keys=0` | 1 | 0 |
  | `recursive_triggers=1` | 0 | 1 |
  | `cache_size=77` | -2000 | 77 |
  | `temp_store=2` | 0 | 2 |
  | `writable_schema=1` | 0 | 1 |
  | `journal_mode=wal` | `delete` | `delete` (unchanged) |
  | `user_version=42` | 0 | 0 (unchanged) |

- **So a `.sql` file can switch off a `query_only` guard for the rest of the session.**  In one probe, a never-stepped `PRAGMA query_only=0` on a connection set to `query_only=1` was followed by a stepped `DELETE FROM canary`, which completed with rc 101 (`SQLITE_DONE`) (verified).  The authorizer refuses the `PRAGMA` at prepare: rc 23 `SQLITE_AUTH`, "not authorized" (verified).  A lexical refusal of `PRAGMA` is a second layer, as PostgreSQL's `StatementShape` is ([why a query cannot run a statement](../../architecture/postgres-describer.md#why-a-query-cannot-run-a-statement)).
- **Triggers do not fire at prepare, but they are compiled in.**  Preparing `INSERT INTO authors(name) VALUES ('q') RETURNING id` reported the authorizer call `9:canary::main:trg`, the `DELETE` inside trigger `trg` (verified).  It is harmless, and useful as an analysis signal.
- **Opening is not free of writes.**  `Mode=ReadWriteCreate`, the provider's default, creates a missing file.  Opening a database with a hot journal rolls it back, and a WAL database needs its `-shm` (read in the SQLite docs).  `Mode=ReadOnly` refuses a missing file with code 14 (verified).  The alternatives are a `file:...?immutable=1` URI, or a private in-memory copy made with the backup API, which also makes `query_only` irrelevant (inferred).  WAL databases and `immutable=1` were not tested.

### Defence in depth and its canaries

The proposed layers (inferred): a read-only open, `PRAGMA query_only=1` set by the describer, the authorizer, the tail check, and a wrapper around `sqlite3_step` that asserts `sqlite3_stmt_isexplain` is not 0, so that no code path steps a statement that is not an EXPLAIN.

Canary tests, modelled on SQL Server's [`SafetyTests`](../../../tests/DatabaseTests/SqlServer/Describer/SafetyTests.cs) (inferred):

- `DROP TABLE`, `DELETE` and `INSERT ... RETURNING`, alone and hidden after a `;`.
- A `PRAGMA query_only=0` followed by a `DELETE` in the next describe of the same session.
- `ATTACH` and `VACUUM INTO` a path, after which no file exists.
- A statement whose trigger writes.
- A hash of the database file before and after a whole run.

## Parameter types

- **SQLite never infers a parameter's type.**  `sqlite3_bind_parameter_count` and `_name` give names alone; the C API has no function for a parameter's type (verified, and read in the C API list).  `SELECT @p` has a null declared type (verified).
- **The engine accepts `?`, `?NNN`, `:name`, `@name` and `$name` natively** (verified: `@p`, `:n`, `$b`, `?` and `?5` all bound).
- **A name used twice is one slot** (verified):

  ```sql sqlite
  SELECT @p, @q + 1 FROM authors
  WHERE id = @id AND name = :n AND bio = $b AND born = ? AND rating = ?5 AND id = @id
  ```

  gives a count of 6: `@p`, `@q`, `@id`, `:n`, `$b` and one nameless slot.
- **No rewrite of the text, and no `check` call like PostgreSQL's, is needed**, since `@name` is native (verified) and `Microsoft.Data.Sqlite` hands `CommandText` to `sqlite3_prepare_v2` unchanged (read in `SqliteCommand.PrepareAndEnumerateStatements`).
- **`Microsoft.Data.Sqlite` matches a `ParameterName` without a prefix by trying `@`, `$` and `:`** (read in `SqliteParameter.FindPrefixedParameter`; verified: `AddWithValue("id", 1)` bound `@id`).  That is what [`BindingContext.NameOf`](../../../src/SqlSource/Generation/Emitting/BindingContext.cs) already emits.
- **A parameter's nullability has no source but the `-- param:` marker's `null`**, as for every engine.

### What a describer can do

1. **Read the SQL (recommended).**  Find each `@p` in a position whose type is known, and take the type of the other side from the same statement: `col <op> @p`, `col [NOT] IN (@p, ...)`, `col BETWEEN @p AND @q`, `INSERT INTO t(cols) VALUES (...)`, `UPDATE t SET col = @p`, and `LIMIT` or `OFFSET @p` (integer).  SQL Server's `operands` call is the model ([the text of `operands`](../../architecture/sqlserver-describer.md#the-text-of-operands)): rewrite the other operand's tokens into `SELECT <operand> FROM <the same FROM>` and prepare it, never stepped, to read its declared type and origin.  The query's own `FROM` resolves aliases, so the describer does not.  This gives the column's declared type with its facets (`VARCHAR(200)`).  It is a hand-written reader of SQLite's grammar (inferred).
2. **Read the bytecode.**  `EXPLAIN` shows `Variable n → rX` followed by a comparison against `Column cursor,col → rY`, and `OpenRead cursor rootpage` maps the cursor to a table through `sqlite_schema.rootpage` (verified).  The comparison's `P5` carries its affinity: 82 is `0x10` (jump if null) plus `0x42` TEXT, and 83 is NUMERIC (verified, excerpt below).  An `id = @q` became `SeekRowid`, an integer key.  It works for simple shapes, but the bytecode is undocumented, changes between versions, and gives an affinity rather than the declared type (read in sqlite.org/opcode.html).  It is a cross-check at most.
3. **Require a declaration.**  SqlSource has one: `-- param: @p <type> [null|not null] [-> CSharpType]` ([giving a parameter a type](../../../site/reference/parameters.md#param-marker)).  [SQLSRC228](../../../site/diagnostics.md#sqlsrc228) ("Declared type is not valid") cannot be checked, since any word is a valid declared type to SQLite; the describer can only compute its affinity.  For SQLite the declaration decides the C# type, and the value is bound by its CLR type (`SqliteValueBinder`), so `-- param: @p -> long` is enough for generated code (read).

The bytecode of `SELECT name FROM authors WHERE name = @p AND id = @q AND rating > @r` (verified, condensed):

```text
 addr opcode     p1  p2  p3  p4        p5
    2 Variable    2   1   0             0   -- @q into r1
    3 SeekRowid   0  10   1             0   -- id = @q as a rowid seek
    4 Column      0   1   2             0   -- authors.name
    5 Ne          3  10   2  BINARY-8  82   -- against @p (r3), TEXT affinity
    6 Column      0   4   2             0   -- authors.rating
    7 Le          4  10   2  BINARY-8  83   -- against @r (r4), NUMERIC affinity
   12 Variable    1   3   0             0   -- @p into r3
   13 Variable    3   4   0             0   -- @r into r4
```

**The credible answer** (inferred): reading the SQL covers most real parameters (equality and `IN` against columns, `INSERT` and `UPDATE` targets, `LIMIT`).  For the rest, the describer reports an error like [SQLSRC226](../../../site/diagnostics.md#sqlsrc226) that asks for a `-- param:` type, or the generator types the parameter `object` and binds it by value (`ParameterBinder.AppendByValue` in [`ParameterBinder`](../../../src/SqlSource/Generation/Emitting/ParameterBinder.cs)).  The choice changes what users see, so it is the owner's.

## Column types

### What comes back

- **Per column** (verified): the name; `sqlite3_column_decltype`, the column definition's type text verbatim with its facets (`VARCHAR(200)`, `NUMERIC(5,2)`, `DECIMAL(10,2)`, `JSON`, `BOOLEAN`, `DATE`, `DATETIME`, `ANY` in a `STRICT` table), or null for a column declared without a type; and the origin database, table and column.
- **Through `sqlite3_table_column_metadata`** (verified): the declared type, collation, `notnull`, `pk` and `autoinc`.
- **Nothing else.**  There is no length, precision, unsigned, character set, enum or array metadata beyond the declared type's text.
- **Every expression column has a null declared type** (verified): `count(*)`, `sum`, `coalesce`, `CASE`, literals, `id + 1`, `CAST(name AS INTEGER)`, `json_extract`, `date()`, window functions, a `COLLATE` applied to a column, and the columns of a recursive CTE.
- **A column that passes through a subquery, a CTE, a view or `RETURNING` keeps its declared type and origin** (verified).

### What `Microsoft.Data.Sqlite` reports instead

Read in source and verified.  None of it is usable by the describer, since it needs a stepped statement.

- `GetDataTypeName` strips facets (`VARCHAR(200)` gives `VARCHAR`).  For an expression it falls back to the storage class of the current row's value: `MAX(id)` was `BLOB` over an empty set and `INTEGER` over rows, and `json_extract` was `INTEGER` for one row's value.
- `GetSchemaTable().DataType` is the most common storage class in the table's data: `NUMERIC(5,2)` gives `Double`, `DATE` `String`, `BOOLEAN` `Int64`, and `ANY` `String`.

### A proposed C# map

By SQLite's affinity rules plus well-known names, with how `Microsoft.Data.Sqlite` reads and writes each (read in `SqliteValueReader` and `SqliteValueBinder`; conversions verified in the table after this one):

| Declared type | Proposed C# | Driver behaviour and surprises |
|----|----|----|
| Contains `INT` (`INTEGER`, `INT`, `BIGINT`, `SMALLINT`, ...) | `long` (`int` only on request) | SQLite has one 64-bit integer, so `INT` does not mean 32 bits.  `GetFieldValue<int>` is `checked`: 2^40 throws `OverflowException` |
| `BOOLEAN`, `BOOL` (NUMERIC affinity) | `bool` | Read as `GetInt64() != 0`, so the text `'true'` reads `false`; written as 0 or 1 |
| `DATE` | `DateOnly` (or `DateTime`) | TEXT `yyyy-MM-dd` is parsed; a REAL or INTEGER is read as a Julian day |
| `DATETIME`, `TIMESTAMP` | `DateTime` | Written as TEXT `yyyy-MM-dd HH:mm:ss.FFFFFFF`.  An INTEGER is read as a Julian day, so a Unix-epoch INTEGER throws `ArgumentOutOfRangeException`.  Unix time maps to `long`, or to a converter |
| `TIME` | `TimeOnly` | TEXT only |
| Text holding an offset | `DateTimeOffset` | TEXT with the offset |
| `DECIMAL`, `NUMERIC(p,s)` (NUMERIC affinity) | `decimal` | Stored as REAL when the text looks numeric, so 9.99 is a double on disk.  Read by parsing the value's text, so a 23-digit TEXT value is kept exactly.  Precision is lost on write unless the column has TEXT affinity |
| `REAL`, `DOUBLE`, `FLOAT` | `double` | |
| Contains `CHAR`, `CLOB` or `TEXT` | `string` | A length is never enforced: `VARCHAR(200)` holds 1 MB |
| `JSON` | `string` (or the [JSON opt-in](../../../site/reference/library-types-and-json.md#json-opt-in)) | SQLite has no JSON type; `JSON` is text with NUMERIC affinity.  The results of `->`, `->>` and `json_*` are untyped, and `->>` returns the JSON value's SQL type |
| `GUID`, `UUID`, `UNIQUEIDENTIFIER` | `Guid` | Written as uppercase TEXT by default; read from TEXT or a 16-byte BLOB.  EF Core uses TEXT and other applications BLOB, so the convention is a choice |
| `BLOB`, or no type | `byte[]`, or `object` | A column with no type has BLOB affinity and holds anything |
| `ANY` in a `STRICT` table | `object` | |
| An expression (no declared type) | unknown | Needs the typer of [difficulty and risks](#difficulty-and-risks), or `-- column: x -> T` |

`GetFieldValue<T>` conversions (verified):

| `T` | Stored value | Result |
|----|----|----|
| `DateTime` | `'2024-05-06 07:08:09'` | 2024-05-06 07:08:09 |
| `DateTime` | `1700000000` | `ArgumentOutOfRangeException` |
| `DateTime` | `2460436.5` | 2024-05-06 00:00:00 (a Julian day) |
| `DateTimeOffset` | `'2024-05-06 07:08:09+02:00'` | 2024-05-06 07:08:09 +02:00 |
| `DateOnly` | `'2024-05-06'` | 2024-05-06 |
| `TimeOnly` | `'07:08:09'` | 07:08:09 |
| `bool` | `'true'` | `false` |
| `bool` | `1` | `true` |
| `decimal` | `9.99` | 9.99 |
| `decimal` | `'12345678901234567890.123'` | 12345678901234567890.123 |
| `Guid` | `'0F8FAD5B-D9CB-469F-A165-70867728950E'` | the Guid |
| `int` | `1099511627776` | `OverflowException` |
| `long` | `'abc'` | 0, with no error |
| `string` | `42` | `"42"` |
| `double` | `'1.5'` | 1.5 |
| `byte[]` | `'abc'` | the text's bytes, with no error |

- **In a table that is not `STRICT`, any column holds any storage class**, and the silent cases above (`'abc'` as `long`, text as `byte[]`) give a wrong value without an error (verified).
- **`STRICT` tables (3.37 and later) enforce `INT`, `INTEGER`, `REAL`, `TEXT`, `BLOB` and `ANY`**, and are the only place a declared type is a guarantee (read in sqlite.org/stricttables.html).

### The sidecar's type

Proposed (inferred): a `SqliteType` of `Name`, the declared type verbatim or `""` for none; `Affinity`, one of `integer`, `text`, `blob`, `real` and `numeric`, by the rules of [datatype3.html](https://sqlite.org/datatype3.html) section 3.1; and `Strict`.  An expression column still needs a non-null type to keep `formatVersion` compatible ([the sidecar format](../../architecture/sidecar-format.md)).  It could be `Name: ""` with no affinity, and the generator then either requires `-- column: x -> T`, a new diagnostic, or maps it to `object`.  Recording where such a type came from needs a provenance field on a column, which the format has today only for a parameter (`typeSource`).

## Column nullability

**No per-column nullable flag exists.**  The sources are `sqlite3_table_column_metadata(...).notNull` for a column with an origin, and rules that SQLite does not report:

- **A rowid alias is never null but reports `notnull=0`.**  That is an `INTEGER PRIMARY KEY` (`authors.id`; `books.id` with `AUTOINCREMENT`; `s.id`), and `rowid` and `_rowid_`, which report the alias's origin.  The rule: `pk=1`, the sole key column, declared type exactly `INTEGER`, in a rowid table (read in sqlite.org/lang_createtable.html#rowid; verified `notnull=0 pk=1`).
- **A `PRIMARY KEY` that is not an integer can be null in a rowid table** (verified: `pk.code TEXT PRIMARY KEY` held a `NULL`).
- **In a `WITHOUT ROWID` table the key reports `notnull=1`** (verified).
- **In a `STRICT` table, primary-key columns are implicitly `NOT NULL`** (read in sqlite.org/stricttables.html; not probed with a key that is not an integer).
- **A `GENERATED ... STORED NOT NULL` column reports `notnull=1`, and a `VIRTUAL` one without `NOT NULL` reports 0** (verified), though `g.b`, `a*2` over a `NOT NULL` `a`, is never null.

### The probe

All verified.  Columns are in select-list order; Y means the column can be null and N that it cannot.  "Catalog" is the origin's `notnull` with the rowid rule applied, and "MDS" is `Microsoft.Data.Sqlite`'s `GetSchemaTable().AllowDBNull`.  A wrong "not null" is in bold.  "Empty" means `AllowDBNull` had no value.

| Case | Truth | Origin reported | Catalog | MDS `AllowDBNull` |
|----|----|----|----|----|
| Plain `id, name, bio` | N N Y | yes | N N Y | Y N Y (`id` over-reported) |
| Aliased `id AS author_id, name AS n` | N N | yes | N N | Y Y (every alias is nullable) |
| `LEFT JOIN`, `NOT NULL` `b.title` | Y | yes (`books.title`) | **N** | **N** |
| `RIGHT JOIN` (3.39 and later), `b.title` | Y | yes | **N** | **N** |
| `LEFT JOIN ... WHERE b.price > 0` | N | yes | N (right by luck) | N |
| `COUNT(*)`, `SUM`, `MAX`, `total`, `avg`, `group_concat` over no rows | N Y Y N Y Y | no | unknown | empty |
| `MAX(id) ... GROUP BY name` | N | no | unknown | empty |
| Bare `name` beside `count(*)` with no `GROUP BY`, over no rows | Y | yes (`authors.name`) | **N** | **N** |
| The same inside a subquery in `FROM`, a CTE, or a view | Y | yes (`authors.name`) | **N** | **N** |
| `COALESCE(bio,'')`, `ifnull(bio,'x')`, `COALESCE(bio,born)` | N N Y | no | unknown | empty |
| `CASE` without `ELSE`, with `ELSE 'x'`, `iif(...)` | Y N Y | no | unknown | empty |
| Literals `1`, `'x'`, `NULL`, `1.5`, `x'00'`, `CURRENT_TIMESTAMP` | N N Y N N N | no | unknown | empty |
| `id+1`, `name\|\|'!'`, `abs(id)`, `CAST(name AS INTEGER)`, `id/0`, `upper(bio)` | N N N N Y Y | no | unknown | empty |
| `UNION` of two `NOT NULL` columns | N | yes (first arm) | N | N |
| `UNION ALL` of `name` and nullable `bio` | Y | yes (first arm, `authors.name`) | **N** | **N** |
| Scalar subquery `(SELECT name FROM authors WHERE id = 99)` | Y | yes (`authors.name`) | **N** | Y |
| Subquery in `FROM`, and a CTE: `name, bio` | N Y | yes | N Y | N Y |
| Recursive CTE | N | no | unknown | empty |
| View of an inner join (`v_books`) | N N N | yes (through the view) | N N N | Y N Y |
| View with a `LEFT JOIN` (`v_left`) | N Y | yes | N **N** | N **N** |
| `ROW_NUMBER()`, `LAG(name)` | N Y | no | unknown | empty |
| `bio ... WHERE bio IS NOT NULL` | N | yes | Y (safe, noisy) | Y |
| `STRICT`, `WITHOUT ROWID`, generated, `TEXT` key | as the rules above | yes | right with the rules | right, but over-reports |
| `INSERT`, `UPDATE`, upsert `... RETURNING` | per column | yes, with origin | right | right |
| `EXISTS (...)`, `name IS NULL`, `name = 'x'`, `bio = 'x'` | N N N Y | no | unknown | empty |

- **`System.Data.SQLite` 2.0.4 also says `AllowDBNull=False` for the `LEFT JOIN`'s `title`** (verified), though it gets the rowid alias right and keeps an aliased `NOT NULL` column `False`.

### Bare columns of an aggregate query

SQLite accepts a column that is neither aggregated nor grouped beside an aggregate, a "bare column" (read in sqlite.org/lang_select.html, section 2.5).  A query with an aggregate in its select list and no `GROUP BY` returns exactly one row, even over an empty set, and its bare columns are then `NULL`, whatever the catalog says (verified).  Over a non-empty set a bare column comes from one of the set's rows: for a single `max()` or `min()`, the row that holds the maximum or minimum, and otherwise an arbitrary row (read there, and verified).  Since any table can be empty, every bare column of such a query can be null.

All verified on SQLite 3.53.4 (`Microsoft.Data.Sqlite.Core` 10.0.8, `SQLitePCLRaw.bundle_e_sqlite3` 3.0.5), against this schema with `authors` holding `(1, 'Ann', 'x')` and `(2, 'Bob', NULL)` and `books` one row of author 1:

```sql sqlite
CREATE TABLE authors(id INTEGER PRIMARY KEY, name TEXT NOT NULL, bio TEXT);
CREATE TABLE books(id INTEGER PRIMARY KEY, author_id INTEGER NOT NULL, title TEXT NOT NULL);
CREATE TABLE empty_t(id INTEGER PRIMARY KEY, name TEXT NOT NULL);
CREATE VIEW v_agg_empty AS SELECT name, count(*) AS n FROM authors WHERE id = -1;
CREATE VIEW v_agg_all AS SELECT name, max(id) AS m FROM empty_t;
```

Every origin column below reported `notnull=1` through `sqlite3_table_column_metadata` (`authors.id`: `notnull=0 pk=1`, a rowid alias) and `AllowDBNull=False` through `Microsoft.Data.Sqlite` (`authors.id`: `True`).  "Rows" is what the query returned.  "Truth" is for the origin columns, in order.  "Rule" is the answer of the gate rule proposed after the table, applied to the whole statement without levels (W widens to nullable, a dash leaves the catalog's answer); a wrong "not null" is in bold.

| Query | Rows | Truth | Rule |
|----|----|----|----|
| `SELECT name, count(*) AS n FROM authors WHERE id = -1` | `(NULL, 0)` | Y | W |
| `SELECT name, count(*) AS n FROM authors` | `(Ann, 2)` | Y (null when the table is empty) | W |
| `SELECT name, count(*) AS n FROM empty_t` | `(NULL, 0)` | Y | W |
| `SELECT name, max(id) FROM authors WHERE 0` | `(NULL, NULL)` | Y | W |
| `SELECT name, max(id) FROM authors` | `(Bob, 2)`: the row of the maximum | Y | W |
| `SELECT name, min(id) FROM authors` | `(Ann, 1)`: the row of the minimum | Y | W |
| `SELECT name, min(id) FROM authors WHERE 0` | `(NULL, NULL)` | Y | W |
| `SELECT name, max(bio) FROM authors WHERE id = 2` | `(Bob, NULL)`: a row exists, though the maximum is `NULL` | Y | W |
| `sum(id)`, `avg(id)`, `group_concat(name)` beside `name`, `WHERE 0` | `(NULL, NULL)` each | Y | W |
| `SELECT name, total(id) FROM authors WHERE 0` | `(NULL, 0)` | Y | W |
| `SELECT id, count(*) FROM authors WHERE 0` | `(NULL, 0)`: the rowid alias is null | Y | W |
| `SELECT a.name, b.title, count(*) FROM authors a JOIN books b ON b.author_id = a.id WHERE a.id = -1` | `(NULL, NULL, 0)` | Y Y | W W |
| `count(*) FILTER (WHERE id > 5)`, `count(DISTINCT bio)` beside `name`, `WHERE 0` | `(NULL, 0)` each | Y | W |
| `SELECT name, n FROM (SELECT name, count(*) AS n FROM authors WHERE id = -1)` | `(NULL, 0)` | Y | W |
| `WITH c AS (SELECT name, count(*) AS n FROM authors WHERE id = -1) SELECT name, n FROM c` | `(NULL, 0)` | Y | W |
| `SELECT name, count(*) FROM (SELECT name, max(id) AS m FROM authors WHERE 0) GROUP BY name`: the outer `GROUP BY` does not help | `(NULL, 1)` | Y | W |
| `SELECT name, n FROM v_agg_empty` | `(NULL, 0)` | Y | **-** in the query's text; W on the view's SQL |
| `SELECT name, m FROM v_agg_all` | `(NULL, NULL)` | Y | **-** in the query's text; W on the view's SQL |
| `SELECT name, myagg(id) FROM authors WHERE 0`, `myagg` registered with `CreateAggregate` | `(NULL, 0)` | Y | **-**: the lexer does not know `myagg` |
| Control: `... WHERE id = -1 GROUP BY name` | none | N | - |
| Control: `... GROUP BY name` | `(Ann, 1)`, `(Bob, 1)` | N | - |
| Control: `SELECT name, count(*) OVER () FROM authors WHERE id = -1` | none | N | W unless `OVER` is excluded |
| Control: `SELECT name, count(*) OVER () FROM authors` | `(Ann, 2)`, `(Bob, 2)` | N | W unless `OVER` is excluded |
| Control: `SELECT name, max(id, 0) FROM authors WHERE 0`, a scalar `max` | none | N | W unless arity is checked |
| `SELECT name, count(*) FROM authors WHERE id = -1 HAVING count(*) >= 0` | `(NULL, 0)` | Y | W |
| `SELECT name, count(*) FROM authors WHERE id = -1 HAVING count(*) > 0` | none; over `authors` alone, `(Ann, 2)` | N | W (safe, over-widens) |
| `SELECT name, (SELECT count(*) FROM books) FROM authors` | `(Ann, 1)`, `(Bob, 1)` | N | W (over-widens; the scalar-subquery gate widens it already) |
| `SELECT name FROM authors WHERE id = (SELECT max(id) FROM authors)` | `(Bob)` | N | W (over-widens) |
| `SELECT name FROM authors WHERE id IN (SELECT max(id) FROM authors WHERE 0)` | none | N | W (over-widens) |
| `SELECT name FROM authors WHERE EXISTS (SELECT count(*) FROM books)` | `(Ann)`, `(Bob)` | N | W (over-widens) |
| `SELECT a.name, s.n FROM authors a JOIN (SELECT count(*) AS n FROM books WHERE 0) s` | `(Ann, 0)`, `(Bob, 0)` | N | W (over-widens) |

- **An aggregate only in `HAVING` or `ORDER BY` does not make a query aggregate.**  `SELECT name FROM authors WHERE id = -1 HAVING count(*) >= 0` is refused at prepare, "HAVING clause on a non-aggregate query", and `SELECT name FROM authors ORDER BY count(*)` with "misuse of aggregate: count()" (verified).  One shape, `SELECT name FROM authors WHERE id = -1 ORDER BY count(*)`, prepared and returned no rows (verified); that it is not an aggregate query was not checked on a non-empty set.  So the select list is the place to look.
- **The engine lists its aggregates** (verified with `pragma_function_list`): type `a` (`geopoly_group_bbox`, and an aggregate the connection registered, such as `myagg`/1), and type `w`, which mixes the aggregates that can also be windows (`avg`, `count`/0 and /1, `group_concat`/1 and /2, `json_group_array`, `json_group_object`, `jsonb_group_array`, `jsonb_group_object`, `max`/1, `min`/1, `string_agg`/2, `sum`, `total`) with the functions that are only windows (`row_number`, `rank`, `dense_rank`, `percent_rank`, `cume_dist`, `ntile`, `lag`, `lead`, `first_value`, `last_value`, `nth_value`).  `max` and `min` with more than one argument are scalar (type `s`).  The lexer's list can be generated from it, as the renaming vocabulary is, with the window-only functions taken out by name (inferred).

**The rule** (inferred from the table): a select level is an aggregate level when its select list holds a call of an aggregate function, by name and arity, that no `OVER` follows (after its `FILTER` clause, if any), and the level has no `GROUP BY`.  When an aggregate level's columns can reach the result, every origin column of the statement becomes nullable.  The levels whose columns reach the result are the top level, a subquery in `FROM`, a CTE's body, and a view's SQL read from `sqlite_schema`.

- **It is right on every case of the table**: each Y is widened once the levels are the four above, the views' SQL is read and the application's aggregates are named.
- **With levels, it over-widens two of the table's cases**, where an aggregate level's column cannot be null: `HAVING count(*) > 0`, which proves a non-empty set, and a joined aggregate subquery (`JOIN (SELECT count(*) ...)`), whose aggregate level widens the other side's columns too.  Both are safe, and a proof could win them back.
- **Without levels, applied to the whole text, it also over-widens** a query whose aggregate is in a subquery of `WHERE`, `IN` or `EXISTS`, or in a scalar subquery of the select list.  Telling the levels apart needs only parentheses and the token before them (`FROM`, `JOIN`, `AS (` of a CTE), which the lexer has (inferred).
- **An aggregate the application registers with `CreateAggregate` is unknown to the lexer** and to the tool's connection, so the query cannot even be prepared unless the setting of [decision 8](#decisions-to-make-first) stubs it; that setting must say which names are aggregates, and the lexer's list gains them.

### Three layers, as PostgreSQL's

The describer only ever proves "not null" (inferred, modelled on [PostgreSQL's nullability](../../architecture/postgres-nullability.md)):

1. **The catalog** for each column with an origin, with the rowid-alias and `STRICT` rules ([the catalog](../../architecture/postgres-nullability.md#the-catalog)).
2. **The gate** ([the gate](../../architecture/postgres-nullability.md#the-gate)).  When the lexer finds `LEFT`, `RIGHT`, `FULL`, `OUTER`, `UNION`, `INTERSECT` or `EXCEPT`, a scalar subquery in the select list, or an aggregate level without `GROUP BY` whose columns reach the result ([bare columns of an aggregate query](#bare-columns-of-an-aggregate-query)), every origin column becomes nullable, by heuristic.  The probe shows that origin alone is not enough even without joins: compound selects, scalar subqueries, aggregate queries and views are wrong too.
3. **A proof layer** that wins precision back: total functions over non-null arguments, `count` and `total`, `coalesce` with a non-null arm, `CASE` with every arm non-null, literals, `WHERE x IS NOT NULL`, and outer joins that a filter reduces to inner joins.  SQL Server's [proofs of not null](../../architecture/sqlserver-describer.md#proofs-of-not-null) are the closest model.

- **Views need the gate applied to the view's own SQL**, read from `sqlite_schema.sql`.  `v_left.title` comes back with origin `books.title`, and nothing says it went through a join (verified).
- **The authorizer lists the reads inside a view**, so it tells the describer which views a statement reads (verified: `SELECT * FROM v_books` gave `20:books:title:main:v_books` and others, where the last field names the view).

### Is the plan usable for outer joins?

- **`EXPLAIN QUERY PLAN` marks the outer side** (verified):

  | Query | Plan rows |
  |----|----|
  | `authors a LEFT JOIN books b` | `SCAN a`; `SEARCH b USING AUTOMATIC COVERING INDEX (author_id=?) LEFT-JOIN` |
  | `books b RIGHT JOIN authors a` | `SCAN b`; `SEARCH a USING INTEGER PRIMARY KEY (rowid=?)`; `RIGHT-JOIN authors`; `SCAN a` under it |
  | `authors a FULL JOIN books b` | `SCAN a`; `SCAN b LEFT-JOIN`; `RIGHT-JOIN books`; `SCAN b` under it |
  | `authors a LEFT JOIN books b ... WHERE b.price > 0` | `SCAN b`; `SEARCH a USING INTEGER PRIMARY KEY (rowid=?)`: no `LEFT-JOIN`, and no `NullRow` in the bytecode |
  | `authors x LEFT JOIN authors y` | `SCAN x`; `SEARCH y ... LEFT-JOIN`; both columns' origin is `authors.name` |
  | `authors a LEFT JOIN (SELECT author_id, title FROM books) s` | `SEARCH books ... LEFT-JOIN`: the flattened subquery shows the base table |

- **So the plan confirms join strength reduction**, as PostgreSQL's plan walk does.  But it names the alias (`SCAN a`, `SEARCH y`), not the table; a self-join has two `authors.name` origins that cannot be told apart, and a flattened subquery shows the base table's name.  Mapping aliases to select-list columns means reading the SQL anyway.
- **The bytecode** marks an outer side with `NullRow <cursor>`, and result registers come from `Column <cursor>,<col>`.  But a result often passes through a sorter (`SorterInsert` and `SorterData` into an `OpenPseudo` cursor for `ORDER BY`), an automatic index, co-routines or subroutines (`BeginSubrtn` and `Gosub` in a `RIGHT JOIN`), which break the simple cursor-to-table link (verified).  A data-flow walker over registers is possible, but the format may change between releases (read in sqlite.org/opcode.html).
- **Recommendation** (inferred): a SQL-text proof reader for SQLite's `SELECT` and `RETURNING` shapes, about 3-5k lines, between SQL Server's proofs (5.4k, for a harder grammar) and something smaller.  SQLite's grammar is small and close to the standard, and the same reader also serves [parameter inference](#parameter-types) and expression typing, which is the main reason to prefer it over a bytecode walker.  A bytecode walker would be 2-4k lines plus fixtures for each SQLite version of a format that changes.  The plan's `LEFT-JOIN` and `RIGHT-JOIN` markers are a cheap cross-check of the reader's join analysis.

## Column origin

- **Available, and better than PostgreSQL's** (verified): `sqlite3_column_database_name` (`main`, `temp` or an attached name), `_table_name` and `_origin_name`.
- **It works for** plain columns, aliases, subqueries in `FROM`, CTEs, views (it reports the base table, never the view), `RETURNING` columns, and the first arm of a compound select.  Expressions have none (verified).
- **It needs `SQLITE_ENABLE_COLUMN_METADATA`**, which the e_sqlite3 bundle of SQLitePCLRaw 3.0.5 (SQLite 3.53.4) has: `sqlite3_compileoption_used("ENABLE_COLUMN_METADATA")` is 1 (verified).  Other builds (SQLCipher, `winsqlite3`, a system `libsqlite3`) may lack it, and the functions then return null (read in the C API docs).  The tool controls its native library, so this is a packaging rule, not a user's problem.
- **A view's column reports its base table**, so for the table match and `columnTypes` a model "matches" a base table even when the query reads a view (verified origin; consequence inferred).
- **The schema part of an origin is the database name**, `main`, so `main` is the engine's default schema in [`PropertyNames`](../../../src/SqlSource/Generation/Models/PropertyNames.cs) (inferred).

### Compile options of the bundled SQLite that matter

Verified on 3.53.4 from the e_sqlite3 bundle; the full list has 51 options.

| Option | Consequence |
|----|----|
| `ENABLE_COLUMN_METADATA` | Origins and `sqlite3_table_column_metadata` work |
| `DQS=0` | A double-quoted string literal is refused.  A query that uses `"x"` as a string prepares on a SQLite built with the default `DQS` but fails in the tool with "no such column" (inferred from the option) |
| `MAX_VARIABLE_NUMBER=32766` | The parameter limit ([generator side](#generator-side)) |
| `ENABLE_FTS3`, `ENABLE_FTS4`, `ENABLE_FTS5`, `ENABLE_RTREE`, `ENABLE_GEOPOLY`, `ENABLE_MATH_FUNCTIONS` | These modules and functions prepare; JSON is built in |
| `ENABLE_SESSION`, `ENABLE_PREUPDATE_HOOK`, `ENABLE_SNAPSHOT` | Present, unused by a describer |
| `MAX_ATTACHED=10`, `MAX_COLUMN=2000`, `MAX_COMPOUND_SELECT=500`, `MAX_EXPR_DEPTH=1000` | Limits a query can hit |
| `THREADSAFE=1`, `TEMP_STORE=1` | Defaults |

## Statements without rows and other shapes

- **No rows**: `sqlite3_column_count` is 0 and `readonly=0` for `INSERT`, `UPDATE` and `DELETE` without `RETURNING` (verified), so `ResultKind` is `None`.
- **`RETURNING` (3.35 and later)**: columns, declared types and origins come back as a `SELECT`'s do, for `INSERT`, `UPDATE` and an upsert (verified).  The whole DML runs at the first step (read in sqlite.org/lang_returning.html), so the rule that nothing is stepped matters doubly.
- **Multiple statements**: SQLite prepares only the first, and the describer refuses a tail that is not empty, as PostgreSQL's [SQLSRC230](../../../site/diagnostics.md#sqlsrc230) does.  Generated code, though, runs every statement of the text: `SqliteCommand` prepares all of them and the reader steps them all (read).  A file of several statements could later be allowed for `ResultKind=None` scripts by preparing each piece in turn, but a piece cannot be prepared against a schema that an earlier piece's DDL has not yet made (inferred).
- **No stored procedures.**  SQLite has none (read in the SQLite docs); an application's "procedures" are functions it registers with `SqliteConnection.CreateFunction` (read in `SqliteConnection`).
- **A query or view that calls an application function cannot be prepared by the tool**: "no such function: my_fn" (verified).  Registering a stub of the same name makes it prepare, and its column has no declared type (verified).  So a setting that lists the application functions to stub (name, arity, optional result type) is needed, or such queries cannot be described (inferred).  The same holds for loadable extensions (SpatiaLite, sqlean, sqlite-vec) (inferred).

## Connection, errors and secrets

### The connection

- **"The database" is a file.**  The connection string (read in `SqliteConnectionStringBuilder`) has `Data Source` (a path, `:memory:` or a `file:` URI, with the `|DataDirectory|` macro), `Mode` (`ReadWriteCreate`, the default, `ReadWrite`, `ReadOnly` or `Memory`), `Cache`, `Password`, `Foreign Keys`, `Recursive Triggers`, `Default Timeout`, `Pooling` and `Vfs`.
- **How a project supplies the schema is a decision** (inferred):
  1. **A database file the user keeps**, a development database or one their migrations produced, opened with `Mode=ReadOnly`.  It is simple and matches how SqlSource works with servers, but the file is often ignored by git and may not exist on CI, where `describe --check` needs it.
  2. **Schema scripts the tool applies to a private `:memory:` database**, such as a setting that names `schema.sql` or a folder of migrations in order.  It is reproducible on CI with no file, and it is how the test fixtures work.  But the tool then executes DDL from files, which collides with the letter of the rule that nothing a `.sql` file holds can make the describer run a statement.  The owner decides whether a schema script is a different kind of input, run only against a throwaway in-memory database under an authorizer that denies `ATTACH`.  Whether `VACUUM INTO` needs a separate guard there was not verified.  Migrations written in C# (EF Core, FluentMigrator) cannot be run by the tool; users would export them with `sqlite3 app.db .schema`.

  Supporting both is cheap.

### Secrets

- **`Password` is the only secret** for `SecretsOf` ([`IQueryDescriber`](../../../src/SqlSource.Tool/Describing/Describers/IQueryDescriber.cs)), and with the e_sqlite3 bundle it never works.  Opening with a password throws `InvalidOperationException`: "You specified a password in the connection string, but the native SQLite library 'e_sqlite3' doesn't support encryption" (verified), a fixed text without the value.
- **`RewriteOf` is `SqliteConnectionStringBuilder.ConnectionString`**, which re-serializes with canonical keywords and keeps the password (verified: `Data Source=<path>;Mode=ReadOnly;Password=hunter2`).
- **The path is not a secret**, but it can name the user's home folder; bundles already rename and redact the connection.

### Errors

All verified, on 3.53.4:

| Text | rc | Extended | `sqlite3_error_offset` | Message |
|----|----|----|----|----|
| `SELEC 1` | 1 | 1 | 0 | `near "SELEC": syntax error` |
| `SELECT * FROM nope` | 1 | 1 | -1 | `no such table: nope` |
| `SELECT nope FROM authors` | 1 | 1 | 7 | `no such column: nope` |
| `SELECT nofn(1)` | 1 | 1 | 7 | `no such function: nofn` |
| `SELECT id FROM authors, books` | 1 | 1 | 7 | `ambiguous column name: id` |
| Open of a missing file with `Mode=ReadOnly` | 14 | 14 | | `unable to open database file`, without the path |

- **Every prepare error is `SQLITE_ERROR` (1) with extended code 1.**  `SqliteException.SqliteErrorCode` and `SqliteExtendedErrorCode` carry only that, and `SqliteException.Message` is `SQLite Error 1: 'no such table: nope'.`  Only the message tells the errors apart.
- **SQLite's messages are not localized, but they can change between releases.**  The repository does not key on a message's text, so the describer maps every prepare error to a generic "the database refused the query" and passes the message through as `ServerLines`, as PostgreSQL does with the server's message (inferred).  The alternative is to accept keying on messages for SQLite alone.
- **`sqlite3_error_offset` (3.38 and later) gives a byte offset** into the text, or -1 for an unknown table.  SQLitePCLRaw does not wrap it; P/Invoke works (verified).

### Logging, capture and the floor check

- **`Microsoft.Data.Sqlite` writes no `EventSource` or `ILogger` events of its own** (inferred from the source files read; none found).  The describer uses the raw API, so there is nothing to allowlist.  `sqlite3_trace_v2` exists if needed.
- **Capture and replay are easy**: every answer is strings, integers and booleans.
- **`ServerInfo.Version` would be the tool's bundled SQLite** (`sqlite_version()` and `sqlite_source_id()`), not the user's runtime, and it changes with each tool update.  It is provenance, which `--check` does not compare (inferred).
- **`ServerInfo.Settings` should record what changes answers**: the compile options that matter (`DQS`, `ENABLE_COLUMN_METADATA`), `foreign_keys`, `trusted_schema` and the stubbed functions (inferred).  There is no server state beyond the file.
- **The floor check, [SQLSRC235](../../../site/diagnostics.md#sqlsrc235), has no server to check.**  The describer's SQLite is fixed by the tool's package.  A floor could only be a runtime version the user declares, which the describer checks syntax against, for example refusing `RIGHT JOIN` for a 3.38 target.  It is a design question (inferred).

## Generator side

What SQLite adds to each step of [adding a database engine](../../architecture/generator.md#adding-a-database-engine).  SqlSource already has the `sqlite` dialect for parsing ([dialects](../../../site/reference/dialects.md)), so step 2 starts from rules that exist.

- **Types**: `Microsoft.Data.Sqlite.SqliteConnection`, `SqliteCommand`, `SqliteParameter` (with `SqliteType`: `Integer`, `Real`, `Text`, `Blob`) and `SqliteDataReader` (read).  `DriverEngineOf` in [`ConnectionResolver.Resolving.cs`](../../../src/SqlSource/Generation/Repositories/ConnectionResolver.Resolving.cs) keys on the namespace `Microsoft.Data.Sqlite.`, and `ConnectionTypeText` in [`DatabaseEngineExtensions`](../../../src/SqlSource/Generation/Methods/DatabaseEngineExtensions.cs) is `global::Microsoft.Data.Sqlite.SqliteConnection` (inferred).
- **One driver first** (inferred).  `System.Data.SQLite` (`System.Data.SQLite.SQLiteConnection`) is a second driver with other conventions, such as how it stores `DateTime` and `Guid`.
- **Binding by value is enough to start** (inferred).  SQLite has no typed parameters, and `SqliteValueBinder` picks the storage class from the CLR type (read).  A `SqliteParameterBinder` is needed only where a convention differs from the driver's default: a `Guid` as BLOB (`SqliteType = Blob`), a date as a REAL Julian day (`SqliteType = Real`), and `decimal`, which is bound as TEXT by default.  A column with NUMERIC affinity converts that text back to a number on write, so exactness is lost there, and in an expression without column affinity it stays text.
- **`GetFieldValue<T>` supports** `bool`, `byte`, `char`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `decimal`, `double`, `float`, `Guid`, `int`, `long`, `sbyte`, `short`, `TimeSpan`, `uint`, `ulong`, `ushort`, `string`, `byte[]`, `Stream` and `TextReader` (read in `SqliteValueReader.GetFieldValue`).
- **`DbBatch` is not supported.**  `CanCreateBatch` is `False` and `CreateBatch()` throws `NotSupportedException` (verified); the `release/10.0` and `main` source trees have no `SqliteBatch` (read).  [`BatchWriter`](../../../src/SqlSource/Generation/Emitting/QueryMethods/CollectionMethods/BatchWriter.cs) emits `CreateBatch()` for a collection method, so SQLite needs a fallback or must refuse collection methods.  The fallbacks are one command per item in a transaction, which is fast in-process, or one command text of several statements (inferred).  The fallback is new code in the method writer, not a capability flag.
- **Hazards for [`ExecutionCapabilityRules`](../../../src/SqlSource/Generation/Emitting/QueryMethods/ExecutionCapabilityRules.cs)** (read in source; effect inferred):
  - Disposing a reader runs the remaining statements of the text.
  - An error in a later statement surfaces at `NextResult` or `Dispose`.
  - **`ExecuteReader` throws `InvalidOperationException` when the connection has an open transaction and the command's `Transaction` is not that transaction** (`Resources.TransactionRequired`, read in `SqliteCommand.ExecuteReader`).  A generated method called without its `DbTransaction` argument inside a user's transaction therefore fails.
  - `SQLITE_BUSY` is retried with `Thread.Sleep(150)` up to `CommandTimeout`.
  - **The `*Async` methods complete synchronously** (read in learn.microsoft.com, "Async limitations").  The sync/async nightly run still applies.
- **The parameter limit** is `SQLITE_MAX_VARIABLE_NUMBER`, 32766 in this bundle (verified with `sqlite3_limit`).  It was 999 before SQLite 3.32, and a user's native library may differ.  [`ListWriter.LimitOf`](../../../src/SqlSource/Generation/Emitting/QueryMethods/Lists/ListWriter.cs) would use 32766 (inferred).  Identifiers have no length limit.
- **The driver probe.**  The generator cannot see the user's SQLite version, which comes from a native package and not a reference it probes.  A probe like [`NpgsqlProbe`](../../../src/SqlSource/Generation/Types/Drivers/NpgsqlProbe.cs) would read `Microsoft.Data.Sqlite`'s version, and at most its SQLitePCLRaw bundle reference (inferred).
- **Version floors.**  `Microsoft.Data.Sqlite` 6.0 added `DateOnly` and `TimeOnly` (not verified; check before relying on it).  SQLite's features matter more than the provider's: `RETURNING` 3.35, `STRICT` 3.37, `->`, `->>` and `unixepoch` 3.38, `RIGHT` and `FULL JOIN` 3.39 (read in the SQLite documentation and release history).  A query the tool describes with 3.53.4 can fail on an older SQLite in the user's application.
- **Libraries.**  NodaTime has no `Microsoft.Data.Sqlite` plugin; EF Core has a community one, `EntityFrameworkCore.Sqlite.NodaTime`.  NetTopologySuite works only through SpatiaLite, an extension (EF Core's `UseNetTopologySuite`).  A first version offers neither (inferred).  JSON uses the existing opt-in on TEXT.

## Difficulty and risks

### Size

Inferred.  The scope of comparison is SQL Server's describer, `src/SqlSource.Tool/Describing/SqlServer/`: 9,696 source lines, of which 5,437 are its proofs and 4,259 the rest, with its renaming (1,823 lines) and all generator work left out.

The describer:

| Part | Estimate | Why |
|----|----|----|
| Session, calls, records, live layer, errors, connection, authorizer, tail check | 2.5-3.5k | Much simpler than either describer: in-process, no protocol quirks, one prepare plus catalog pragmas.  Error mapping is by message |
| Catalog nullability, rowid and `STRICT` rules, table match, the gate with view expansion and aggregate levels | 1.3-2k | The aggregate rule needs the select levels, a generated list of aggregates by arity, and the `OVER` and `FILTER` exceptions |
| A SQL reader for SQLite's `SELECT`, `RETURNING` and DML shapes, shared by three jobs | 3-5k | (a) nullability proofs; (b) parameter types from operands; (c) expression column types from a table of function result types (`count`, `length`, `instr`, `unixepoch` give integer; `total`, `avg` real; `upper`, `substr`, `date`, `json_*` text; `CAST(x AS T)` gives `T`; arithmetic numeric).  Neither existing describer has (b) or (c) |

| Version | Parts | Describer lines |
|----|----|----|
| Parity | All three | 6.8-10.5k |
| First version: declarations required, catalog plus gate, no SQL reader | The first two | 3.8-5.5k |

Outside the describer, the same for both versions:

| Part | Estimate | Why |
|----|----|----|
| Bundle renaming | about 1.5k, plus the generated vocabulary | As the others |
| Generator: type map by declared-type conventions, binder for the `Guid`, date and `decimal` conventions, collection-method fallback without `DbBatch`, capabilities | 1.5-2.5k | The `DbBatch` fallback is new code in the method writer |

With renaming and the generator, parity is about 9.8-14.5k lines and the first version about 6.8-9.5k.  Tests and fixtures are not counted: they are cheaper to run (no containers) but as many to write.

### The hardest problems

1. **Typing without the engine's help** (parameters and expression columns), and a type map built on naming conventions that the data need not obey.
2. **Nullability**: a proof layer is required for usable precision, and origin metadata is actively misleading through outer joins, compound selects, scalar subqueries, views, and the bare columns of an aggregate query without `GROUP BY`.
3. **Safety below ADO.NET**: prepare-time `PRAGMA`s, the authorizer, the tail check, a read-only or in-memory open, and never letting `Microsoft.Data.Sqlite` see user SQL in the tool.
4. **Two SQLites**: the tool describes with its bundled version, and the application runs on another.
5. **Application functions and extensions** that the tool's connection lacks.
6. **Collection methods without `DbBatch`.**

## Decisions to make first

1. **The schema source.**  A file the user keeps, schema scripts the tool applies to `:memory:`, or both; and with scripts, whether the tool may run DDL from files under the rule that nothing a `.sql` file holds makes the describer run a statement.
2. **The policy for untyped parameters and expression columns.**  Infer by reading the SQL, require `-- param:` and `-- column:`, or fall back to `object`.  It changes the user experience, and leaving out the SQL reader (3-5k lines) roughly halves the describer of a first version.
3. **The type conventions**, which must match how `Microsoft.Data.Sqlite` reads and writes: dates as ISO TEXT, Unix INTEGER or Julian REAL; `Guid` as TEXT or BLOB; `decimal` as TEXT or REAL; booleans as 0 and 1.
4. **Collection methods without `DbBatch`**: a fallback, or a refusal.
5. **Error mapping**: a generic error with SQLite's message passed through, or keying on SQLite's untranslated English messages, since every prepare error is code 1.
6. **One driver (`Microsoft.Data.Sqlite`) or two.**
7. **A SQLite runtime floor** that the describer checks queries against, if any, given that [SQLSRC235](../../../site/diagnostics.md#sqlsrc235) has no server to ask.
8. **A setting for application functions** to stub, since queries that call them cannot otherwise be prepared.  It must say which of them are aggregates (registered with `CreateAggregate`), since the gate's aggregate rule cannot otherwise see them.
9. **The wording of root `AGENTS.md` rule 5** for an engine pinned by library version rather than by image.

## Sources

SQLite C API:

- https://sqlite.org/c3ref/column_decltype.html
- https://sqlite.org/c3ref/column_database_name.html
- https://sqlite.org/c3ref/table_column_metadata.html
- https://sqlite.org/c3ref/set_authorizer.html
- https://sqlite.org/c3ref/prepare.html
- https://sqlite.org/c3ref/stmt_explain.html
- https://sqlite.org/c3ref/errcode.html (`sqlite3_error_offset`)
- https://sqlite.org/c3ref/stmt_readonly.html
- https://sqlite.org/c3ref/keyword_check.html

SQLite types, tables, statements and bytecode:

- https://sqlite.org/datatype3.html
- https://sqlite.org/stricttables.html
- https://sqlite.org/lang_createtable.html#rowid
- https://sqlite.org/withoutrowid.html
- https://sqlite.org/gencol.html
- https://sqlite.org/lang_returning.html
- https://sqlite.org/opcode.html
- https://sqlite.org/eqp.html
- https://sqlite.org/pragma.html
- https://sqlite.org/uri.html (`immutable`)
- https://sqlite.org/json1.html
- https://sqlite.org/lang_select.html (section 2.5, bare columns in an aggregate query)
- https://sqlite.org/changes.html (release history)

Microsoft.Data.Sqlite:

- Source, branch `release/10.0`: https://github.com/dotnet/efcore/tree/release/10.0/src/Microsoft.Data.Sqlite.Core (`SqliteCommand.cs`, `SqliteDataReader.cs`, `SqliteDataRecord.cs`, `SqliteValueReader.cs`, `SqliteValueBinder.cs`, `SqliteParameter.cs`, `SqliteConnectionInternal.cs`, `SqliteConnectionStringBuilder.cs`, `SqliteException.cs`)
- https://learn.microsoft.com/dotnet/standard/data/sqlite/types
- https://learn.microsoft.com/dotnet/standard/data/sqlite/async
- https://learn.microsoft.com/dotnet/standard/data/sqlite/batching
- https://learn.microsoft.com/dotnet/standard/data/sqlite/connection-strings

Packages:

- https://github.com/ericsink/SQLitePCL.raw
- https://www.nuget.org/packages/SQLite
- https://www.nuget.org/packages/SQLitePCLRaw.bundle_e_sqlite3
- https://www.nuget.org/packages/Microsoft.Data.Sqlite
- https://www.nuget.org/packages/System.Data.SQLite
- Advisory: https://github.com/advisories/GHSA-2m69-gcr7-jv3q
- Versions and dependencies: `https://api.nuget.org/v3-flatcontainer/<id>/index.json` and the `.nuspec` of each version cited

Measured locally on 2026-11-29 (macOS arm64, .NET 10 SDK): the SQLite version each package loads, the native package sizes, and every result marked verified.

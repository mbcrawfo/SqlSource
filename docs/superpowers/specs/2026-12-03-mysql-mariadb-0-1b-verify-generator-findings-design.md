# 0-1b - Verify the research: what generated code rests on

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 0.  **Needs:** 0-1a.  **Closes:** no audit id; it measures what G18 asks.

## Goal

Phase 3 makes the generator emit code that runs on `MySqlConnector` against MySQL and MariaDB.  The research measured the driver's behaviour on one version of it, kept no output of its batch check, and left several things unmeasured that generated code depends on.

When this unit is done, the lowest `MySqlConnector` the generator supports is proposed, and each behaviour of the driver that phase 3 builds on is measured on the pinned images and written into the findings.  Like 0-1a it changes no code of the product.

## Today

- **Generated code today** reads with `GetFieldValue<T>`, binds through a `ParameterBinder` per engine, runs collection methods as a `DbBatch` without checking `CanCreateBatch` (`BatchWriter`), expands list parameters to numbered parameters and writes, for an empty list, `(SELECT @p_0 WHERE 1 = 0)` (`ListSqlWriter`), and sets a transaction's isolation level as `ExecutionCapabilityRules` says for the engine.  Each engine has a lowest supported driver with a database-test project of its own: `Postgres.Npgsql8` and `SqlServer.SqlClient61`.
- **The research's claims** about the driver: `DbBatch` and `DateOnly` since 2.0, `MySqlDecimal` since 2.1, `VECTOR` as `ReadOnlyMemory<float>` since 2.5; 3.0 dropped its `net6.0` and `net7.0` targets; an unprepared batch stops at the first error with `BatchCommand` null; a prepared batch goes on after a failure; values are interpolated client-side for an unprepared command.
- **0-1a** has chosen the image pins and the tool's `MySqlConnector`, and written `probes/schema.md`, whose `customers` table has a column of every type.  0-1c measures what the describer reads; this unit measures what generated code does, and neither needs the other.

## Design

### The driver's floor

The floor is **the oldest `MySqlConnector` release on which generated code for the whole type map compiles and reads correctly on `net8.0`**.  To propose it:

1. List the 2.x and 3.x releases from nuget.org with their target frameworks.
2. From the driver's version history, find the release that added each API the type map needs: `DbBatch`, **`CreateParameter()` on a `DbBatchCommand`** (measured by the review of 2026-12-04: it throws `NotSupportedException` on 2.0.0, 2.1.0 and 2.2.0 and works from 2.3.0, and generated batch items call it), `DateOnly` and `TimeOnly`, `MySqlDecimal`, `VECTOR`.  The candidate is the newest of those releases.  The probes bind through `CreateParameter()` on a command and on a batch command, as generated code does, never through `new MySqlParameter`.
3. Run the read table below on the candidate and on the tool's pinned 3.x.  If a row reads differently between them, either the floor moves up past the difference, or the row becomes a column of the driver probe (as Npgsql's version is for PostgreSQL).  Prefer moving the floor: a probe column is code and tests for the life of the project.
4. Record what a project on the release just below the floor gets: a compile error in generated code, or a run-time failure.  3-5 turns that into a diagnostic.

The proposal is the floor's version, the reason for each release ruled out, and the list of probe columns, which may be empty.  **This unit merges when its measurements are written, with the floor marked proposed.**  The owner's acceptance of the floor is a gate of 3-5, the first unit that reads it, and of 5-9, whose projects it names; nothing in phases 1 or 2 depends on it, and waiting here would hold 1-2 and through it the whole describer line.

### What is measured

On the four default and floor images (the in-between MariaDB images only for a row that differs between MariaDB's floor and default), with the candidate floor and the pinned 3.x:

| Item | What is run | What is recorded |
|----|----|----|
| Reads | For each column of `customers`: `GetFieldType`, `GetFieldValue<T>` for the C# type the outline's map gives and for each alternative the research names (`DateOnly` and `DateTime` for `DATE`; `TimeSpan` and `TimeOnly` for `TIME`; `DateTime` and `DateTimeOffset` for `TIMESTAMP`; `int` and `short` for `YEAR`; `ulong` and `bool` for `BIT(1)`), with a value and with `NULL` | The type and value read, or the exception.  `YEAR` on MariaDB, which the research could not read, from a table column |
| Booleans and GUIDs | `TINYINT(1)` with `GetFieldValue<bool>` and `<sbyte>`; `CHAR(36)` with `<string>` and `<Guid>`; `BINARY(16)` with `<byte[]>` and `<Guid>`; MariaDB's `UUID` with `<Guid>` and `<string>` | Each under the default connection string, `TreatTinyAsBoolean=false`, and each `GuidFormat`.  The outline's calls (`bool`; `Guid` for `CHAR(36)`, decision 11; `Guid` for `UUID`) hold if those reads work under every setting |
| What the review already measured about these reads | On drivers 2.0.0 to 3.0.0, both engines: `GetFieldValue<string>`, `GetString`, `GetChars`, `GetStream` and `GetTextReader` on a `CHAR(36)` column throw `InvalidCastException` under the default connection string, and `<Guid>` reads under every `GuidFormat`; a `CHAR(36)` holding text that is no GUID throws `FormatException` from every reader; MariaDB's `UUID()` expression arrives as `CHAR(36)` and behaves the same; `BINARY(16)` as `byte[]` throws under `GuidFormat=Binary16` and `OldGuids=true`; a wide `DECIMAL` read as `<string>` throws, and only `MySqlDecimal` reads it | Each again on the pins.  They overturned the designer's first calls that `CHAR(36)` is `string` and that a wide `DECIMAL` may be overridden to `string`; the outline now gives `Guid` (decision 11) and an override to `MySqlDecimal` alone ("Limits the manual states") |
| Wide decimals | A `DECIMAL(65,30)` column holding a value of 40 digits: `GetFieldValue<decimal>`, `<MySqlDecimal>`, `<string>` | Which throw and what; that `MySqlDecimal` keeps every digit, and that `<string>` throws |
| Zero dates | MariaDB: a `DATE` of `0000-00-00` read as `DateOnly` and `DateTime`, default string and with `ConvertZeroDateTime` and `AllowZeroDateTime` | The exception or value |
| Binding | For each C# type of the map, a parameter bound by value alone (from `CreateParameter()`, on a command and on a batch command, with `ParameterName` and `Value` set and nothing else) into `INSERT` then read back; then with `MySqlDbType` set, for `Guid` (to `CHAR(36)`, `BINARY(16)`, `UUID`), `DateOnly`, `TimeOnly`, `TimeSpan`, JSON text, `bool` to `BIT(1)`, `ulong`, `decimal` | Which types round-trip by value alone, and which need the type set and to what.  This is the input of 3-2 |
| Neutral emitted text (G18) | `SELECT 1 WHERE 1 IN (SELECT @p_0 WHERE 1 = 0)`; the null test the list methods emit; a statement with 2, 1,000 and 65,535 parameters, and 65,536 | Valid or the error, per engine; whether `FROM DUAL` is needed; what the parameter limit's failure looks like.  The review ran 300,000 unprepared parameters with no error, so 65,535 is not this driver's limit for generated code, and found that an empty list inside a `GROUP BY` expression fails on MySQL alone (1055) |
| **A column computed from a parameter** | For each of `SELECT id * @p`, `total * @p`, `@p + 1`, `GREATEST(id, @p)`, `CONCAT(name, @p)`, `COALESCE(@p, id)`, `@p AS x`, `CASE WHEN @p THEN ... END`: the column's type at prepare with `?`; its type when run unprepared with the driver's literal for an `int`, a `long`, a `decimal` with and without a fraction, a `double`, a `string`, a `bool`, a `DateTime` and a null; its type when run prepared; and what `GetFieldValue<T>` then does for the C# type the prepare's answer would give | The table of all three, per engine.  The adversarial review of 2026-12-04 measured that the prepare's type and the run's differ (MariaDB: `DOUBLE` against `LONGLONG` or `NEWDECIMAL`; MySQL: `LONGLONG` against `NEWDECIMAL`).  2-5 decides how such a column is described from this table; nothing may be built on it before |
| The literal the driver writes | For each C# type of the map, the text `MySqlConnector` puts in the SQL for an unprepared parameter | The literal's form, since the server types an expression from it |
| `TIMESTAMP` and time zones | A UTC `DateTime` written to a `TIMESTAMP` column and read back, under a session `time_zone` of UTC, `+05:00` and a zone with daylight saving, at an instant inside its gap | What is stored (`UNIX_TIMESTAMP`) and read.  The review measured that the driver writes a bare clock literal, so under `+05:00` the stored instant is five hours off and inside a gap the write fails with error 1292.  3-6's `Instant` rests on this |
| `TIME` beyond a day | A negative `TIME` and one past 24 hours read as `TimeSpan` and as `TimeOnly` | The value or the exception, for 3-6's `LocalTime` |
| Reading a C# enum | An `ENUM` column and an integer column read as a C# enum, by `GetFieldValue<TEnum>` and through a converter from `string` and from `int` | What works, for the recipe of 3-8 |
| User variables at run time | A query that assigns and reads `@v` (a file with a `-- variable:` marker), under the default connection string and `AllowUserVariables=true` | That the default refuses it, so such a file needs the option at run time |
| Rows affected | `ExecuteNonQuery` of an `UPDATE` that matches a row and changes nothing, and of `INSERT ... ON DUPLICATE KEY UPDATE`, under the default connection string and `UseAffectedRows=true` | The count returned, since the manual says what a row count means |
| Cancellation and timeouts | A query cancelled by its token, and one that passes `CommandTimeout` | The exception types and numbers, per engine |
| A column with no alias | `SELECT 1`, `SELECT id + 1`, `SELECT COUNT(*)` | The name the reader reports (the expression's text is expected), for the decision of 3-8 on unnamed columns |
| Names | A column alias, a parameter name and a table alias of 64 and of 65 characters, on each engine | The error at 65, so that the 64-character limit that `ListNames` and 1-1b use is measured and not read |
| `DbBatch` | A batch of `INSERT 1`, `INSERT NULL` into a `NOT NULL` column, `INSERT 3`, failing at the first, a middle and the last item; the same with `SELECT` items and, on MariaDB, `INSERT ... RETURNING`; unprepared and prepared; with a transaction and without; sync and async | `CanCreateBatch`; the exception's type, number and `BatchCommand`; each item's `RecordsAffected`; the rows that exist after; through `ExecuteReader`, the number of results and `NextResult` calls.  **Whether the failed item can be found at all for statements that return no rows**: the review measured that three `INSERT`s merge into one result (`FieldCount` 0, `RecordsAffected` 3, one `NextResult`) with every item's `RecordsAffected` 0, so counting results finds it only for `SELECT` and `RETURNING` items.  3-4 cannot be designed until the owner rules on this (outline, "Open decisions") |
| A batch that runs prepared unasked | A command prepared on a session, then a batch of the same text on it that never calls `Prepare()` | Whether the batch runs prepared and goes on after a failure (measured by the review on 2.3.0 to 3.0.0: it does).  A collection method shares its text with its query method, so this decides whether any query method may ever be prepared |
| Batch size | A batch, and a single command with a long list, whose text passes `max_allowed_packet` (16 MB by default on MariaDB) | The exception's type and the connection's state.  The review saw `IOException` or `SocketException` "Broken pipe", sometimes error 1153, never reliably a `DbException`, with the connection left broken and nothing inserted |
| Isolation | `BeginTransaction()` with no level and with each `IsolationLevel` of .NET, on each engine, on a server whose default level is not REPEATABLE READ | Accepted or the exception; the level the transaction runs at (`@@transaction_isolation` on MySQL; `@@tx_isolation` on MariaDB 10.11, since MySQL has no `tx_isolation`).  The review measured that no level means REPEATABLE READ whatever the server's default, that `Snapshot` is accepted and `Chaos` throws |
| The session after a transaction | `BeginTransaction(level)`, commit, then read the session's level **on the same open connection**; and after close and a pooled reopen, with the default `ConnectionReset` and with it off | The review measured that the session stays at the transaction's level on the same connection, and is reset only by a pooled reopen under the default `ConnectionReset`.  A method given a caller's open connection therefore leaves it changed; the pooled case alone would hide that |
| After an error | A failed command inside a transaction, then another command, then commit | Whether the transaction is still usable, per engine |
| Spatial | `POINT`, `LINESTRING`, `POLYGON` and `GEOMETRY` columns with SRID 4326 and 0: `GetFieldValue<byte[]>`; the first four bytes; the rest through NetTopologySuite's `WKBReader`; and the reverse, a geometry written as SRID plus WKB and bound as `byte[]` | The bytes' layout and byte order on each engine, that a round trip keeps the geometry and its SRID, and what `ST_GeomFromWKB` needs if a bound `byte[]` is not accepted as a geometry directly |
| Spatial axis order and edge cases | For SRID 4326 on each engine: a point written as longitude, latitude through NetTopologySuite and read back with `ST_AsText` and `ST_X`; an NTS `POINT EMPTY`; big-endian WKB | The review measured that MySQL's raw bytes give NetTopologySuite X as longitude, the reverse of `ST_AsText` and `ST_X`, while MariaDB stores as given; that `POINT EMPTY` is stored as `POINT(0 0)` on MariaDB with no error; and that big-endian WKB is refused (1416) |
| JSON | A `JSON` column on each engine: `GetFieldValue<string>`; `GetFieldType`; binding a `string` with and without `MySqlDbType.JSON` | The types, and that MariaDB's `LONGTEXT` with its check constraint accepts the bound text |
| `VECTOR` | MySQL 9.7: `GetFieldValue<ReadOnlyMemory<float>>`; MariaDB 12.3: `<byte[]>` | Reads, on the floor driver and the newest |
| `MySql.Data` | Nothing is run | The research's finding stands that it is refused; 3-5 needs only its namespace, `MySql.Data.MySqlClient` |

### Where it is written

Into `docs/superpowers/specs/2026-12-03-mysql-mariadb/verified-findings.md`, as part 3, "Generated code", with one section per row above in 0-1a's form: the SQL or code, the condensed output per server and driver version in a `text` block, and a line starting **Held**, **Held with a difference**, **Did not hold** or **New** (for what the research did not measure).  It ends with:

- **The floor**, as proposed and as accepted.
- **A column computed from a parameter**: the table, and which ways of describing such a column the measurements leave open.  This unit recommends none; 2-5's spec does.
- **Decisions the findings confirm or overturn**, against the outline's decision 11, "My calls" and "Limits the manual states": `DECIMAL` as `decimal` with an override to `MySqlDecimal`; `TINYINT(1)` as `bool`; `CHAR(36)` as `Guid`; `TIME` as `TimeSpan`; the list limit of 65,535; whether the session's isolation level is restored.
- **What changes**: each finding that did not hold, with the unit of phase 3 it changes.  The pull request edits those briefs and the outline.

A finding that overturns one of the outline's calls is brought to the owner with the alternatives; the unit does not pick a new default itself.

### The probe program

A throwaway .NET console program that references `MySqlConnector` twice over (two small projects, one per driver version, sharing a source file), and NetTopologySuite.  It is not committed.  Any statement worth keeping for a later test is added to the files under `probes/`.

## Tests

None is added.  `./pre-commit-validation.sh` runs on the documents.

## Documents

- `verified-findings.md`: part 3.
- `probes/schema.md`: any column this unit had to add, such as the spatial columns with a SRID.
- The outline: this row `done`; "My calls" and "Limits the manual states" where a finding changes one, after the owner's word.
- `phase-3-generator.md`: each brief a finding changes.

## Out of scope

- Everything the describer depends on.  That is 0-1a and 0-1c.
- The generator's diagnostics for an old driver, and the driver probe itself.  Those are 3-5 and 1-2.
- The list limit and the name limit as 1-1b first writes them, from the research: 1-1b does not wait for this unit, and 3-2 corrects either if the findings differ.
- NodaTime: its converters are the generator's own and read through the types measured here.

## Left to the plan

- The program's structure.
- The order of the measurements; the floor comes first, since the rest runs on it.

## Risks and checks first

- **The floor may not be a 2.x release.**  If a row of the type map reads wrongly on every 2.x, the floor is a 3.x and a project on `net8.0` is unaffected; say so plainly.
- **Server-side prepare is not what generated code uses.**  Generated commands are unprepared, so values are interpolated by the driver; a binding result measured with `Prepare()` would mislead.  Measure unprepared, and note where prepared differs.
- **A batch's behaviour is the hardest to observe.**  Record raw output, not a summary: the research's summary of this check could not be verified afterwards.
- **The review's probes can be reused.**  The adversarial review of 2026-12-04 left a console program for the newest and the older drivers, with raw outputs, outside the repository; they may be gone.  Every result of it quoted above is measured again here on the pins.
- **The floor is proposed here and accepted before 3-5.**  This unit does not wait for the owner.

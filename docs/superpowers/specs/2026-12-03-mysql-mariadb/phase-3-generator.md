# Phase 3 - the generator

Part of the [MySQL and MariaDB epic](../2026-12-03-mysql-mariadb-epic-design.md).  Read the outline first.  Ids such as G14 are rows of the [audit](audit.md); "the findings" is `verified-findings.md`.

This phase fills every arm that 1-1b stubbed in `src/SqlSource/`, so that each feature the generator has for PostgreSQL and SQL Server works for MySQL and MariaDB.  The two engines share every implementation; a row that differs takes the engine.

**Rules of every sub-phase here.**

- A sub-phase removes the rows of the outline's "Stubbed arms" ledger that it fills, and adds golden cases for what it delivers to both engines' corpora.
- A diagnostic added for the family goes into `DarkEngines` (1-1a) and gets its section of `site/diagnostics.md` in phase 6.  Its help text names `MySqlConnector`, never one engine, unless it is one engine's.
- Each sub-phase updates `docs/architecture/generator.md` where it makes it wrong.
- Generated code is checked against a real server in the end-to-end `app` of 1-6: a sub-phase adds the query that exercises what it delivers, on both engines, and phase 5 builds the full suites.
- **What the second review of 2026-12-04 measured** on MySQL 8.4 and 9.7 and MariaDB 10.11 and 12.3, with `MySqlConnector` 2.0.0 to 3.0.0, is quoted below as "measured by the review".  0-1b measured each again on the pins (part 3 of the findings); where they differ, the findings win.

## 3-1a The type map

**Goal.**  Every type of 2-2 has a C# type.

- `MySqlTypeMap` gains every row of the research's column-type table, with the engine's rows for `UUID`, `INET4`, `INET6` (MariaDB) and `VECTOR` (both, differently).  The driver probe gains no column if the owner accepts the floor the findings propose, 2.5.0: on it every row of the map reads as on 3.0.0 under the default connection string (the findings' "The floor").  A floor below 2.5.0 would need a column for `VECTOR`.
- Defaults: `DATE` is `DateOnly`, `TIME` is `TimeSpan` (its range passes `TimeOnly`'s), `DATETIME` and `TIMESTAMP` are `DateTime`, `YEAR` is `int`, `BIT(n)` is `ulong`, `JSON` is `string`, spatial types are `byte[]`, `ENUM` and `SET` are `string`.
- **A `CHAR(36)` column is `Guid`** (the owner's decision of 2026-12-04; 1-2 already gives it in the slice).  Measured by the review: under the default connection string every string read of such a column throws `InvalidCastException`, and `Guid` reads under every `GuidFormat`; a `CHAR(36)` holding text that is no GUID throws from every reader.  A user with such text sets `GuidFormat=None` and overrides the column to `string`, and this unit tests that pairing.  MariaDB's `UUID` is `Guid` too: it reads as `Guid` under every setting, but the findings' "Binding" measured that a `Guid` bound into it under `GuidFormat=TimeSwapBinary16`, `LittleEndianBinary16` or `OldGuids=true` is stored as a different UUID with no error; 3-2 decides how it binds.
- `TypeDiagnostics` arms and their help text.

**Done when.**  Unit tests cover every row; golden cases read one column of each type; the end-to-end `app` reads the all-types table of 2-2 on both engines, comparing each value with what `GetFieldValue<T>` of the map's type reads, since `GetFieldType` gives `DateTime` for `DATE` (the findings).

**Needs.**  2-2, 0-1b.

## 3-1b The type keys

**Goal.**  A user can override any type of the family by its name, in a marker, in `typeOverrides` and in `columnTypes`.

- **Type keys** (G20).  A key of the family is the type's name as `COLUMN_TYPE` spells it without its length, lower case, with `unsigned` as a second word: `int`, `int unsigned`, `varchar`, `decimal`.  `TypeKeys`, `TypeKeyNames`, `TypeOverrideGrammar` and `TypeKeyText` read it for these engines, and the settings schema allows it.
- **Column keys.**  A `columnTypes` key of the family is `table.column` for a table of the current database, whose origin has no schema (2-1), and `database.table.column` for a table of another; a part may be quoted with backticks.  `ColumnTypeKey` reads both.
- A settings file's key is still an error only when no engine reads it.  The pull request lists every key that the new engines make valid or change the meaning of, among them the keys two engines now both read.
- The marker's rules for a `mysql` or `mariadb` file change only with the switch on (1-1a).
- **Gated (the owner's decision of 2026-12-04).**  `TypeKeys.TryNormalizeEach` reads a settings file's keys for every engine in every build, and `ColumnTypeKey`'s grammar is not per engine.  Filling the family's arm would make a key only the family reads (`mediumint`, a backtick-quoted part) stop being an error for a PostgreSQL-only project with the switch off.  So the settings read takes the switch and reads the family's keys only when it is on; a test holds that such a key is still an error with it off.

**Done when.**  Unit tests cover every type name, both column-key forms, quoting, and a settings file that all four engines read.

**Needs.**  3-1a.

## 3-2 The parameter binder and list parameters

**Goal.**  Every parameter type binds correctly, and list parameters work.

- `MySqlParameterBinder` binds every type of the map by value, as 1-2's does: the findings measured that each round-trips by value alone on both engines under the default connection string, `ReadOnlyMemory<float>` into `VECTOR` included, and that setting `MySqlDbType` changes nothing unprepared and makes a prepared `NULL` of `JSON` or `Bit` fail (1210).  A `Guid` into `BINARY(16)` or `VARBINARY(16)` is refused under the default `GuidFormat` and the text formats (1406), with or without the type, and stored under each binary setting, `GuidFormat=Binary16`, `TimeSwapBinary16`, `LittleEndianBinary16` and `OldGuids=true`, in that setting's byte order, reading back equal under it; each of those refuses a `Guid` into `CHAR(36)` (1366), or, when the GUID's bytes are valid UTF-8, stores 16 characters that no longer read as a `Guid`.  Under `TimeSwapBinary16`, `LittleEndianBinary16` and `OldGuids=true` a `Guid` into MariaDB's `UUID` is stored as a different UUID with no error; under the default, the text formats and `Binary16` it round-trips.  The unit decides whether a `BINARY(16)` column binds as `byte[]` or through a converter, and what generated code does for a `Guid` into `UUID` under those three settings, and the manual states both.  A `double` or `float` NaN or infinity cannot be sent (1054).
- List parameters: the findings measured no limit on a parameter's name, which the driver replaces before the server sees it, and none at 65 characters on an alias; 64 bounds the names of objects (a CTE, a table, a column) and MySQL's user variables.  `ListNames` keeps 1-1b's provisional 64, which is safe, or drops it, as the unit decides; the empty-list text and the null test are the forms `ListSqlWriter` writes today, which the findings showed valid on both engines without `FROM DUAL` (G18); the one-NULL form keeps no row under `NOT IN`, so it stays where the use is null-tolerant.
- **The list limit is not 65,535.**  65,535 is a prepared statement's limit (`Prepare()` throws 1390 at 65,536); generated commands are unprepared, and the findings ran 300,000 parameters with no error on every server.  What bounds a list is `max_allowed_packet` (64 MiB on MySQL, 16 MiB on MariaDB by default), whose breach is not a clean error (3-4).  The unit sets `ListWriter.LimitOf` from the findings, 1-1b's provisional 65,535 being safe, and says what a user sees past it.
- An empty list inside a `GROUP BY` expression fails on MySQL alone (error 1055, measured by the review and the findings), and so, prepared, does any parameter there; the same expression only in `GROUP BY`, or grouped by its alias, runs.  The one-NULL form, `GROUP BY id IN (@ids_0)` with `NULL`, which `ListSqlWriter` already writes for an `EmptyIsNull` use, runs unprepared on all four; its cost is that the expression's value for an empty list is `NULL`, where the empty-list form gives 0 on MariaDB.  The unit decides, with the owner, among refusing that at build, stating it as a limit, and writing the one-NULL form there.
- A file with a `-- variable:` marker needs `AllowUserVariables=true` in the connection string at run time; that is a limit the manual states.  A parameter of the variable's name takes its place with no error, prepared or not (the findings); the unit decides whether the generator refuses such a pair or the manual states it.
- A test holds that `SampleSql`'s arm in the tool (1-5b) and the text the binder sends for a list agree, so that describing and running do; the arm changes here only if they do not.
- Where a list parameter may stand, `EmptyIsNull` and the two-spellings warning are the family's `SqlParameterRules` (0-3), which 1-1b lists as an arm this unit decides.
- **Gated (the owner's decision of 2026-12-04).**  The parser reads those rules for every `mysql` and `mariadb` file whatever its output, so a change here would give a user of today, whose file has `sql` output and no switch, `SQLSRC121` or `SQLSRC127` where there was none.  So the parser takes the family's rules only when the switch is on, and today's otherwise; 1-1a's `unreleased-off` golden cases hold it, and launch lists the change.

**Done when.**  Golden cases and end-to-end queries bind one parameter of each type and a list of 0, 1 and many items on both engines.  The end-to-end queries on MariaDB declare any parameter that 2-5 cannot type; 2-6 later makes most declarations unnecessary.

**Needs.**  3-1a, 2-5.

## 3-3 Execution: reads, transactions and isolation

**Goal.**  Query methods for one row, many rows, a scalar and no rows, synchronous and asynchronous, with the transaction and isolation behaviour the other engines have.

- The rows of `ExecutionCapabilityRules.Of` for the family, one for both engines.
- **Isolation.**  Measured by the review: `BeginTransaction()` with no level runs at REPEATABLE READ whatever the server's default; after a commit the session stays at the transaction's level on the same open connection, and only a pooled reopen under the default `ConnectionReset` resets it; `Snapshot` is accepted and `Chaos` throws.  So a method that begins its own transaction reads the session's level first, begins at that level where the manual promises the database's default, and restores the session's level afterwards, also on a caller's connection.  The variable is `transaction_isolation` on MySQL and `tx_isolation` on MariaDB, the one name every MariaDB image has (`transaction_isolation` exists from 11.4).  The driver sends `set session transaction isolation level` before every `BeginTransaction`, no level included, which is why the level outlives the transaction.  That body is the family's own (G17), not SQL Server's; which levels the engines refuse is the rule of 0-3.
- **`innodb_snapshot_isolation`** is OFF on MariaDB 10.11 and 11.4 and ON on 11.8 and 12.3 (the findings' "Isolation"), so REPEATABLE READ is not the same on every supported MariaDB.  The unit measures what the setting does to the family's transactions on each image, and states it as a limit where it differs (the owner's decision of 2026-12-04).
- Exceptions: how a failed command is reported, with `MySqlException`'s number where the other engines give theirs; what cancellation and a passed command timeout throw, from the findings: a token gives `OperationCanceledException` (inner `MySqlException` 1317 once the statement ran), `Cancel()` gives `MySqlException` 1317, and `CommandTimeout` gives `MySqlException` `CommandTimeoutExpired` (`Number` -1) with inner 1317; the connection and its transaction stay usable after each.  A test cancels a statement that does work, since MySQL's `SLEEP()` returns 1 when interrupted.
- **After a deadlock the transaction is gone.**  On 1213 the server rolls the whole transaction back and `MySqlTransaction` does not know: the next command given it commits at once, and `Commit()` succeeds.  A lock-wait timeout (1205) does the same on a server run with `innodb_rollback_on_timeout` ON, with the same exception as under the default (the findings).  After a statement's own error, or a lock-wait timeout with the option off (the default), only that statement is undone.  The unit decides whether the family's methods do anything on 1213 and on 1205, and the manual states it.
- **A row count.**  The manual says a `rowcount` method returns the rows inserted, updated or deleted.  `MySqlConnector` counts matched rows unless `UseAffectedRows=true`, and counts an upsert's updated row, and a row `REPLACE` replaces, as 2 under either setting (the findings' "Rows affected").  What the family's methods return, and that it depends on the connection string, is decided here and joins the outline's limits.

**Done when.**  Golden cases cover each method shape, sync and async; end-to-end tests on both engines cover a transaction that commits, one that rolls back, and each isolation level.

**Needs.**  1-6, 0-1b.

## 3-4 Collection methods

**Goal.**  Collection methods run a `DbBatch` on `MySqlConnector`.

- An unprepared `MySqlBatch` stops at the first error, and its exception names no command.  Generated code never calls `Prepare()` on a batch: a prepared batch goes on after a failure.
- **Which item failed cannot be found by counting results for statements that return no rows.**  Measured by the review: three `INSERT`s in a batch merge into one result, and every item's `RecordsAffected` is 0; counting finds the item only for `SELECT` and MariaDB `RETURNING` items.  The findings confirm it on every image and both drivers (`BatchCommand` null and every item's `RecordsAffected` 0, prepared or not, and `ExecuteReader` throws before any result) and measured that a marker result after each item finds it, unprepared.  How a failed insert, update or delete names its item is the owner's (outline, "Open decisions"); this unit's spec is not written before that ruling.
- **A batch goes on after a failure once its text was prepared on the session.**  If a command of the same text was prepared earlier on the session, even unexecuted or disposed, the batch sends its items one by one as text instead of one multi-statement query, and goes on after a failure; a pooled session keeps this under `ConnectionReset=false` (the findings; the review's "runs prepared" did not hold).  A collection method shares its text with its query method, so no query method of the family is ever prepared, which bears on how a column computed from a parameter may be described; a test that such a batch still stops at its first error fails on every image and driver, so the limit is stated, or no query method is prepared.
- The batch's size is bounded by `max_allowed_packet` (16 MB by default on MariaDB), not by a parameter count.  Passing it is not a clean error: the findings saw five failures at random, error 1153 (with `State` still `Open` until the next command fails), an `IOException` or a bare `SocketException`, or a `MySqlException` with `Number` 0, with nothing inserted and the connection dead.  The limit counts the whole text of the unprepared batch, which is sent as one query.  The unit chooses the chunk size so that a chunk cannot pass the server's setting it read, counted on the text the driver sends, or states the limit.
- Under a transaction and without one, as the other engines' collection methods behave.

**Done when.**  Golden cases cover collection methods, sync and async; end-to-end tests on both engines insert a collection, fail at the first, a middle and the last item, and check which rows exist and which item the exception names.

**Needs.**  3-2, 3-3.

## 3-5 Connections and the driver

**Goal.**  A repository's connection is checked against its queries' engines, with `MySqlConnector` serving two of them.

- `DriverEngineOf` gives `MethodEngines.MySql | MethodEngines.MariaDb` for the namespace `MySqlConnector.` (G3).  A repository whose connection is a `MySqlConnection` may hold MySQL and MariaDB queries; one of Npgsql's or SqlClient's may hold neither (`SQLSRC033`), and the reverse.
- **This is behind the dark switch.**  Today a `MySqlConnector` type is no driver's, so a PostgreSQL or SQL Server repository may hold a `MySqlConnection` member and get no `SQLSRC033`.  Off, that stays so: the family's namespace counts as a driver's only with the switch on.  From launch it counts for everyone, which is a change a user of today can see, and 6-4 says so beside the type-override change.
- **The floor is accepted here.**  0-1b proposes the generator's lowest `MySqlConnector`; the owner accepts it before this unit starts, since this is the first unit that reads it.  The findings propose 2.5.0: `CreateParameter()` on a batch command throws on 2.2.x and below, and on 2.3.x and 2.4.0 a result holding a MySQL `VECTOR` column cannot be read (`NotImplementedException`) and a `ReadOnlyMemory<float>` cannot be bound (`NotSupportedException`).  On 2.5.0 the map reads as on 3.0.0 but for a `VARBINARY(16)` column under a binary `GuidFormat`, a choice of the connection string that the manual states, so the probe has no column.
- `SQLSRC273`, the check that a type's queries have their driver, maps both engines to the `MySqlConnector` assembly.
- **`MySql.Data` is refused.**  A connection type from `MySql.Data.MySqlClient` on a repository that holds queries of the family gets a new diagnostic that names `MySqlConnector`: it has no `DbBatch` and cannot read `DateOnly`.  A repository with no query of the family is unaffected, so nothing changes with the switch off.
- The driver's floor: a `MySqlConnector` older than the floor of the findings gets the diagnostic the other drivers' floors give (the twins of `SQLSRC247` to `249` and `267` to `270` that apply).

**Done when.**  Unit tests cover each connection source the generator knows (a field, a property, a shared mark, a data source) with a `MySqlConnection`, each refusal, and a repository of both engines.

**Needs.**  1-6.

## 3-6 Libraries: Json and NodaTime

**Goal.**  `System.Text.Json` and NodaTime types work for the family as they do for SQL Server, through converters.

- `MySqlConnector` has no plugin for either, so the edges are the generator's converters: `JSON` text to `JsonDocument`, `JsonElement`, `JsonNode` and a user's type; `DATE` to `LocalDate`, `DATETIME` to `LocalDateTime`, and `TIME` and `TIMESTAMP` as below.
- **`TIMESTAMP` is not safely an `Instant`.**  Measured by the review: the driver writes a UTC `DateTime` as a bare clock literal, so under a session `time_zone` of `+05:00` the stored instant is five hours off, and inside a daylight-saving gap the write fails.  An `Instant` is right only in a UTC session, and a `DateTimeOffset` parameter does not avoid it (the findings).  The default for `TIMESTAMP` is the owner's (outline, "Open decisions"); until ruled it is `LocalDateTime`, with `Instant` an override whose limit the manual states.
- A `DateTime` parameter is written as its clock whatever its `Kind`, its seventh fractional digit dropped, so a `Local` one is off by the client's offset even in a UTC session; a `DateTimeOffset` is written as its UTC clock, read in the session's zone, and read back as `DateTimeOffset` at offset zero; `DateTimeKind=Utc` only labels what is read (the findings).  The converters are written knowing it.
- **`TIME` is not safely a `LocalTime`**, for the reason it is not a `TimeOnly`: it may be negative or pass 24 hours.  The default is `Duration` or `Period`, built from `TimeSpan`, which reads the whole ±838-hour range (the findings); `LocalTime` is an override, and throws `ArgumentOutOfRangeException` outside a day, as `TimeOnly` does.
- `ConverterTargets` gains the family's bit (or bits, if the driver's version splits them as Npgsql's does), `LibraryRows`, `LibraryProbe` and the converters' scopes gain their arms, through the switches of 0-3.
- On MariaDB a `JSON` column is `LONGTEXT` with a check constraint; 2-2 named it `json`, so the same rows apply.

**Done when.**  Golden cases and end-to-end queries read and write each library type on both engines.

**Needs.**  3-1a.

## 3-7 Libraries: NetTopologySuite

**Goal.**  Spatial columns read and write NetTopologySuite geometries.

- A spatial value arrives as four bytes of SRID and then WKB.  The converter reads it with NetTopologySuite's `WKBReader` and sets the SRID, and writes the same form, bound as `byte[]` with no `ST_GeomFromWKB`, as the findings showed on both engines.  MySQL refuses a value whose SRID is not the column's (3643) and MariaDB keeps the value's SRID whatever the column declares; a column declares its SRID as `SRID 4326` on MySQL and `REF_SYSTEM_ID=4326` on MariaDB, each refusing the other's (`spatial_4326` in `probes/schema.md`).
- **Axis order.**  Measured by the review: for SRID 4326 MySQL's raw bytes give NetTopologySuite X as longitude, the reverse of what `ST_AsText` and `ST_X` show, while MariaDB stores as given.  The unit decides what a user's `Point.X` means on each engine and the manual says so.
- An NTS `POINT EMPTY` is stored with no error on both engines, its bytes NaN, NaN, and reads back as `POINT EMPTY` through the raw bytes; MariaDB's functions show it as `POINT(0 0)` and MySQL's refuse it (3037).  Big-endian WKB after the SRID is refused (1416).  MySQL stores a SRID 4326 point bound as bytes with a latitude outside [-90, 90], which its functions then refuse (3732).  The converter writes little-endian, and an empty geometry, and on MySQL an out-of-range latitude, is refused or stated as a limit.
- The types: `GEOMETRY`, `POINT`, `LINESTRING`, `POLYGON` and the multi and collection types, each to its NetTopologySuite class, with `Geometry` for `GEOMETRY`.
- The diagnostics for a missing or old NetTopologySuite package, as SQL Server's.

**Done when.**  Golden cases and end-to-end queries round-trip each type with a non-zero SRID on both engines, default and floor.

**Needs.**  3-6.

## 3-8 Models, names, and the types a connection string can change

**Goal.**  Table-named models work with no schema, and the cases where the runtime's type can differ from the described one are decided and written down.

- **G14.**  A MySQL or MariaDB table has no schema above its database, and 2-1 records an origin's schema as null for a table of the current database.  `PropertyNames.FromTable` and the models' default names treat a null schema of these engines as the default: such a table gets the bare name, as `public` and `dbo` tables do, and a table of another database gets the name with its database, as a table of another schema does.
- **`DECIMAL` wider than 28 digits.**  The map gives `decimal`, as PostgreSQL's unconstrained `numeric` does; a value that does not fit throws at read (`FormatException`), and one in range with more significant digits than `decimal` holds is rounded with no error (the findings).  A user who needs the width overrides the type to `MySqlConnector.MySqlDecimal`.  An override to `string` does not read: the review measured that `GetFieldValue<string>` throws on such a column, so `string` is offered only through `MySqlDecimal.ToString()` in a converter, or not at all.
- **`TINYINT(1)`** is `bool`, `MySqlConnector`'s default; `GetFieldValue<bool>` reads it under either `TreatTinyAsBoolean` (the review and the findings), and an override to `sbyte` reads any non-zero value as 1 unless the connection string sets `TreatTinyAsBoolean=false`, which the manual states.  **`CHAR(36)`** is `Guid` (3-1a).  **`BINARY(16)`** as `byte[]` throws under `GuidFormat=Binary16`, `TimeSwapBinary16`, `LittleEndianBinary16` and `OldGuids=true`, and as `Guid` gives a different value by format; on drivers before 3.0.0 `VARBINARY(16)` does the same: that is a limit the manual states.  MariaDB's `UUID` column, and its `UUID()` expression, which arrives as `CHAR(36)`, are `Guid`; a `Guid` parameter into a `UUID` column under `GuidFormat=TimeSwapBinary16`, `LittleEndianBinary16` or `OldGuids=true` is stored as a different UUID with no error (the findings' "Binding"), which the manual states unless 3-2's binder prevents it.
- **Zero dates** throw at read unless the user's connection string sets `ConvertZeroDateTime=true`; `AllowZeroDateTime=true` leaves `DateOnly` and `DateTime` throwing (`MySqlConversionException`).  MariaDB stores them under its default mode, MySQL only under a looser one.  That is a limit the manual states, not a tech-debt item.
- **A column with no alias.**  `ModelReader.NoName` is `"?column?"`, PostgreSQL's text, matched for every engine; PostgreSQL has `SQLSRC253` and SQL Server `SQLSRC266` for an unnamed column.  MySQL and MariaDB name such a column by its expression's text as written, cut at 255 characters; in an unprepared command a parameter's literal is part of that text (`5 + 1`), so the name of a column computed from a parameter changes from call to call and is not the prepare's (`? + 1`) (the findings).  The unit decides the family's rule: which columns count as unnamed, and the diagnostic they get.
- **Reading a C# enum.**  The manual has a recipe per engine for a column read as an enum; the family's (`ENUM` labels as strings, or an integer column) is decided and tested here.  The findings: `GetFieldValue<TEnum>` reads only an integer column whose type is the enum's underlying type, and never an `ENUM` column; a converter from `string` (with `ignoreCase` where the labels' case differs) reads `ENUM` labels, and one from the column's integer type reads an integer column.

**Done when.**  Golden cases cover a table-named model on each engine; end-to-end tests read a `TINYINT(1)`, a `CHAR(36)` and a wide `DECIMAL` under the default connection string and under `TreatTinyAsBoolean=false` and a non-default `GuidFormat`.

**Needs.**  3-1a, 2-1.

## 3-9 The golden corpus at parity

**Goal.**  Each of the family's corpora holds the cases the other engines' hold.

- Read the cases of `tests/SqlSource.Testing/Generator/Corpus/` for PostgreSQL and SQL Server.  For each, the family has the same case, or a row in a table in the pull request saying why it does not apply (arrays, PostGIS, user CLR types, multiple result sets).
- Write the golden files with `SQLSOURCE_UPDATE_GOLDEN=1`; they compile on the current Roslyn and on RoslynFloor.
- Measure the generator leg of CI before and after.  It is the longest job; if it passes 14 minutes, stop and bring the owner the options (the outline's CI section).
- The "Stubbed arms" ledger holds no arm of `src/SqlSource/`.  The tool's arms are 1-5b's and 4-2's, and 5-11 finds the ledger empty.

**Done when.**  `QueryMethodCorpusTests` passes for four engines; the pull request holds the table of cases and the leg's times.

**Needs.**  3-1b, 3-4, 3-5, 3-7, 3-8.

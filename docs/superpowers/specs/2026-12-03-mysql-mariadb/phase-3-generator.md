# Phase 3 - the generator

Part of the [MySQL and MariaDB epic](../2026-12-03-mysql-mariadb-epic-design.md).  Read the outline first.  Ids such as G14 are rows of the [audit](audit.md); "the findings" is `verified-findings.md`.

This phase fills every arm that 1-1b stubbed in `src/SqlSource/`, so that each feature the generator has for PostgreSQL and SQL Server works for MySQL and MariaDB.  The two engines share every implementation; a row that differs takes the engine.

**Rules of every sub-phase here.**

- A sub-phase removes the rows of the outline's "Stubbed arms" ledger that it fills, and adds golden cases for what it delivers to both engines' corpora.
- A diagnostic added for the family goes into `DarkEngines` (1-1a) and gets its section of `site/diagnostics.md` in phase 6.  Its help text names `MySqlConnector`, never one engine, unless it is one engine's.
- Each sub-phase updates `docs/architecture/generator.md` where it makes it wrong.
- Generated code is checked against a real server in the end-to-end `app` of 1-6: a sub-phase adds the query that exercises what it delivers, on both engines, and phase 5 builds the full suites.
- **What the second review of 2026-12-04 measured** on MySQL 8.4 and 9.7 and MariaDB 10.11 and 12.3, with `MySqlConnector` 2.0.0 to 3.0.0, is quoted below as "measured by the review".  0-1b measures each again on the pins; the findings win where they differ.

## 3-1a The type map

**Goal.**  Every type of 2-2 has a C# type.

- `MySqlTypeMap` gains every row of the research's column-type table, with the engine's rows for `UUID`, `INET4`, `INET6` (MariaDB) and `VECTOR` (both, differently).  The driver probe gains the columns that differ by `MySqlConnector`'s version (`DateOnly`, `MySqlDecimal`, `VECTOR`), from the findings.
- Defaults: `DATE` is `DateOnly`, `TIME` is `TimeSpan` (its range passes `TimeOnly`'s), `DATETIME` and `TIMESTAMP` are `DateTime`, `YEAR` is `int`, `BIT(n)` is `ulong`, `JSON` is `string`, spatial types are `byte[]`, `ENUM` and `SET` are `string`.
- **A `CHAR(36)` column is `Guid`** (the owner's decision of 2026-12-04; 1-2 already gives it in the slice).  Measured by the review: under the default connection string every string read of such a column throws `InvalidCastException`, and `Guid` reads under every `GuidFormat`; a `CHAR(36)` holding text that is no GUID throws from every reader.  A user with such text sets `GuidFormat=None` and overrides the column to `string`, and this unit tests that pairing.  MariaDB's `UUID` is `Guid` too.
- `TypeDiagnostics` arms and their help text.

**Done when.**  Unit tests cover every row; golden cases read one column of each type; the end-to-end `app` reads the all-types table of 2-2 on both engines.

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

- `MySqlParameterBinder` binds by value where the CLR value says enough, and sets `MySqlDbType` where it does not: a `Guid` (which `GuidFormat` governs), `DateOnly`, `TimeOnly`, JSON text, `bool` against `BIT`, unsigned integers, `decimal`.
- List parameters: the names obey the 64-character limit (`ListNames`); the empty-list text and the null test are the forms the findings showed valid on both engines (G18), written per engine if they differ.
- **The list limit is not 65,535.**  Generated commands are unprepared, and the review ran 300,000 parameters with no error; what bounds a list is `max_allowed_packet`, whose breach is not a clean error (3-4).  The unit sets `ListWriter.LimitOf` from the findings and says what a user sees past it.
- An empty list inside a `GROUP BY` expression fails on MySQL alone (error 1055, measured by the review); the unit decides whether that is refused at build or stated as a limit.
- A file with a `-- variable:` marker needs `AllowUserVariables=true` in the connection string at run time; that is a limit the manual states.
- A test holds that `SampleSql`'s arm in the tool (1-5b) and the text the binder sends for a list agree, so that describing and running do; the arm changes here only if they do not.
- Where a list parameter may stand, `EmptyIsNull` and the two-spellings warning are the family's `SqlParameterRules` (0-3), which 1-1b lists as an arm this unit decides.
- **Gated (the owner's decision of 2026-12-04).**  The parser reads those rules for every `mysql` and `mariadb` file whatever its output, so a change here would give a user of today, whose file has `sql` output and no switch, `SQLSRC121` or `SQLSRC127` where there was none.  So the parser takes the family's rules only when the switch is on, and today's otherwise; 1-1a's `unreleased-off` golden cases hold it, and launch lists the change.

**Done when.**  Golden cases and end-to-end queries bind one parameter of each type and a list of 0, 1 and many items on both engines.  The end-to-end queries on MariaDB declare any parameter that 2-5 cannot type; 2-6 later makes most declarations unnecessary.

**Needs.**  3-1a, 2-5.

## 3-3 Execution: reads, transactions and isolation

**Goal.**  Query methods for one row, many rows, a scalar and no rows, synchronous and asynchronous, with the transaction and isolation behaviour the other engines have.

- The rows of `ExecutionCapabilityRules.Of` for the family, one for both engines.
- **Isolation.**  Measured by the review: `BeginTransaction()` with no level runs at REPEATABLE READ whatever the server's default; after a commit the session stays at the transaction's level on the same open connection, and only a pooled reopen under the default `ConnectionReset` resets it; `Snapshot` is accepted and `Chaos` throws.  So a method that begins its own transaction reads the session's level first, begins at that level where the manual promises the database's default, and restores the session's level afterwards, also on a caller's connection.  The variable is `transaction_isolation` on MySQL and `tx_isolation` on MariaDB 10.11.  That body is the family's own (G17), not SQL Server's; which levels the engines refuse is the rule of 0-3.
- Exceptions: how a failed command is reported, with `MySqlException`'s number where the other engines give theirs; what cancellation and a passed command timeout throw, from the findings.
- **A row count.**  The manual says a `rowcount` method returns the rows inserted, updated or deleted.  `MySqlConnector` may count matched rows unless `UseAffectedRows=true`, and an upsert as 1 or 2 (0-1b measures both).  What the family's methods return, and that it depends on the connection string, is decided here and joins the outline's limits.

**Done when.**  Golden cases cover each method shape, sync and async; end-to-end tests on both engines cover a transaction that commits, one that rolls back, and each isolation level.

**Needs.**  1-6, 0-1b.

## 3-4 Collection methods

**Goal.**  Collection methods run a `DbBatch` on `MySqlConnector`.

- An unprepared `MySqlBatch` stops at the first error, and its exception names no command.  Generated code never calls `Prepare()` on a batch: a prepared batch goes on after a failure.
- **Which item failed cannot be found by counting results for statements that return no rows.**  Measured by the review: three `INSERT`s in a batch merge into one result, and every item's `RecordsAffected` is 0; counting finds the item only for `SELECT` and MariaDB `RETURNING` items.  How a failed insert, update or delete names its item is the owner's (outline, "Open decisions"); this unit's spec is not written before that ruling.
- **A batch may run prepared without being asked.**  If a command of the same text was prepared earlier on the session, the batch runs prepared and goes on after a failure (measured by the review).  A collection method shares its text with its query method, so no query method of the family is ever prepared, which bears on how a column computed from a parameter may be described; a test holds that a batch after a prepared command of its text still stops at its first error, or the limit is stated.
- The batch's size is bounded by `max_allowed_packet` (16 MB by default on MariaDB), not by a parameter count.  Passing it is not a clean error: the review saw an `IOException` or `SocketException`, sometimes error 1153, with the connection left broken and nothing inserted.  The unit chooses the chunk size so that a chunk cannot pass the server's setting it read, or states the limit.
- Under a transaction and without one, as the other engines' collection methods behave.

**Done when.**  Golden cases cover collection methods, sync and async; end-to-end tests on both engines insert a collection, fail at the first, a middle and the last item, and check which rows exist and which item the exception names.

**Needs.**  3-2, 3-3.

## 3-5 Connections and the driver

**Goal.**  A repository's connection is checked against its queries' engines, with `MySqlConnector` serving two of them.

- `DriverEngineOf` gives `MethodEngines.MySql | MethodEngines.MariaDb` for the namespace `MySqlConnector.` (G3).  A repository whose connection is a `MySqlConnection` may hold MySQL and MariaDB queries; one of Npgsql's or SqlClient's may hold neither (`SQLSRC033`), and the reverse.
- **This is behind the dark switch.**  Today a `MySqlConnector` type is no driver's, so a PostgreSQL or SQL Server repository may hold a `MySqlConnection` member and get no `SQLSRC033`.  Off, that stays so: the family's namespace counts as a driver's only with the switch on.  From launch it counts for everyone, which is a change a user of today can see, and 6-4 says so beside the type-override change.
- **The floor is accepted here.**  0-1b proposes the generator's lowest `MySqlConnector`; the owner accepts it before this unit starts, since this is the first unit that reads it.  It is not below 2.3.0: `CreateParameter()` on a batch command, which generated code calls, throws on 2.0.0 to 2.2.0 (measured by the review).
- `SQLSRC273`, the check that a type's queries have their driver, maps both engines to the `MySqlConnector` assembly.
- **`MySql.Data` is refused.**  A connection type from `MySql.Data.MySqlClient` on a repository that holds queries of the family gets a new diagnostic that names `MySqlConnector`: it has no `DbBatch` and cannot read `DateOnly`.  A repository with no query of the family is unaffected, so nothing changes with the switch off.
- The driver's floor: a `MySqlConnector` older than the floor of the findings gets the diagnostic the other drivers' floors give (the twins of `SQLSRC247` to `249` and `267` to `270` that apply).

**Done when.**  Unit tests cover each connection source the generator knows (a field, a property, a shared mark, a data source) with a `MySqlConnection`, each refusal, and a repository of both engines.

**Needs.**  1-6.

## 3-6 Libraries: Json and NodaTime

**Goal.**  `System.Text.Json` and NodaTime types work for the family as they do for SQL Server, through converters.

- `MySqlConnector` has no plugin for either, so the edges are the generator's converters: `JSON` text to `JsonDocument`, `JsonElement`, `JsonNode` and a user's type; `DATE` to `LocalDate`, `DATETIME` to `LocalDateTime`, and `TIME` and `TIMESTAMP` as below.
- **`TIMESTAMP` is not safely an `Instant`.**  Measured by the review: the driver writes a UTC `DateTime` as a bare clock literal, so under a session `time_zone` of `+05:00` the stored instant is five hours off, and inside a daylight-saving gap the write fails.  An `Instant` is right only in a UTC session.  The default for `TIMESTAMP` is the owner's (outline, "Open decisions"); until ruled it is `LocalDateTime`, with `Instant` an override whose limit the manual states.
- **`TIME` is not safely a `LocalTime`**, for the reason it is not a `TimeOnly`: it may be negative or pass 24 hours.  The default is `Duration` or `Period` as the findings support, with `LocalTime` an override.
- `ConverterTargets` gains the family's bit (or bits, if the driver's version splits them as Npgsql's does), `LibraryRows`, `LibraryProbe` and the converters' scopes gain their arms, through the switches of 0-3.
- On MariaDB a `JSON` column is `LONGTEXT` with a check constraint; 2-2 named it `json`, so the same rows apply.

**Done when.**  Golden cases and end-to-end queries read and write each library type on both engines.

**Needs.**  3-1a.

## 3-7 Libraries: NetTopologySuite

**Goal.**  Spatial columns read and write NetTopologySuite geometries.

- A spatial value arrives as four bytes of SRID and then WKB.  The converter reads it with NetTopologySuite's `WKBReader` and sets the SRID, and writes the same form, as the findings showed on both engines.
- **Axis order.**  Measured by the review: for SRID 4326 MySQL's raw bytes give NetTopologySuite X as longitude, the reverse of what `ST_AsText` and `ST_X` show, while MariaDB stores as given.  The unit decides what a user's `Point.X` means on each engine and the manual says so.
- An NTS `POINT EMPTY` is stored as `POINT(0 0)` on MariaDB with no error, and big-endian WKB is refused (1416): the converter writes little-endian, and an empty geometry is refused or stated as a limit.
- The types: `GEOMETRY`, `POINT`, `LINESTRING`, `POLYGON` and the multi and collection types, each to its NetTopologySuite class, with `Geometry` for `GEOMETRY`.
- The diagnostics for a missing or old NetTopologySuite package, as SQL Server's.

**Done when.**  Golden cases and end-to-end queries round-trip each type with a non-zero SRID on both engines, default and floor.

**Needs.**  3-6.

## 3-8 Models, names, and the types a connection string can change

**Goal.**  Table-named models work with no schema, and the cases where the runtime's type can differ from the described one are decided and written down.

- **G14.**  A MySQL or MariaDB table has no schema above its database, and 2-1 records an origin's schema as null for a table of the current database.  `PropertyNames.FromTable` and the models' default names treat a null schema of these engines as the default: such a table gets the bare name, as `public` and `dbo` tables do, and a table of another database gets the name with its database, as a table of another schema does.
- **`DECIMAL` wider than 28 digits.**  The map gives `decimal`, as PostgreSQL's unconstrained `numeric` does, and a value that does not fit throws at read.  A user who needs the width overrides the type to `MySqlConnector.MySqlDecimal`.  An override to `string` does not read: the review measured that `GetFieldValue<string>` throws on such a column, so `string` is offered only through `MySqlDecimal.ToString()` in a converter, or not at all.
- **`TINYINT(1)`** is `bool`, `MySqlConnector`'s default; the review measured that `GetFieldValue<bool>` reads it under either `TreatTinyAsBoolean`.  **`CHAR(36)`** is `Guid` (3-1a).  **`BINARY(16)`** as `byte[]` throws under `GuidFormat=Binary16` and `OldGuids=true`, and as `Guid` gives a different value by format: that is a limit the manual states.  MariaDB's `UUID` column, and its `UUID()` expression, which arrives as `CHAR(36)`, are `Guid`.
- **Zero dates** on MariaDB throw at read unless the user's connection string converts them; that is a limit the manual states, not a tech-debt item.
- **A column with no alias.**  `ModelReader.NoName` is `"?column?"`, PostgreSQL's text, matched for every engine; PostgreSQL has `SQLSRC253` and SQL Server `SQLSRC266` for an unnamed column.  MySQL and MariaDB name such a column by its expression's text (0-1b measures it).  The unit decides the family's rule: which columns count as unnamed, and the diagnostic they get.
- **Reading a C# enum.**  The manual has a recipe per engine for a column read as an enum; the family's (`ENUM` labels as strings, or an integer column) is decided and tested here.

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

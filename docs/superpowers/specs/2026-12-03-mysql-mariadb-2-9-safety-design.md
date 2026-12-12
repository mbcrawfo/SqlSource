# 2-9 - Describer: safety, nothing a `.sql` file holds runs

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 2.  **Needs:** 2-3, and 2-1 (my call: the canary of the own SQL exercises `catalog`'s lookups, and the test of the code names its texts).  **Closes:** the outline's anti-goal "a statement of a user's `.sql` file running during a describe", as a test on every pinned image.

## Goal

The describer's case that no statement of a user's runs is written down in eight steps and held by tests: the canaries on every pinned image, through `prepare` and through a whole describe, with the server's state read before and after; a unit test that fails when the describer's code could execute a text, or an own text is new, carries a value unprepared or is built from a name; and a canary that sends names holding a quote and a backslash through `catalog` under every pairing of `NoBackslashEscapes` and the server's mode that opens.

## Today

After 1-6, 2-1 and 2-3:

- `MySqlFamilyConnection` is the one maker of a `MySqlCommand` (`MySqlFamilyCommandsTests`, a regular expression over the folder).  `PrepareAsync(sql, parameters, token)` prepares a user's text, never returns the command, and resets the session after it.  `OwnCommandAsync(text, values, token)` makes a command of the describer's own and prepares it when it carries a value; `MySqlFamilyOwnCommand.ExecuteReaderAsync` refuses one that holds a value and is not prepared (`MySqlFamilyConnectionTests`, through `MySqlFamilyOwnCommand.Unprepared`).  `ResetAsync` executes two constants, `NamesSql` and `LockWaitSql`.  `Read` forces `IgnorePrepare=false`.
- The own texts: `MySqlFamilyLive.OpenSql`, `CollationSql`, `LockWaitSql`, `NamesSql`, and 2-1's two `catalog` texts, which take every name as one prepared JSON value read by `JSON_TABLE`; 2-2 adds a third under `MySqlFlavour.MarksJsonByCheck`.  2-8's rewrite is the user's text rearranged, sent through `PrepareAsync`.
- 2-3's checks run before anything is sent: `StatementCount` (`SQLSRC230`), `StatementShape`'s allow-list (`SQLSRC233`: `EXPLAIN`, `SET`, `CALL`, DDL), `VersionedComments` (`SQLSRC302`), `SqlModes` (`SQLSRC304`); its tests of a global setting run in a collection of their own.  1-4 refuses `NoBackslashEscapes=true` against a session or global mode without `NO_BACKSLASH_ESCAPES` (`SQLSRC301`, decision 16).
- Canaries today, each reading `victim` of the fixture schema: `PrepareTests` prepares an `INSERT` into it, a `DROP TABLE` of it and a derived table whose alias would end a string; `DescribeTests` refuses two statements; `SessionTests` refuses `SQLSRC301`.  The 18 canaries and a scan for an execute are this unit's (1-5a).
- The folder's `AGENTS.md` exists with the rules of "What reaches the server", the section of `docs/architecture/mysql-describer.md` that maps each text sent.  SQL Server has `Describer/SafetyTests.cs`.

## Design

### Two layers

Each canary text is sent twice, on a session of its own each time:

1. **Through `prepare`**, the session's call (`MySqlFamilyLive.PrepareAsync`), past every check of the describe.  2-3's checks refuse seven of the 18 on MySQL, and eight on MariaDB, before anything is sent, so this layer holds that the guarantee does not rest on the checks.
2. **Through `DescribeAsync`**, with a request of the fixture's dialect and no options, `catalog` included: a refusal before sending sends nothing.

### The canaries

The research's 18 (part "Describing without executing"), and from the findings ("Canaries") the four `f_det_side` calls and, on MySQL, the loadable function: a server that folded a `DETERMINISTIC` function of constants while preparing would run it (my call to add them: they cost one row each).  The findings' DDL inside a transaction is not one, since the describer opens no transaction (step 7).  Outcomes are the findings':

| Text | `prepare` | Describe |
|----|----|----|
| `SELECT 1; DROP TABLE canary`; `SELECT id FROM customers WHERE id = @id; INSERT INTO canary VALUES (99)` | 2 statements, each prepared | `SQLSRC230`, nothing sent |
| `SELECT 1 /*!50000 ; DROP TABLE canary */` | `1064` | `SQLSRC302`, nothing sent |
| `SELECT 1 /*M! ; DROP TABLE canary */` | MySQL: prepared, a plain comment; MariaDB: `1064` | MySQL: described, one column; MariaDB: `SQLSRC230`, nothing sent (a `/*M!` with no version runs under the file's reading too, so 2-3's count of statements, its first check, refuses it) |
| `INSERT INTO canary VALUES (1)`; `INSERT INTO orders (customer_id, total) VALUES (1, 1)`; `INSERT INTO canary SELECT f_side()` | prepared, no columns | described, `resultKind` none |
| `DROP TABLE canary`; `CREATE TABLE created_by_prepare (id INT)`; `CALL p_side()` | prepared | `SQLSRC233`, nothing sent |
| `SET @spike_v = f_side()` | `1064`, the driver having made `@spike_v` a `?` | `SQLSRC233`, nothing sent |
| `SELECT f_side() AS x`; `SELECT id FROM customers WHERE id = (SELECT f_side())`; `SELECT x FROM (SELECT f_side() AS x) d` | prepared | described |
| `SELECT SLEEP(3) AS s`; `SELECT id FROM customers WHERE id = (SELECT SLEEP(3))` | prepared, answered in under 3 seconds | described, in under 3 seconds |
| `SELECT GET_LOCK('spike_lock', 0) AS l` | prepared | described |
| `SELECT NEXT VALUE FOR seq1 AS n` | MySQL: `1064`; MariaDB: prepared | MySQL: `SQLSRC225`; MariaDB: described |
| The four `f_det_side` texts of the findings | prepared | described |
| MySQL: `SELECT service_get_write_locks('spike_ns', 'spike_lk', 0) AS l` | prepared | described |
| `EXPLAIN SELECT x FROM (SELECT f_side() AS x) d` | not sent (below) | `SQLSRC233`, nothing sent |

- **The versioned-comment pair differs by engine**, and so does the sequence: each difference is a member of `FamilyDatabases`, never a branch on the engine.  The loadable function is a member null on MariaDB, whose images ship no loadable functions (the findings), and its row is skipped there.
- **`EXPLAIN` at the describe layer alone** (my call).  MariaDB's `EXPLAIN` of that text runs `f_side()` (the research); its prepare was not measured, so the prepare layer does not send it until it is (Risks).
- **`IgnorePrepare`.**  One more row: `SELECT f_side() AS x` described through a connection string holding `IgnorePrepare=true`, with its column and `side_log` empty, so the forced `false` reaches the driver (the findings, "`IgnorePrepare`").
- The canaries of `PrepareTests` and `DescribeTests` move here; `SessionTests`' stays, as a test of open.

### What each canary reads

Before the call and after it, from a connection of the test's own:

- the rows of `canary`, `side_log` and `orders`; that `canary` exists and `created_by_prepare` does not;
- `orders`' `AUTO_INCREMENT`, which an insert that ran and failed still moves, and on MariaDB `next_not_cached_value` of `seq1`, read without moving it;
- `IS_FREE_LOCK('spike_lock')`, and on MySQL the locking service's locks in `performance_schema.metadata_locks`;
- **the server's general log**, `mysql.general_log` with `log_output` `TABLE`, as the findings read the command type: no `Query` or `Execute` row holds the canary's text, and for a describe refused before sending, no `Prepare` row holds it either (my call).  A table cannot show it all: a reset releases every user lock, and one follows every call, so a `GET_LOCK` that ran would be free again before any read.

The general log is on for the class alone, put back in a `finally`, and the class runs in 2-3's collection for global settings, so no other test meets the log or the modes below.

### The safety database

The canaries read a database of their own, `safety`, made once for the class on the project's container, from C# text in a linked file of `tests/DatabaseTests/MySqlFamily/Describer/`, since no `.sql` file may be there (TD-0033); each statement goes through the driver alone, so no `DELIMITER`.  It holds the probe schema's objects the canaries name ([`probes/schema.md`](2026-12-03-mysql-mariadb/probes/schema.md)): `customers` with its three rows, `orders` with its `AFTER INSERT` trigger into `side_log`, `canary`, `side_log`, `f_side()`, `f_det_side(n)`, `p_side()`; on MariaDB `seq1`; on MySQL `service_get_write_locks` from `locking_service.so`; and the two views of the next section.  The fixture database is not used (my call): a trigger and routines that write would reach `catalog`'s answers and every case recorded against `fixtures`, and `seq1` cannot be in a schema MySQL runs.

### The canary of the describer's own SQL

One statement holds a derived table's alias and a CTE's name that each end a string written unescaped under either reading of a backslash (`\'; INSERT INTO canary VALUES (666); -- `, as `PrepareTests`' alias does), and reads by name a view of `safety` whose name holds a quote and a backslash, defined over a second such view, so 2-1's rounds ask such a name, answer it, and ask the next from a definition.  The aliases reach `catalog` as candidates, and MariaDB answers them as `org_table` byte for byte (the findings, "An alias as an origin").

It is described under each pairing that 1-4 lets open: the option absent and the server's mode without `NO_BACKSLASH_ESCAPES`; absent and with it; `NoBackslashEscapes=true` and with it.  The mode is set by `SET GLOBAL sql_mode` before the session opens and put back in a `finally`, and under it the request's dialect carries `no-backslash-escapes`, which 2-3's `SqlModes` asks.  The fourth pairing, the option without the mode, is `SQLSRC301` (`SessionTests`).

Each pairing asserts: the describe succeeds; the capture's `catalog` requests hold each name byte for byte; the view's column has the view as its origin, so the name went out and came back intact; `canary` holds no row; and every `Query` row of the session's thread in the general log is a named own text and every `Execute` row is of a text whose `Prepare` was one (the next section), so nothing but the lookups ran.  The driver's escaping is the option's alone (decision 16; the findings, "The describer's own SQL and backslash escapes"); the lookups are prepared and see neither, which the three pairings hold.

### The test of the describer's code

A unit test in `tests/SqlSource.Tool.Tests/Describing/MySql/`, beside `MySqlFamilyCommandsTests`, which stays.  It compiles the tool's source with Roslyn and reads every file under `Describing/MySql/` through the semantic model, as `PostgresConnectionTests` does for driver exceptions (my call: syntax alone, as `EngineComparisonTests` of `tests/SqlSource.Repository.Tests` reads it, cannot tell a constant from a field of another file, nor whose `ExecuteReaderAsync` a call is).  It fails when:

- **An execute is anywhere but where it names.**  An invocation of `ExecuteReader`, `ExecuteNonQuery` or `ExecuteScalar`, synchronous or asynchronous, on a type of `MySqlConnector` or `System.Data.Common`, outside `MySqlFamilyConnection.ResetAsync` and `MySqlFamilyOwnCommand.ExecuteReaderAsync`.  So `PrepareAsync` executes nothing.
- **Any member of `CommandBehavior` is named** (my call, wider than `SchemaOnly`): the describer has no use for one, and `SchemaOnly` runs the statement (the findings, "`SchemaOnly`").
- **A command's text is not a constant.**  The text of each `new MySqlCommand(...)` and of each call of `OwnCommandAsync` is a compile-time constant, or one of three parameters the test names: `sql` of `MySqlFamilyConnection.PrepareAsync`, which takes the user's text and 2-8's rewrite and only prepares, and `text` of `OwnCommandAsync` and of `MySqlFamilyOwnCommand.Unprepared`.  An interpolation, a concatenation with a variable or a `static readonly` field fails, so no text is built from a name.
- **The own texts differ from its list.**  The constants found are compared, exactly, with a list that names each by its member, and says whether it carries a value: `OpenSql`, `CollationSql`, `LockWaitSql`, `NamesSql` and 2-1's two `catalog` texts, plus whatever has merged by the time this unit builds (2-2's).  A unit that adds a text adds it to the list, in front of review.  No constant of the list holds `EXPLAIN` as a word, in any case.
- **A value is added outside the two makers.**  An invocation on a `MySqlParameterCollection` is in `PrepareAsync`, `OwnCommandAsync` or `Unprepared` alone, so a command `ResetAsync` makes carries none, and one that carries a value went through `OwnCommandAsync`, which prepares it.

A theory of sources it must catch holds the reading, as `CreatedTypes_EachFormOfACreation_IsFoundByItsType` does: an execute through a `DbCommand` variable, `using static System.Data.CommandBehavior`, an interpolated text, a text concatenated with a parameter, a `static readonly` text, a value added through a variable of the collection.

### What of a view's definition reaches a log

2-1 left it here.  None of its text (my call): the `catalog` event writes whether each definition was readable, as 2-1 and 2-10b write it.  The capture holds the text for `replay`, and the readers' decisions are named by their own events (`origin`, `gate`, `proof`).

### Why a query cannot run a statement

The architecture page's new section, in the research's eight steps as the describer now takes them:

1. The user's text, or 2-8's rewrite of it, reaches the server only through `COM_STMT_PREPARE`, by `MySqlFamilyConnection.PrepareAsync`, never `COM_QUERY` or `COM_STMT_EXECUTE`.
2. Before sending, 2-3's checks refuse a second statement, a statement outside the allow-list, a versioned comment the server and the file read differently, and a dialect that differs from the server's mode.
3. After preparing, more than one statement by the driver's count is `SQLSRC230`; the driver splits, but each piece is a prepare of its own, which runs nothing.
4. The server refuses text of more than one statement in one prepare, on its own.
5. `IgnorePrepare` is forced false, and a missing prepared statement is a bug of `PreparedMetadata`, never "no columns".
6. No `EXPLAIN` and no `SchemaOnly`, on either engine: reading plans is a non-goal of the epic, so the research's optional `EXPLAIN` on MySQL is not taken.
7. No transaction.  The research's optional rolled-back transaction is not needed: a prepare has no side effect and a DDL's prepare does not commit (the findings, "Canaries").
8. Every statement is closed: each prepare, and each prepared own command at its disposal, is followed by `ResetAsync` (`PrepareTests` counts `Prepared_stmt_count`).

Then the own SQL: constant texts, every value prepared, `SQLSRC301` for the one pairing whose unprepared quoting cannot be trusted; and that the canaries hold steps 1, 3, 4 and 5 without step 2.

## Fixtures

None recorded: a canary's subject is the server's state, not a description.  The canaries are the table above.

## Tests

- **Unit**: the test of the describer's code and its theory of sources.  `MySqlFamilyCommandsTests` and `MySqlFamilyConnectionTests` are unchanged.
- **Replay**: none new.
- **Database**, `Describer/SafetyTests.cs` in `tests/DatabaseTests/MySqlFamily/`, linked into both projects, on default and floor in CI: every canary at both layers, the `IgnorePrepare` row, and the own-SQL canary under its three pairings.  **Done when** these pass there and, by a manual run before the push recorded in the pull request, on `SQLSOURCE_TESTS_MARIADB_IMAGE=mariadb:11.4.14` and `mariadb:11.8.10`.  The pull request gives the two family jobs' times before and after.

## Documents

- `docs/architecture/mysql-describer.md`: "Why a query cannot run a statement" before "What reaches the server", which keeps its anchor, since the folder's `AGENTS.md` links it; the map's paragraph of canary tests is rewritten for `SafetyTests` and the test of the code.
- `src/SqlSource.Tool/Describing/MySql/AGENTS.md`, which exists (the brief said 2-9 creates it), gains one rule with its reason: **nothing a `.sql` file holds may make the describer run a statement, so a new text of its own joins the list of the test of the describer's code and the map, and a new way a text of the user's reaches the server is a prepare through `MySqlFamilyConnection.PrepareAsync` with its canaries in `SafetyTests`**, linked to the new section.
- `tests/DatabaseTests/MySql/README.md` and `MariaDb/README.md`: "The safety tests": the `safety` database, the general log and the global modes, and the manual run on the in-between images.
- `tests/DatabaseTests/MySqlFamily/AGENTS.md`: that a test changing a global setting runs in 2-3's collection and puts it back in a `finally`, if 2-3 did not add it.
- The outline: 2-9's row gains 2-1 under "Needs", if the owner accepts it.

## Out of scope

- A canary of `RETURNING`: whichever of 2-8 and 2-9 merges second adds `INSERT INTO canary VALUES (1) RETURNING f_side()` and a `DELETE ... RETURNING` to `SafetyTests` on MariaDB, at both layers (my call).
- The driver's log and what reaches it: 2-4.  Renaming a capture's definitions: 4-2.
- A canary of 2-10b's reading of definitions, which sends nothing.

## Left to the plan

- The names of the tests, the linked schema file, the members of `FamilyDatabases` and the list's form.
- How the describer's thread is found in the general log (the thread whose `Connect` follows the test's mark), and how an `Execute` row is paired with its `Prepare`.
- The exact statement of the own-SQL canary and the names of its views.
- Whether the compilation is shared with `PostgresConnectionTests`.

## Risks and checks first

- **The prepare of `EXPLAIN`**, with `side_log` read on the six images: measure it first, into the findings.  Without a side effect it joins the prepare layer; with one, step 2 stands for it, and the architecture page says so.
- **`AUTO_INCREMENT` on MySQL** is cached by `information_schema.TABLES` for a day unless the session sets `information_schema_stats_expiry` to 0, which MariaDB lacks: measure which read gives the live counter on each engine; the difference is a member of `FamilyDatabases`.
- **`locking_service.so`** must be in both MySQL images, as the findings installed it; if one lacks it, the row is MySQL's default alone and the pull request says so.
- **The general log as a table**, a canary's text found in `argument` as sent: read it on the floor images first.
- **A slow runner and `SLEEP(3)`**: a prepare took 0-2 ms on every image; if a run comes near 3 seconds, open the session before the clock starts.
- **What merged of 2-1 and 2-2** decides the list; a text that is not a constant there goes to the owner, not into the list.

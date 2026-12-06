# 1-5a: prepare, and its metadata — implementation plan

> **For agentic workers:** the spec is [the 1-5a design](../specs/2026-12-03-mysql-mariadb-1-5a-prepare-and-its-metadata-design.md).  Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a session of MySQL's family asks one more recorded call, `prepare`, which sends a text only through a server-side prepare, reads the column and parameter definitions the server answered from MySqlConnector's internals in one pinned type, and leaves no statement open.  Tests prove on every pinned image that a prepared `INSERT` and `DROP TABLE` change nothing and that a name out of the user's text cannot run through the describer's own SQL.

**Architecture:** `MySqlFamilyConnection.PrepareAsync` is the one maker of a command of the user's text; it returns what `PreparedMetadata.Read` copied and never the command, and resets the connection after every prepare.  The reset (`MySqlFamilyConnection.ResetAsync`) sends `COM_RESET_CONNECTION`, empties the driver's map of prepared texts, and bounds the lock wait again; a prepared own command resets on dispose too.  `MySqlFamilyLive.PrepareAsync` answers the call through `AnswerAsync` and `ConnectionErrors.Of`; `MySqlFamilySession.PrepareAsync` asks it through `AskAsync` and writes `MySqlFamilyEvents.Prepare`.

## What merged differs from the spec

- **The session has no log yet.**  1-4's `MySqlFamilyDescriber.OpenAsync` does not hand the run's log on, since `open` writes no event.  The session needs it for the `prepare` event, so the describer passes it and the session keeps it.
- **The 1-4 unit test of an unprepared own command already exists** (`MySqlFamilyConnectionTests.ExecuteReaderAsync_CommandWithAValueNotPrepared_Throws`); it becomes a theory over one and two values.
- **1-4's `SessionTests` already holds the refusal of `NoBackslashEscapes` with `victim` kept**; the alias canary adds the derived table's alias to that pairing and the own command's round trip under the default string.

## The choice the spec leaves to the plan, asked as Q1

How the driver's map is emptied at each reset.  Built with the spec's first way, the private `ServerSession.ClearPreparedStatements()` called by reflection in `PreparedMetadata` after `ResetConnectionAsync`, pending the owner's answer (Q1 to the manager): it widens the pin by one member, which `PreparedMetadataTests` holds with the others.  If the owner chooses the pool's reset, only `MySqlFamilyConnection.ResetAsync` and `Read` change.

## Names this plan settles

- `MySqlFamilyCallNames.Prepare = "prepare"`.
- `MySqlFamilyPrepareRequest(string Sql, IReadOnlyList<string> Parameters)`; `MySqlFamilyPrepareAnswer(int? Statements, IReadOnlyList<MySqlFamilyColumnDefinition>? Columns, IReadOnlyList<MySqlFamilyColumnDefinition>? Parameters, MySqlFamilyServerError? Error)`; `MySqlFamilyColumnDefinition(string Schema, string Table, string OrgTable, string Name, string OrgName, int CharacterSet, long ColumnLength, int Type, int Flags, int Decimals)`.
- `PreparedRead(int Statements, IReadOnlyList<MySqlFamilyColumnDefinition> Columns, IReadOnlyList<MySqlFamilyColumnDefinition> Parameters)`, not a call record (its name ends in neither `Request` nor `Answer`).
- `PreparedMetadata.WrittenFor`, `Resolve()`, `Read(MySqlConnection, string)`, `ClearPreparedStatements(MySqlConnection)`, `MessageOf(string)`.
- `MySqlFamilyConnection.PrepareAsync(string, IReadOnlyList<string>, CancellationToken)`, `ResetAsync(CancellationToken)`, `IsOpen`; the lock-wait SQL moves from `MySqlFamilyLive` to the connection, which sets it after every reset.
- `ConnectionErrors.Of(MySqlException, bool open)` over `TextOf(int number, string message, bool open)`; texts `TableDenied`, `ColumnDenied`, `DatabaseDenied`, `RoutineDenied`.
- The `prepare` event (`mysql.prepare` / `mariadb.prepare` once the log names the engine): `query`, `sql`, `names`, then `error` or `statements`, `columns`, `parameters`, then `durationMs`.  A definition is a map of `schema`, `table`, `orgTable`, `name`, `orgName`, `characterSet`, `columnLength`, `type`, `flags`, `decimals`; an error is a map of `number`, `sqlState`, `message`.
- The linked database tests are one class, `tests/DatabaseTests/MySqlFamily/Describer/PrepareTests.cs`.

## Tasks

### Task 1: the reflection

**Files:** create `src/SqlSource.Tool/Describing/MySql/PreparedMetadata.cs`; test `tests/SqlSource.Tool.Tests/Describing/MySql/PreparedMetadataTests.cs`.

- [ ] Tests first, no server: `WrittenFor` equals `MySqlFamilyConnection.DriverVersion`, the loaded package's version, with a message that says to read the members again in the new version, run both database projects and then move the constant; `Resolve` finds every member; `MessageOf` holds what is wrong, the route `MySqlConnection.Session`, the driver's version and `WrittenFor`.
- [ ] `PreparedMetadata` after `RowDescriptions`: members found once in a `Lazy`, each a typed check, `Read` copies every field at once, gives the count alone for more than one statement, and throws an `InvalidOperationException` for a null session or no prepared statement.

### Task 2: the records, the connection's prepare and the reset

**Files:** `MySqlFamilyCalls.cs`, `MySqlFamilyCallNames.cs`, `MySqlFamilyConnection.cs`, `MySqlFamilyLive.cs`, `ConnectionErrors.cs`; tests `ConnectionErrorsTests.cs`, `MySqlFamilyConnectionTests.cs`, a new `MySqlFamilyCommandsTests.cs` (no file of `Describing/MySql/` but `MySqlFamilyConnection.cs` names `MySqlCommand`), and `CallRecordTests.cs` (`Records_OfMySqlFamily_AreFound`).

- [ ] Tests first: `TextOf` for 1205, a lost connection whatever the number, each privilege number, and any other number keeping the message; the own command's refusal as a theory; the scan of the folder; the family's records.
- [ ] `PrepareAsync`: a `MySqlCommand` of the text, `CommandType.Text`, one `MySqlParameter` with no value per name, `PrepareAsync`, `PreparedMetadata.Read`, dispose, and in `finally` the reset when the connection is open.  `ResetAsync`: `ResetConnectionAsync`, `PreparedMetadata.ClearPreparedStatements`, `SET SESSION lock_wait_timeout = 30`.  A prepared `MySqlFamilyOwnCommand` resets on dispose.  `open` reads its answer, then resets.  `MySqlFamilyLive.PrepareAsync` under `AnswerAsync` with `ConnectionErrors.Of`.

### Task 3: the session's call and its event

**Files:** `MySqlFamilySession.cs` (partial, keeps the log and the live functions), create `MySqlFamilySession.Calls.cs`, `MySqlFamilyEvents.cs`; `MySqlFamilyDescriber.cs` hands the log on; tests `tests/SqlSource.Tool.Tests/MySqlFamilyScript.cs` (a capture of `open` and `prepare`), `MySqlFamilySessionTests.cs` or a new `MySqlFamilyPrepareTests.cs`.

- [ ] Tests first, over both engines by replay: the session's `PrepareAsync` asks `prepare` with the request and gives the recorded answer; it writes one `prepare` event with the query, the SQL, the names, the count and each definition as a map, and with the error in place of those when the answer holds one.
- [ ] The partial session, the event, the describer.

### Task 4: the database tests

**Files:** create `tests/DatabaseTests/MySqlFamily/Describer/PrepareTests.cs`; `Sessions.cs` if a helper is shared.

- [ ] Pinning on a server: `SELECT id, name FROM accounts WHERE id = @id` reads two definitions with their names, schema, tables and types (`LONG` 3, `VAR_STRING` 253) and one parameter.
- [ ] The first canaries through the session's call: `INSERT INTO victim` leaves no row; `DROP TABLE victim` leaves the table.
- [ ] The alias canary: under `NoBackslashEscapes=true` the open is `SQLSRC301` and `victim` stays; under the default string the prepare of a derived table of that alias gives it as the column's table, an own command that carries it as a value reads it back unchanged, and `victim` stays.
- [ ] Statements closed: `Prepared_stmt_count` unchanged after a prepare, after one the server refused, and after a prepared own command is disposed.
- [ ] The cache: the same text prepared twice in a session reads the server again (a column added between gives the new count), and two own commands of the same text with a value both execute (no 1243).  The lock wait is 30 after a prepare.
- [ ] Run both projects on default and floor, then MariaDB 11.4 and 11.8 locally (`tests/DatabaseTests/README.md`).

### Task 5: documents

- [ ] Start `src/SqlSource.Tool/Describing/MySql/AGENTS.md` with the spec's four rules and the maintenance footer.
- [ ] `docs/architecture/tool.md`: the family's paragraph gains the prepare, the reset and the reflection.
- [ ] The outline's units table: 1-5a `done`, and the outline's "Stubbed arms" unchanged (1-5b fills `DescribeAsync`).
- [ ] The findings gain what this unit measures that they lack.
- [ ] `tools/test-scopes.txt` gains no line.
- [ ] Shared notes: `1-5a-notes.md` for 1-5b (names, the session's log, the reset).

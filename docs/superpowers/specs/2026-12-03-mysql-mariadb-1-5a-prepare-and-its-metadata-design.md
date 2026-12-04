# 1-5a - Describer: prepare, and its metadata

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 1.  **Needs:** 1-4.  **Closes:** nothing.

## Goal

A session of the family can ask one more recorded call, `prepare`: it sends a text to the server through a server-side prepare and nothing else, reads the column and parameter definitions the server answered out of `MySqlConnector`'s internals, in one type pinned to the driver's version, and leaves no statement open.  Tests show on every pinned image that a prepared `INSERT` and a prepared `DROP TABLE` change nothing, and that a name out of the user's text cannot run through the describer's own SQL.

Nothing is described yet: 1-5b makes a `QueryDescription` of the answer.  The unit is apart because it holds the epic's two largest risks, the reflection and the claim that a prepare runs nothing, and both can be proven before any type is mapped.

## Today

- After 1-4, `MySqlFamilyConnection` makes commands only for the describer's own SQL, as a `MySqlFamilyOwnCommand`, which is prepared when it carries a value and refuses to execute otherwise, with `IgnorePrepare=false` forced; `open` refuses a connection string that sets `NoBackslashEscapes` on a server whose `sql_mode` lacks the mode; `MySqlFamilyLive.AnswerAsync` turns a `MySqlException` into an answer's `MySqlFamilyServerError` (`Number`, `SqlState`, `Message`); `ConnectionErrors` has `AtOpen` and `Own`; `MySqlFamilySession.DescribeAsync` throws.  Each engine's fixture schema has the table `victim`.
- `DescriberSession.AskAsync` asks a call through the exchange, times it by the run's clock and hands the request, the answer and the time to what writes its event.
- `Describing/Postgres/RowDescriptions.cs` is how reflection into a driver is held: a static class, its members found once, `Resolve()` for `RowDescriptionsTests`, which pins it with no server, and an `InvalidOperationException` whose message names the member and the driver's version.  A container test of PostgreSQL's project reads through it.
- The rules of a call record are in `src/SqlSource.Tool/Describing/AGENTS.md`: sealed records of strings, integers, booleans, lists and records, a request that holds everything that decides the answer, and names that never change once a capture holds them.  `CallRecordTests` holds every record of a registered describer's namespace to them (0-4b).

## Design

### The one place that sends a user's text

`MySqlFamilyConnection` gains:

```csharp
Task<PreparedRead> PrepareAsync(string sql, IReadOnlyList<string> parameters, CancellationToken token);
```

It makes a `MySqlCommand` of the text with `CommandType.Text`, adds one `MySqlParameter` with no value for each name, calls the command's `PrepareAsync`, reads the metadata with `PreparedMetadata.Read`, disposes the command, and resets the connection with `MySqlConnection.ResetConnectionAsync`.  The command never leaves the method, so nothing else can execute it; that is why the method returns what was read and not the command.

- **The parameters are added** because the driver decides what is a parameter from the command's collection when the user's string says `AllowUserVariables=true`.  With them, a listed name is a `?` under either setting.
- **The reset is how every statement is closed.**  The driver has no public call that closes one statement, and it keeps a prepared statement for the session's life, against the server's shared `max_prepared_stmt_count`.  A reset closes all of the session's, so every statement is closed after each call, whatever its outcome.  Rejected: closing by more reflection, which widens what the pin holds; and closing only when the session ends, which holds one statement for each query of a run.

### The describer's own commands

The prepare-only rule covers the user's statement.  The describer's own SQL is executed, and from 2-1 on it carries names that came out of the user's text: on MariaDB a derived table's alias arrives as a table's name.  So the rule of 1-4 is completed here and written into the folder's `AGENTS.md`:

- **Every describer command that carries a value is prepared, and no command's text is built from a name.**  A value then travels in the binary protocol; unprepared, the driver writes it into the SQL text itself, in a `COM_QUERY` that may hold several statements, and with `NoBackslashEscapes=true` on a session without the mode a value ends its own string (to be confirmed by the findings, 0-1a).
- Disposing a `MySqlFamilyOwnCommand` that was prepared resets the connection, as `PrepareAsync` does, so its statement is closed too.

No own command carries a value before 2-1's catalog call; the tests below hold the rule first.

### `PreparedMetadata`, the reflection

`PreparedMetadata.cs` is the one file that uses `System.Reflection` on the driver.  It reads these members, which the research verified as a route on `MySqlConnector` 3.0.0 and which that assembly's metadata shows by these names; all are to be confirmed by the findings (0-1a) on the pinned version:

| Member | Gives |
|----|----|
| `MySqlConnection.Session` (internal property) | The `ServerSession` |
| `ServerSession.TryGetPreparedStatement(string commandText)` | The `PreparedStatements` of the text, or null |
| `PreparedStatements.Statements` | One `PreparedStatement` for each statement the driver split the text into |
| `PreparedStatement.Columns`, `.Parameters` | Arrays of `ColumnDefinitionPayload`, or null for none |
| `ColumnDefinitionPayload.SchemaName`, `Table`, `PhysicalTable`, `Name`, `PhysicalName`, `CharacterSet`, `ColumnLength`, `ColumnType`, `ColumnFlags`, `Decimals` | The fields of one definition |

```csharp
internal static class PreparedMetadata
{
    public const string WrittenFor = "<the tool's MySqlConnector version, from the findings>";
    public static void Resolve();
    public static PreparedRead Read(MySqlConnection connection, string commandText);
}
internal sealed record PreparedRead(int Statements, IReadOnlyList<MySqlFamilyColumnDefinition> Columns, IReadOnlyList<MySqlFamilyColumnDefinition> Parameters);
```

- `Read` copies every field at once, since the driver reads a definition's names lazily from a buffer it owns.  It gives the definitions of the one statement, or the count alone when the driver made more than one.  No driver type leaves the file.
- **A failure is a bug, never "no columns".**  A member that is not found, a null session, and no prepared statement after a `Prepare()` that did not throw are each an `InvalidOperationException` that says what is wrong, that the describer reads the prepare's metadata from `MySqlConnection.Session`, the driver's version and `WrittenFor`.  The run reports it as `SQLSRC200`.
- `WrittenFor` is a constant, not read from the assembly, so that moving the package fails a test until a person has read the members again.

### The `prepare` call

`MySqlFamilyCallNames.Prepare` is `prepare`.  Its `live` function, `MySqlFamilyLive.PrepareAsync`, calls the connection's `PrepareAsync` under `AnswerAsync`.

| Record | Member | Type |
|----|----|----|
| `MySqlFamilyPrepareRequest` | `Sql`; `Parameters`, the names without their prefix, in the list's order | `string`; `IReadOnlyList<string>` |
| `MySqlFamilyPrepareAnswer` | `Statements`; `Columns`; `Parameters`; `Error` | `int?`; two `IReadOnlyList<MySqlFamilyColumnDefinition>?`; `MySqlFamilyServerError?` |
| `MySqlFamilyColumnDefinition` | `Schema`, `Table`, `OrgTable`, `Name`, `OrgName` | `string`, empty where the server gave none |
| | `CharacterSet`, `Type`, `Flags`, `Decimals`; `ColumnLength` | `int`; `long` |

- A parameter's definition is the same packet, so one record serves both lists.
- The members are named for the protocol's fields, not the driver's properties, and every field is recorded, so that the types (1-5b, 2-2) and the origins (2-1) add no member.  2-3 adds the driver's parameter names as a nullable member.
- The request holds the names because they decide what the driver sends.  A statement's id is the server's and is not recorded.
- After `open`, a `MySqlException` is the answer's `Error` through a new `ConnectionErrors.Of`, which keeps the number and the SQLSTATE and chooses the text by the number:

| Number | Text |
|----|----|
| -1, the driver's command timeout, if it bounds `PrepareAsync` (to be confirmed by the findings, 0-1a) | `ConnectionTexts.NoAnswerInTime` |
| any, on a connection that is no longer open | `ConnectionTexts.LostConnection` |
| 1142, 1143, 1044, 1370: a privilege the account lacks on a table, a column, a database or a routine | A fixed text for each: "the account lacks a privilege on a table the query names", and so for a column, a database and a routine |
| any other | The server's message |

The server checks privileges at prepare, and those four messages read "denied to user 'u'@'host'", which would put the account and the client's address into a capture and a bundle.  A fixed text, as `open`'s access denied has, and not the message with that clause cut out: cutting reads a text whose words differ by engine and by the server's language, and no decision here reads a message.  The number still says which kind of object, and the query says which.

`MySqlFamilySession.Calls.cs` holds the session's one call, `internal Task<MySqlFamilyPrepareAnswer> PrepareAsync(string query, MySqlFamilyPrepareRequest request, CancellationToken token)`, through `AskAsync`, which writes the `prepare` event of a new `MySqlFamilyEvents`: the query, the SQL, the names, the count, each definition as a map of its members or the error, and the time.  It is internal so that this unit's tests can ask it before 1-5b's describe does.

### What keeps a text from running

| Rule of the research | After this unit |
|----|----|
| The text goes only through `Prepare()` with `CommandType.Text` | Held: `MySqlFamilyConnection.PrepareAsync` is the one maker of such a command, and returns no command |
| Never `SchemaOnly`, `EXPLAIN` or an execute of the text | Held by absence; 2-9 adds the test that scans for them |
| `IgnorePrepare=false` is forced, and a missing statement is a bug | Held: 1-4, and `PreparedMetadata` |
| Every statement is closed | Held: the reset |
| The describer's own SQL is no second way in | Held: a value is prepared, a text is a constant, and `open` refuses the one unsafe pairing of escapes (1-4) |
| A prepare executes nothing | The research's 18 canaries; whether a prepare folds a `DETERMINISTIC` function of constant arguments, and so runs it, is to be confirmed by the findings (0-1a), and a server that does goes to the owner |
| Refuse unless the driver made exactly one statement | The count is in the answer; 1-5b refuses |
| The lexer refuses a second statement before anything is sent | 2-3 |
| The 18 canaries | 2-9; this unit has the first two, and the alias canary |

## Tests

- **Pinning the reflection, with no server.**  `PreparedMetadataTests` of `tests/SqlSource.Tool.Tests/Describing/MySql/`: `WrittenFor` equals the version of the tool's `MySqlConnector`, with a message that says to read the members again in the new version, run both database projects and then move the constant; `Resolve` finds every member; the failure's message holds the route and both versions.
- **Pinning it on a server.**  A linked test of `tests/DatabaseTests/MySqlFamily/Describer/`, in both projects: a `SELECT` of two columns of `accounts` with one parameter, prepared on a real connection, reads two column definitions with their names, tables and types and one parameter definition.
- **The first canaries**, linked, through the session's `PrepareAsync`: a prepared `INSERT INTO victim` leaves it with no row, and a prepared `DROP TABLE victim` leaves the table.
- **The alias canary**, linked: a `SELECT` from a derived table whose alias is `` `\'; DROP TABLE victim; -- ` ``, under a connection string that says `NoBackslashEscapes=true` against the image's default mode, which lacks it.  The open is refused with 1-4's diagnostic, and `victim` is there.  Under the default string, an own command that carries that alias as a value reads it back unchanged, and `victim` is there.
- **Own commands are prepared**: 1-4's unit test, that executing a `MySqlFamilyOwnCommand` that holds a value and is not prepared throws with no server, fails for any command with parameters that would go unprepared; beside it, a unit test that reads every file of `Describing/MySql/` and fails if any but `MySqlFamilyConnection.cs` names `MySqlCommand`, so no command is made around the wrapper.
- **Statements are closed**: the server's `Prepared_stmt_count` is the same after a `prepare` as before it, and after one that the server refused.
- **Unit**, over `MySqlFamilyScript`: the session's call asks `prepare` with the request and writes its event; `ConnectionErrors.Of` for each of its three rows; `CallRecordTests` lists the two records of `prepare`.

The database tests run on default and floor in CI.  No fixture case, sidecar or golden file changes: nothing is described yet.

**Before it asks to push**, the unit runs its database tests on MariaDB's two in-between images, 11.4 and 11.8, locally, by the commands of `tests/DatabaseTests/README.md`, and says so in its pull request: CI runs the default and the floor, and the nightly run comes after the merge.  That is part of "done when".

## Documents

- `src/SqlSource.Tool/Describing/MySql/AGENTS.md` is started: the text reaches the server only through `MySqlFamilyConnection.PrepareAsync`, with its one-sentence reason; every command of the describer's own that carries a value is prepared and none builds its text from a name, since the driver would otherwise write the value into the SQL text; `PreparedMetadata` is the only reflection and moves with `WrittenFor`; the records of `MySqlFamilyCalls.cs` are a contract with the captures.
- `docs/architecture/tool.md`: the paragraph of 1-4 gains the prepare and the reflection.
- The findings gain what this unit measured first.
- `tools/test-scopes.txt` gains no line: every file of this unit is under a folder pattern of 1-4 or of 1-3b, or in `tests/SqlSource.Tool.Tests/`.

## Out of scope

- The description of a query from the answer, the refusals of a count, `SampleSql` and the fixture cases: 1-5b.
- The driver's parameter names and the lexer's statement checks: 2-3.  The error map, the decision events and the driver's logging: 2-4.
- The 18 canaries and the test that scans for an execute: 2-9.

## Left to the plan

- The names of tests and constants, and the member names of the `prepare` event.
- Whether the linked tests of this unit are one class or three.

## Risks and checks first

- **Read in the findings first** (0-1a): how the driver writes an unprepared value under each `NoBackslashEscapes`, whether its command timeout bounds `PrepareAsync`, and whether a prepare folds a `DETERMINISTIC` function.
- **Measure first, and add to the findings** (the outline's step 3, since 0-1a does not ask these): that `ResetConnectionAsync` returns `Prepared_stmt_count` to its value on every pinned image; that `Prepare()` with the names added gives one `?` for each use under both values of `AllowUserVariables`; and whether a server runs `init_connect` again after a reset.  If it does not, `open`'s `live` function resets before it reads, so that its settings are those of every prepare.
- **If the reset cannot be used**, the statements are closed when the session ends, by disposing the connection and `MySqlConnection.ClearPoolAsync`, and the count's test moves to the session's end.  That changes `MySqlFamilyConnection.PrepareAsync` alone, and goes to the owner, since a run then holds its statements open.
- **The driver moves.**  A member renamed in the pinned version changes one row of `PreparedMetadata`; a route that is gone goes to the owner, since a protocol client is a non-goal.
- **Read what merged of 1-4** (the connection, `AnswerAsync`, the script of the tests) and of 1-3b (the fixture and the linked namespace) before planning.

# 1-4 - Describer: connection and open

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 1.  **Needs:** 1-1b, 1-1c, 1-3b, 0-4b, 0-1a.  **Closes:** T12.

## Goal

`MySqlFamilyDescriber` exists in `SqlSource.Tool.Describing.MySql` and is registered for `mysql` and for `mariadb`.  It opens a session on either engine through one recorded call, refuses a server of the other engine and one below the floor, answers a failure to connect with a number and a fixed text, and gives the run the parts of a connection string to remove.  It describes nothing yet: 1-5a adds the prepare and 1-5b the describe.

## Today

- **The contract** is `src/SqlSource.Tool/Describing/Describers/`: `IQueryDescriber` (`Dialect`, `SecretsOf`, `RewriteOf`, `OpenAsync`), and `DescriberSession.OpenAsync`, which follows a `SessionOpening`: it asks `Call`, returns `ErrorOf(answer)` when that gives a failure, then `VersionNotSupported` when `IsBelowTheFloor`, then `Session`.  `IsBelow` compares the leading major alone (T6, which 0-4b mends).  `Describing/SqlServer/` is the model, and `SqlServerSessionTests` holds its `open` over `SqlServerScript`, a capture built in code.
- **Registration.**  `ToolHost.Create` makes a `DescriberRegistry` of `PostgresDescriber` and `SqlServerDescriber` before any project is read.  A describer is found only for a database with a query to describe: `RunPlanner` and `BundleDescribers.For` ask `SqlDescribableDialects.Contains` first.
- **A tool diagnostic** is a descriptor of `ToolDiagnostics`, in its `All` and in `AnalyzerReleases.Unshipped.md`; the highest id in use is `SQLSRC299`.  `TOOL_REQUIRED` of `tools/check-package.sh` lists the two drivers' assemblies.
- **Fixtures.**  Each engine's folder under `tests/SqlSource.Tool.Tests/Fixtures/Describers/` holds `schema.sql`, `revision.json` and its cases.  `FixtureReplay` throws when no session opens, so a refused open is never a case.  `tools/record-fixtures.sh` has a row for each engine in `engine_row`, and every `.sql` file of the repository is a case of the templater's corpus.
- **Scopes.**  A pattern of `tools/test-scopes.txt` that matches no file fails `TestScopesFileTests`, so a folder's line comes with its first file.  `SkillDataTests.Scopes_EverySourceFile_IsMutatedByExactlyOneScope` wants every source file of the tool in one block of `.claude/skills/reviewing-test-quality/scopes.txt`, which has blocks for `Describing/Postgres` and `Describing/SqlServer` and none that a third folder falls into.

## Design

### The files of `Describing/MySql/`

| File | Holds |
|----|----|
| `MySqlFamilyDescriber.cs` | `MySqlFamilyDescriber(SqlDialect dialect)`: its flavour, delegation to the connection and the session, and an empty list of the decision events 0-4b has a describer name |
| `MySqlFlavour.cs` | The flavour |
| `MySqlFamilyConnection.cs` | The value, the builder, the one `MySqlConnection`, every command made on it, `MySqlFamilyOwnCommand`, `UnusableException` |
| `MySqlFamilyLive.cs` | The `live` function of each call, the describer's own SQL, `AnswerAsync` |
| `MySqlFamilyCallNames.cs`, `MySqlFamilyCalls.cs` | The call names; the request and answer records |
| `MySqlFamilySession.cs` | The `SessionOpening` of `open`; `DescribeAsync` throws as a stubbed arm of 1-1b does, naming 1-5b |
| `MySqlFamilyErrors.cs`, `ConnectionErrors.cs` | The failures and their server lines; what an answer keeps of a `MySqlException`, and the fixed texts |

### `MySqlFlavour`

```csharp
internal sealed record MySqlFlavour(SqlDialect Dialect, string EngineName, ServerFloor Floor, string? VersionMark)
{
    public static MySqlFlavour MySql { get; }    // MySql, "MySQL", new ServerFloor(8, 4), null
    public static MySqlFlavour MariaDb { get; }  // MariaDb, "MariaDB", new ServerFloor(10, 11), "MariaDB"
    public static MySqlFlavour Of(SqlDialect dialect);   // throws for any other dialect
    public static MySqlFlavour OfServer(string version); // how a server is recognised
}
```

It is data with two instances, not an interface with two classes, so a later member is a value a fixture shows on each engine.  The floor is the `ServerFloor` of 0-4b, which judges a version and prints itself, so the flavour holds no parts or spelling of its own.  `OfServer` gives `MariaDb` when the version holds its `VersionMark`, ignoring case, and `MySql` otherwise: a fork or a proxy with another string is MySQL, which is accepted.  Nothing outside this file compares a dialect or an engine's name.

### The connection

- `Read(connection)` makes a `MySqlConnectionStringBuilder` of the value and sets `IgnorePrepare = false` on it, and nothing else; any exception but `OutOfMemoryException` gives null.  Under `IgnorePrepare=true` the driver's `Prepare()` does nothing, and 1-5a rests on it.
- `SecretsOf` gives the builder's `Password` and `CertificatePassword` that are not empty.  It ignores the environment: `MySqlConnector` reads no password from a variable or a file ([the findings](2026-12-03-mysql-mariadb/verified-findings.md), "Connection string").
- `RewriteOf` gives that builder's `ConnectionString`, the forced setting included: it is the only text the driver is handed, so the only one it can quote.
- A value that cannot be read gives no secret and a null rewrite, and at the first `live` call, which opens the one connection, an `UnusableException` of `ConnectionErrors.UnreadableConnectionString`, "MySqlConnector cannot read the connection string".
- `ToString` leaves the value out, and `.editorconfig` gains the `CA2100` section that `SqlServerConnection.cs` has.  In `ServerInfo` the driver is `MySqlConnector`, at its informational version cut at `+`.

### The describer's own commands

The describer's own SQL is executed, and from 2-1 on it looks up names that came out of the user's text, so it must not be a second way for that text to run.  `OwnCommandAsync(string text, IReadOnlyList<MySqlParameter> values, CancellationToken)` gives a `MySqlFamilyOwnCommand`, which shows `ExecuteReaderAsync` and nothing of the `MySqlCommand` inside it.

- **A command that carries a value is prepared** before it is handed out, so the value travels in the binary protocol.  Unprepared, the driver writes each value into the text of a `COM_QUERY` itself, which may hold several statements, and under the one pairing of step 3 below a value can end its own string ([the findings](2026-12-03-mysql-mariadb/verified-findings.md), "The describer's own SQL and backslash escapes").
- **Executing one that holds a value and is not prepared throws**, a bug, before anything is sent.
- **A command's text is a constant.**  No describer command builds SQL from a name: a name is a value.

`open` carries no value and is not prepared.

### The `open` call

`MySqlFamilyCallNames.Open` is `open`.  Its `live` function first sets `SET SESSION lock_wait_timeout = 30`, then runs the describer's own `SELECT VERSION(), @@SESSION.sql_mode, @@GLOBAL.sql_mode, @@SESSION.collation_connection, DATABASE()`.  Nothing of the driver bounds a statement that waits on a metadata lock, neither a command timeout nor a cancelled token, and the server's own bound is a year on MySQL and a day on MariaDB (the findings, "Timeouts"); 30 seconds is the other drivers' default command timeout, and the owner chose it (decision 15 of the outline).  The setting carries no value and is not a prepared command.  `MySqlFamilyOpenRequest` has no member and a static `Instance`, written `{}`.

| Member of `MySqlFamilyOpenAnswer` | Type | Holds |
|----|----|----|
| `Version` | `string?` | `VERSION()` as given: `8.4.13`, `10.11.20-MariaDB-ubu2204` |
| `DriverVersion` | `string?` | The driver's version |
| `Settings` | `IReadOnlyList<MySqlFamilySetting>?` | `sql_mode`, `GLOBAL.sql_mode`, then `collation_connection`, each a `Name` and a `Value`: a list, as the other describers' are.  The global mode is read for step 3 below |
| `Database` | `string?` | `DATABASE()`; null when the session has none.  Read now, for 2-1, so that `open` does not change when origins arrive |
| `NoBackslashEscapes` | `bool?` | The builder's option of that name, false by default and no secret, so that a replay refuses what the run refused |
| `Error` | `MySqlFamilyServerError?` | `Number` (`int`), `SqlState` (`string?`), `Message` (`string`): one error, as a `MySqlException` holds one; 0 for the describer's own |

`VERSION()` is read, not the handshake: `MySqlConnection.ServerVersion` starts with `5.5.5-` on MariaDB before 11.0 and `VERSION()` does not (the research; 0-1a), so one string serves the recognition, the floor and the sidecar's `serverVersion`.

### Recognising and refusing

In the order `DescriberSession.OpenAsync` gives:

1. **An error** is `SQLSRC224` through `DescribeFailures.Open`, with the help of `SqlServerErrors.OpenHelp`, "a user" in place of "a login".
2. **The wrong server**, when `MySqlFlavour.OfServer(answer.Version)` is not the describer's flavour.  The opening's `ErrorOf` returns it, so `SessionOpening` gains no member.  It comes before the floor: MariaDB 10.11 is above MySQL's 8.4, so a floor check first would pass a MariaDB server for a `mysql` file.
3. **The one unsafe pairing of escapes**: the answer's `NoBackslashEscapes` is true and either its session `sql_mode` or its global one lacks `NO_BACKSLASH_ESCAPES`, also from `ErrorOf`.  The driver's escaping is the option's alone, for the connection's whole life: it never follows the session's mode, at open, after `SET SESSION` or after a reset (the findings, "The describer's own SQL and backslash escapes").  With the option it writes a backslash raw and doubles a quote, so on a session without the mode a value ends its own string: measured for this epic on MySQL 8.4 and 9.7 and MariaDB 10.11 and 12.3, an unprepared bound string dropped a table, and the findings measured the same on all six pinned images, also when the mode was dropped by `SET SESSION` after open.  Both modes are read because a connection of generated code can have either: a new one has the session's, which `init_connect` may have changed, and one the pool hands out again has been reset, which restores the global mode and does not run `init_connect` again.  Nothing else is refused.  Without the option no value can end its string, whatever the session's mode, so a default string opens on a server with the mode or without it; and the option on a server whose session and global modes have it is consistent.  Without the option, on a session that has the mode, every backslash of an unprepared value arrives doubled.  That corrupts a value and cannot end a string, the describer's own commands are prepared, and the owner decided that it is a limit the manual states, of which the describer warns nothing (decision 16 of the outline).  The describer's own commands do not rest on this check, since theirs are prepared; it is the second lock, and it stops a sidecar being described through a string that makes generated code injectable.
4. **Below the floor**, when `flavour.Floor.Excludes(server.Version)`, is `SQLSRC235` with the database, `flavour.EngineName`, the version and the floor's text, and the help "upgrade the server, or describe against a database of {`EngineName`} {the floor} or later".

The new diagnostic is `ToolDiagnostics.ServerIsAnotherEngine`, an error that is not configurable:

- title "Server is another database engine";
- message "The database '{0}' runs {1} {2}, and its queries are in the dialect '{3}'";
- arguments: the database, the `EngineName` of the server's flavour, the version, the canonical name of the describer's dialect;
- no step, no server line, and the help "describe against a {the dialect's `EngineName`} server, or set the dialect of the database's files to '{the server's dialect}'".

The refusal of step 3 is a second new diagnostic, `ToolDiagnostics.NoBackslashEscapesWithoutTheMode`, since a user mends it otherwise than a failure to open: title "Connection string sets NoBackslashEscapes on a server without the mode"; message "The connection of the database '{0}' sets NoBackslashEscapes, and the server's sql_mode lacks NO_BACKSLASH_ESCAPES", with the database; no step, no server line, and the help "remove NoBackslashEscapes from the connection string: without it no string parameter can end its literal".  The help never says to add the option, on any path: a string with it, used at run time on a session without the mode, makes every string parameter injectable.

Both ids go in `DarkEngines` (1-1a), which the documentation tests read as 1-1c has them, so `site/` does not change.

### Errors at open

`MySqlFamilyLive.AnswerAsync` runs a call and answers its error: a `MySqlException` through the function it is given, here `ConnectionErrors.AtOpen`, and an `UnusableException` through `ConnectionErrors.Own`.  A `MySqlException` thrown once the token is cancelled leaves as `OperationCanceledException`; anything else is a bug.  `AtOpen` keeps `Number` and `SqlState` and replaces the message, by the number and never by text, in `TextAtOpen(int number)`:

| Number | Text |
|----|----|
| 1045, access denied | `LoginRefused`, "the server refused the login" |
| 1049, unknown database | `UnknownDatabase`, "the server has no such database" |
| 1042, unable to connect | `UnreachablePrefix`, "MySqlConnector could not reach the server".  The driver's 1042 has no inner exception, for a refused port or an unknown host alike (the findings, "Errors"), so there is no `SocketException` to add |
| any other | `ConnectionTexts.SessionRefused` |

A server line is `Error 1045 (28000): the server refused the login`, without the parentheses when there is no SQLSTATE, and the text alone for the describer's own.  The numbers and SQLSTATEs are the findings', the same on all six pinned images; 1042 has no SQLSTATE.

### Registration and the package

`ToolHost.CreateDescribers()`, the one place that 0-4b leaves naming the describers, gains `new MySqlFamilyDescriber(SqlDialect.MySql)` and `new MySqlFamilyDescriber(SqlDialect.MariaDb)`, whatever the switch says: the host is made before a project is read, and the switch is a property of the project, so a registry that read the environment instead would leave a test project with no describer.  The switch stands in front of the registry.  With it off `SqlDescribableDialects` refuses both dialects, so the plan gives the run no query of them, a bundle of them is `SQLSRC291`, and neither describer is asked for.

`SqlSource.Tool.csproj` references `MySqlConnector`, at the version 1-3b pinned, and `TOOL_REQUIRED` gains `tools/net8.0/any/MySqlConnector.dll`, one managed assembly with nothing under `runtimes/`.  The lock files of the tool and of each project that references it change.

### Fixtures, scopes and the recording script

- `tests/SqlSource.Tool.Tests/Fixtures/Describers/mysql/` and `mariadb/` each get a `schema.sql` and a `revision.json` of `{ "revision": 1, "cases": {} }`.  Both schemas hold the same text: `accounts` (an `AUTO_INCREMENT` key, a `VARCHAR` not null and one nullable, a `CHAR`, a nullable `TEXT`), `integer_values` (a key, and a nullable column of each of the five integer types, signed and unsigned) and `victim`, which a test looks for after a text that would drop it.
- `DescriberFixtures` of the harness gains `MySql` and `MariaDb`, and each project's `fixtures` database, which 1-3b made empty, is built from its schema.
- **The test review's scopes.**  `.claude/skills/reviewing-test-quality/scopes.txt` gains the block `tool-describing-mysql`: `project tool`, `mutate Describing/MySql/**/*.cs`, `tests FullyQualifiedName~SqlSource.Tool.Tests.Describing.MySql.`, `folders tests/SqlSource.Tool.Tests/Describing/MySql`, under a count from one run of `tools/mutation-test.sh` on it.  The filter of `tool-describing` gains `&FullyQualifiedName!~SqlSource.Tool.Tests.Describing.MySql.`, as it leaves out the other describers' tests.
- **This unit owns the scope lines of the folders it creates**, as folder patterns: `mysql,mariadb src/SqlSource.Tool/Describing/MySql/*`, `mysql tests/SqlSource.Tool.Tests/Fixtures/Describers/mysql/*` and `mariadb tests/SqlSource.Tool.Tests/Fixtures/Describers/mariadb/*`, the last two above the line of `tests/SqlSource.Tool.Tests/`.  They cover what 1-5a and 1-5b add beneath.
- `record-fixtures.sh` gains the rows `mysql` and `mariadb`: the project, the cases' folder, the override variable of 1-3a, the default image from the registry of 0-7a, and one class for both, `SqlSource.DatabaseTests.MySqlFamily.Describer.FixtureCasesTests`, which 1-5b writes in the namespace 1-3b gives the linked files; the project tells the two runs apart.  `record` prints "nothing to record" and returns for an engine with no case, so a run with no argument passes before 1-5b.

## Tests

Unit tests, in `tests/SqlSource.Tool.Tests/Describing/MySql/`, over a `MySqlFamilyScript` in the manner of `SqlServerScript`:

- **The describer**: its dialect; a third dialect refused; `SecretsOf` for `Password`, `pwd`, `CertificatePassword`, neither, and a value the builder cannot read; `RewriteOf` holds the forced setting for a value that says `IgnorePrepare=true`.
- **The flavour**: `OfServer` for each version string of the research's table, the `5.5.5-` form included.
- **Open by replay**: each engine opens with its version, driver and settings; each wrong pairing gives the new diagnostic, with its arguments, message and help, and so does MariaDB 10.6 under a `mysql` file; `8.0.36` and `10.6.18-MariaDB` are `SQLSRC235`; `8.4.0` and `10.11.2-MariaDB` open; an error is `SQLSRC224` with its line.
- **Escapes**: the option on with the session's mode absent, and the option on with the global mode absent, are each the second diagnostic, with its message and a help that says to remove the option; the option on with both modes present opens, and so does the default string with the modes present or absent.
- **`MySqlFamilyOwnCommand`**: one that holds a value and is not prepared throws on execute, with no server.
- **`TextAtOpen`** for each row, and **`CallRecordTests`** with the two records of `open`.
- **Registration**: the registry finds the describer of each dialect; with the switch off, a run over a `mysql` file under `Models` reports what it does today and opens no session.

Database tests, one file in `tests/DatabaseTests/MySqlFamily/Describer/` linked into both projects, which makes its describer from the fixture's dialect member of 1-3b, on default and floor: a session opens with the version the image's server reports and its three settings; the other dialect's describer is refused; a connection string that says `NoBackslashEscapes=true`, which the images' default mode lacks, is refused; a wrong password, a missing database and a port where nothing listens are `SQLSRC224` with the lines of the table and no part of the value.

**Before it asks to push**, the unit runs its database tests on MariaDB's two in-between images, 11.4 and 11.8, locally, by the commands of `tests/DatabaseTests/README.md`, and says so in its pull request: CI runs the default and the floor, and the nightly run comes after the merge.  That is part of "done when".

`DescriberRevisionGuardTests`, `TestScopesFileTests`, `SkillDataTests` and `tools/check-package.sh` pass, and no existing fixture, bundle or sidecar changes.

## Documents

- `docs/architecture/tool.md`, "The host": the four describers, why the family's are registered whatever the switch, a paragraph on the family's connection and `open`, and the driver in the package.  `docs/architecture/AGENTS.md` gets the row of `src/SqlSource.Tool/Describing/MySql`, which names that paragraph until 1-6 writes the page.
- `tools/README.md`, `tools/AGENTS.md` and the head comment of `check-package.sh`: the package's contents and the recording script's rows.
- `tests/DatabaseTests/MySql/README.md` and `MariaDb/README.md`: "The fixtures", which the fixtures rule of `src/SqlSource.Tool/Describing/AGENTS.md` links.  The templater's corpus, written again for the two `schema.sql` files.
- The outline: a row of "Stubbed arms" for `MySqlFamilySession.DescribeAsync`, filled by 1-5b.

## Out of scope

- Preparing a statement and reading its metadata: 1-5a.  Columns, parameters and the first cases: 1-5b.
- The file's options against `sql_mode`: 2-3.  Origins, and the use of `Database`: 2-1.
- Warning a user of `NoBackslashEscapes` in generated code: a limit the manual states, in the outline's list, written in phase 6.  0-1a records the driver's escaping in both directions; this unit refuses the one that is unsafe.
- The rest of the error map, a lost connection, a connect that timed out, a value the driver refuses at `OpenAsync`, and the driver's logging: 2-4.  Until then such a failure takes the row its number gives, or is `SQLSRC200`.

## Left to the plan

- The ids of the two new diagnostics, the next free ones when the plan is written.
- The names of constants and tests, and how `MySqlFamilyScript` builds an answer.

## Risks and checks first

- **Earlier units.**  Read what merged of 0-4b, of 1-1a (how a test is handed the switch) and of 1-3b (the fixture and its dialect member).  Whatever `SessionOpening` then is, the wrong-server refusal goes after the error and before the floor.
- **The findings.**  Each fact marked 0-1a is read there before it is built on, with what a forced `IgnorePrepare` looks like in the builder's string.  One that differs changes the member it touches and nothing else.
- **The driver's dependencies.**  `MySqlConnector` 3.0.0 asks for a newer `Microsoft.Extensions.Logging.Abstractions` and `System.Diagnostics.DiagnosticSource` than the tool resolves today, and Npgsql and SqlClient then run on them: the container tests and `tools/check-tool-install.sh` pass first.

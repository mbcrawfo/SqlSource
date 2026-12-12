# 2-4 - Describer: errors, events and driver logging

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 2.  **Needs:** 1-6.  **After:** 0-7b.  **Closes:** nothing; it reads the inner exception of a failed TLS handshake, which 1-4 left to it.

## Goal

Every way a describe of the family can fail is a `DescribeFailure` whose id, step and help say what to mend, chosen by the error's number, never its text.  No text naming the account, the client's address or the connection reaches the output, the log, a capture or a bundle.  `MySqlConnector`'s log reaches the run's through an allowlist, and `replay` prints the family's decisions from one list.

## Today

After 1-6:

- `MySqlFamilyLive.AnswerAsync` makes each call's `error` of what the driver throws.  `ConnectionErrors.AtOpen` gives, through its internal helper `TextAtOpen`, a fixed text by number: `1045`, `1049`, `1042` whatever its inner exception, and `SessionRefused` for any other.  `ConnectionErrors.Of` gives, through `TextOf`, `LostConnection` on a closed connection, `NoAnswerInTime` for `1205`, a fixed text for `1142`, `1143`, `1044`, `1370` and `1045`, and the server's message otherwise.  An `IOException` is the lost connection.
- `MySqlFamilyErrors.Open` gives `SQLSRC224`; `Rejected` every `error` of `prepare` `SQLSRC225` at `describe columns`, with no help.
- `MySqlFamilyEvents.Prepare` writes `prepare` with its error.  `MySqlFamilyDescriber.DecisionEvents` is empty.
- `MySqlFamilyConnection.OpenAsync` makes `new MySqlConnection(builder.ConnectionString)`, in the driver's process-wide pool, with no logger.  `SecretsOf` gives `Password` and `Certificate Password` as the builder reads them, so under every alias; `RewriteOf` the builder's string.
- `SessionTests`' TLS test expects `UnreachablePrefix` on every image.  No test meets a privilege error or the log; the family has no `DescribeCommandTests`.
- SQL Server's `ConnectionErrors.CertificateRefused` is chosen by `ExceptionChain.Find<AuthenticationException>`.  `NpgsqlRunLogger` has a `Forwarded` map of category to ids and `For(IRunLog)`, null when `!log.Writes`, which `PostgresConnection.BuildSource` hands `builder.UseLoggerFactory`.
- The foundation units add, in any order: `catalog`, whose error 2-1 sends through `Rejected` at the step `catalog`, and the events `origin` and `table-match` (2-1); `MySqlFamilyErrors.NotDescribable` (2-3); `gate` (2-7); `proof` (2-10a).  This unit needs none of them ([Order](#order)).

## Design

### The map

`ConnectionErrors` chooses the text, by number; `MySqlFamilyErrors` the id, the step and the help.  The number alone decides.  Both engines give each shared number one SQLSTATE on every pinned image (the findings, "Errors", "Privileges at prepare", "Timeouts"), so the SQLSTATE says nothing the number does not; it stays on the `server:` line and the database tests assert it (my call: a key of both would let a server that answers one number with another SQLSTATE pass an account's name on).  No decision reads a message.  A failure at `prepare` is at the step `describe columns`, at `catalog` at `catalog`, at `open` at none.

| Number (SQLSTATE) | At | Text | Id | Help |
|----|----|----|----|----|
| `1064` (`42000`) syntax | `prepare` | the message | `225` | none |
| `1054` (`42S22`) unknown column | `prepare` | the message | `225` | none |
| `1052` (`23000`) ambiguous column | `prepare` | the message | `225` | "name the column with its table or its alias" |
| `1146` (`42S02`) unknown table | `prepare` | the message | `225` | "a table is looked up in the connection's database: name a table of another database with its database, db.table" |
| `1295` (`HY000`) the server cannot prepare the statement | `prepare` | the message | `233` at `describe parameters` | 2-3's help of `233` |
| `1142`, `1143`, `1370` (`42000`) | `prepare` | `TableDenied`, `ColumnDenied`, `RoutineDenied` | `225` | "grant the account of the connection string what the query reads, or describe with an account that has it" |
| `1044` (`42000`) | `prepare` | `DatabaseDenied` | as `1142` | as `1142` |
| `1044` (`42000`) | `open` | `DatabaseRefused`, new: "the server refused the account the database" | `224` | `OpenHelp` |
| `1045` (`28000`) | `prepare` | `ObjectRefused` | `225` | none |
| `1449` (`HY000`) | `prepare` | `DefinerMissing`, new: "the definer of a view or routine the query names does not exist" | `225` | none |
| `1205` (`HY000`) | `prepare`, `catalog` | `NoAnswerInTime` | `225` | "another session holds a lock on a table the query names, as an ALTER TABLE does; describe again once it ends" |
| `1042` (none), an `AuthenticationException` in the chain | `open` | `ConnectionTexts.CertificateRefused` | `224` | `OpenHelp` |
| `1042` (none), none in the chain | `open` | `UnreachablePrefix` | `224` | `OpenHelp` |
| Any, on a connection no longer open, or an `IOException` | any call after `open` | `LostConnection` | `225` | none |
| Any other | `prepare`, `catalog` | the message | `225` | none |

- **`1048` is not a row**: it arrives at execution, never at a prepare (the findings, "Errors"), which a fixture case shows.
- **Every number whose message names an account with its host has a fixed text**, whether or not a describe was seen to meet it (my call: a later server that sends one at prepare would otherwise put the account into every capture).  The plan reads both engines' error references (MySQL 8.4 and 9.7, MariaDB 10.11 and 12.3) for every format with a user and a host that a prepare or a catalog call could give.  Beyond 1-5a's five, `1449`, `ER_NO_SUCH_USER`, names the definer's account.
- **`1295`**, `ER_UNSUPPORTED_PS`, is a statement the server cannot prepare, mended by `-- output: sql` as 2-3's refusals are; its kind is the first word as `StatementShape` reads it.
- **`catalog`'s step** is `catalog`, as PostgreSQL's and as 2-1 writes it: the call that failed is the describer's own, not the user's text.
- **`DatabaseRefused` at `open`** (my call): a grant the account lacks is mended otherwise than a refused session, as SQL Server's `DatabaseRefused` says.

### Numbers one engine alone gives

A shared row is a number both engines' references give the same name.  Past those, the engines gave numbers to different errors (the plan confirms it from the references), so a number of one engine alone is read only through a new flavour member, `MySqlFlavour.ServerErrors` (name to the plan): rows of a number, a text and a help.  On the other engine the same number is the server's message.  `MySqlFamilyLive` takes the session's flavour, so the text is chosen where the exception is read; after `open` the server is the describer's engine (`SQLSRC300`).

The candidates, which the plan measures first on the four default and floor images:

- **A statement time limit on the describer's own executing commands**, `open`'s `SELECT` and 2-1's `catalog`: MySQL's `max_execution_time` gives `3024` `ER_QUERY_TIMEOUT`, MariaDB's `max_statement_time` `1969` `ER_STATEMENT_TIMEOUT`.  Each is `NoAnswerInTime`, with a help that names the engine's variable.
- **A view whose definer was dropped**, read by a second account: which number each engine gives at prepare.  A shared `1449` or `1045` needs no member.
- **Any format of one engine alone that names an account with its host**, from the plan's reading of the references.

A candidate found on one engine alone becomes a row of its flavour, with a database test on each engine.  If none is, the member is not added and the pull request says so.

### A failed TLS handshake

`ConnectionErrors.AtOpen` gives a `1042` whose chain holds an `AuthenticationException` (`ExceptionChain.Find`) `CertificateRefused`.  A `1042` with none, a refused port, an unknown host, or MariaDB 10.11 offering no TLS, keeps `UnreachablePrefix` (the findings, "Errors").

SQL Server's `CertificateRefused` moves to `ConnectionTexts`, which both read (my call: a text two describers give is written once there).  No output changes.

### The driver's log

`MySqlConnectorRunLogger` (name to the plan), in `Describing/MySql/`, is an `ILoggerFactory` shaped as `NpgsqlRunLogger`: `For(IRunLog)` gives null when `!log.Writes`; each message is written as the event `driver`, which the describer's log names `mysql.driver` or `mariadb.driver`, with `category`, `level`, `eventId`, `message` and `exception`, the exception as its type's name alone.  `Trace` and `None` are never forwarded, a category with no listed id is never enabled, a scope keeps nothing, and an unlisted id is dropped before its message is formatted.

**How it goes in.**  `MySqlConnectorLoggingConfiguration` is internal in 3.0.0 (the findings, "Driver logging").  `MySqlFamilyConnection` takes `MySqlDataSourceBuilder.UseLoggerFactory` (my call, for the reason below): one `MySqlDataSource` for the session, from the string `RewriteOf` gives, its one connection opened from it, both disposed in `DisposeAsync`.  It builds the data source whether or not the log writes, and adds the factory only when `For` gives one (my call: a run with `--log` then connects as one without).  The connection takes the factory as a parameter, so that a test can hand it a recording one.

`MySqlConnectorLogManager.Provider` is not used.  It is the process's, set once before the driver's first use: two describes in parallel, as the tool's tests run them, would write into one log each other's events, and generated code run in the process would log through it too.  A data source's factory is its session's alone.  The cost: the session's connection leaves the process-wide pool for the data source's, which dies with the session.

**The allowlist**, read from `MySqlConnector` 3.0.0's message templates and the findings' 27 events of a describe-shaped session, forwards the ids whose message holds numbers, a version, booleans or a fixed text:

| Category | Forwarded |
|----|----|
| `MySqlConnector.MySqlDataSource` | `1002`, `1003`: a data source made, with its id and its pool's |
| `MySqlConnector.ConnectionPool` | `3013` clearing, `3014` disposing, `3017` a session to clean up, `3018` a new session |
| `MySqlConnector.MySqlConnection` | `2002` resetting, `2018` reset, `2005` closing the socket, `2104` connected: server version, connection id and capabilities |

Never forwarded, each named in the logger's remarks: `3001`, the connection string with the user, host, port and database; `2122` and `2126`, the address and host; `2006`, the server's error, which names the account and the client's address; `2204` and `2205`, the SQL text; every other id, so `MySqlConnector.MySqlCommand` whole, all `Trace`.  A test fails on any driver but 3.0.0 until the list is read again.

### Redaction, and TD-0034

The describer's log removes the value's whole forms and passwords, and `SecretsOf` reads the password under each of the findings' aliases, `Password`, `pwd`, `CertificatePassword` and `Certificate Password` ("Connection string").  This unit adds no removal; its tests describe with each alias and with a wrong password, and search everything printed and logged.  [TD-0034](../../tech-debt/TD-0034-redaction-of-a-describers-text-has-holes.md) gains:

- In its problem: the family's driver log passes an allowlist that keeps out the connection string, the host, the SQL text and the server's messages; an error that names an account has a fixed text by number.
- A hole: an error whose number no row holds keeps its message, so a format naming an account that the plan's reading missed, or a later server adds, is written; a message naming the database, `Table 'app.nope' doesn't exist`, is kept, as SQL Server keeps a login's name.
- In its impact: the family's container tests hold it.

### Events and decisions

The family's events: the calls `prepare` and `catalog` (2-1); the decisions `origin` and `table-match` (2-1), `gate` (2-7) and `proof` (2-10a, which later proofs write into); `driver`; and the run's `database.open` and `diagnostic`.

- `MySqlFamilyEvents.Decisions` holds the decision names, from the constants their writers use, and `DecisionEvents` is that list, as 0-4b asked.  A later unit adds its name there alone.
- This unit adds no decision (my call): a failure is printed as its diagnostic already, and a driver's event is not the describer's choice.  `driver` is never a decision, and `replay` never meets one, since no driver runs under a replay.

### Order

If 2-1 merged first, this unit adds `origin` and `table-match` to `Decisions`; if 2-1 merges after, it follows the rule this unit writes into the folder's `AGENTS.md`.  `1295` goes through 2-3's `NotDescribable`, written by whichever of the two merges second.

## Fixtures

One case on each engine, recorded with `tools/record-fixtures.sh mysql` and `mariadb`:

| Case | Holds |
|----|----|
| `insert-null-into-not-null` | `INSERT INTO accounts (name, country) VALUES (NULL, 'NZ')`: described, `resultKind` `none`; `1048` would come only at execution |

A refusal has no recorded case (1-5b).  No entry changes, so nothing else is recorded again.

## Tests

- **Unit, the map by replay**, over `MySqlFamilyScript` on each engine (`MySqlFamilyScript.Engines`): each row above answered at its call, with the failure's id, step, arguments, `server:` line and help; each engine-only row on its engine and on the other.  `TextAtOpen` and `TextOf` by number and flavour, the handshake's choice taking whether the chain holds an `AuthenticationException`, since `MySqlException` has no public constructor.
- **Unit, the logger**, as `NpgsqlRunLoggerTests`: a listed id written, members in order; an unlisted id dropped unformatted, and a listed one under another category; **a category the list does not name is never enabled and writes nothing**; `Trace` dropped; an exception as its type; `For`; the loaded `MySqlConnector` is 3.0.0.
- **Unit, decisions**: `DecisionEvents` equals `MySqlFamilyEvents.Decisions`; `ReplayLines` without `--verbose` over every recorded case of both engines prints only names of `Decisions`, and each name of `Decisions` is printed by at least one case of each engine whose flavour can write it (2-8's `returning` by MariaDB's alone).  With 2-1 to 2-10a not yet in, the list is empty and the test holds that nothing is printed.
- **Replay** of the new case.
- **Database**, linked into both projects, on default and floor:
  - `1064`, `1054`, `1146` and `1052` live, each number and SQLSTATE asserted, so the script's rows stay true.
  - A second account, made and dropped by the test, with `SELECT` on one table and one column: `1142`, `1143`, and `1370` for a function the test creates; no failure, log or `diagnose` capture holds the account or the client's address.  The engine-only rows, as measured.
  - The TLS test expects `CertificateRefused`, or `UnreachablePrefix` where the server offers no TLS, which it reads from the server.
  - **`DriverLogTests`**: a session with a recording factory at every level opens, prepares, is refused a prepare, resets, ends, and fails a login; every category and id raised is in the logger's list or the test's list of ids read and dropped, so **an unlisted category or id fails it**.  Two sessions in parallel each log only their own pool's ids.
  - **`DescribeCommandTests`** for the family, as PostgreSQL's: `--log` holds `driver` events and no word of the connection; under each of the four aliases, a wrong password and a refused port, nothing printed or logged holds the password, the user, or the host and port.

**Before it asks to push**, the unit runs its database tests on MariaDB 11.4 and 11.8 locally, by the commands of `tests/DatabaseTests/README.md`, and says so in its pull request.

## Documents

- `docs/architecture/mysql-describer.md`: "Errors" with the map, the engine-only rows and the handshake; a new "Events and the driver's log": the events, the decisions, the allowlist, and why a data source per session.  The introduction's "`DecisionEvents` are none" goes.
- `src/SqlSource.Tool/Describing/MySql/AGENTS.md`: an error's text and id are chosen by number, never by its message; a number of one engine alone is a row of the flavour; a format that names an account has a fixed text; the driver logs only through the data source's factory and its allowlist, never `MySqlConnectorLogManager.Provider`; a new `MySqlConnector` reads the allowlist again beside `PreparedMetadata.WrittenFor`.
- `docs/architecture/sqlserver-describer.md`: `CertificateRefused` is `ConnectionTexts`'.
- `docs/tech-debt/TD-0034-redaction-of-a-describers-text-has-holes.md`, as above.
- `verified-findings.md`: the candidates as measured, and the formats read.  The templater's corpus, for the new `query.sql`.

## Out of scope

- The diagnostics' sections of the manual: phase 6.  `SQLSRC305`: 2-8's.  No new diagnostic id here.
- What a renamed bundle keeps of an error: 4-2.  The statement checks and their refusals: 2-3.  That nothing runs: 2-9.
- A text for MariaDB 10.11's server without TLS, whose only mark is the driver's message.

## Left to the plan

- The names of the logger, the flavour member, the new texts and the tests; the wording of each help, which is new for the family (my call: the other describers give `SQLSRC225` none, but these causes are mended in a way the message does not say).
- How the test reads whether the server offers TLS, and where the list of ids read and dropped is kept.

## Risks and checks first

- **The data source**: on 3.0.0, check that every event of the session reaches its factory and none the process's provider, that `PreparedMetadata` and `ClearPreparedStatements` read its connection as before, and that its disposal closes the physical connection.  If the reflection differs, bring it to the owner.
- **The templates**: read each listed id's in 3.0.0 first; `2104` stays listed only while it holds numbers, a version and booleans.
- **The candidates** are measured first; a time limit that stops the describer's own commands too unevenly for a database test is held by the script alone.
- **`CertificatePassword` without a certificate file** may make the driver refuse to open; the alias test then searches a refused open, which is still a test of the net.
- **Merge order**: read what 2-1 and 2-3 merged; follow the rule of "Order" for `Decisions` and `1295`; `catalog`'s step is 2-1's already.

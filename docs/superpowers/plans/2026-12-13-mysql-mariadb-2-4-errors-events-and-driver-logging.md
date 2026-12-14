# 2-4 Errors, events and driver logging Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every way a describe of the family can fail is a `DescribeFailure` whose id, step and help are chosen by the error's number; no text naming the account, the client's address or the connection reaches the output, the log, a capture or a bundle; `MySqlConnector`'s log reaches the run's through an allowlist; `replay` prints the family's decisions from one list.

**Architecture:** `ConnectionErrors` chooses an error's text by number (shared rows, then the flavour's `ServerErrors` rows); `MySqlFamilyErrors` chooses the id, step and help by number.  The session's connection is opened from a `MySqlDataSource` of its own, whose `ILoggerFactory` is `MySqlConnectorRunLogger`, an allowlist shaped as `NpgsqlRunLogger`.  `MySqlFamilyEvents.Decisions` is the one list of decision names, and `DecisionEvents` returns it.

**Tech Stack:** C# / .NET 10, MySqlConnector 3.0.0, Microsoft.Extensions.Logging, xunit v3, Shouldly, Testcontainers through `tests/DatabaseTests/TestHarness`.

**Spec:** `docs/superpowers/specs/2026-12-03-mysql-mariadb-2-4-errors-events-and-driver-logging-design.md`

## Global Constraints

- The number alone decides an error's text, id and help; no decision reads a server's message.  The SQLSTATE stays on the `server:` line.
- No describer revision moves (stays at 1); no new diagnostic id; no `site/`, `examples/` or `README.md` change.
- The describer's own SQL is prepared and never built from a name; only `MySqlFamilyConnection.cs` makes a `MySqlCommand` (and now a `MySqlDataSource`).
- `MySqlConnectorLogManager.Provider` is never used.
- Every test that can hold both engines runs on both (`MySqlFamilyScript.Engines`; DB tests linked in `tests/DatabaseTests/MySqlFamily/`).
- `1295` is not routed here: 2-3's `MySqlFamilyErrors.NotDescribable` does not exist on `main`, and the outline gives the routing to whichever of 2-3 and 2-4 merges second.  `catalog` is 2-1's and is not on `main` either; nothing here adds a `catalog` step.  Decisions `origin` and `table-match` (2-1) are not on `main`, so `Decisions` starts empty.
- Validation: `./format.sh` then `./pre-commit-validation.sh` before each commit.

## What the measurements settled (2026-12-13, on My8.4, My9.7, Ma10.11, Ma12.3; formats also on Ma11.4 and Ma11.8)

Recorded in `verified-findings.md` by Task 9; the code rests on them.

- **Formats naming an account with its host.**  Shared (same `ER_` name on both engines): `1044`, `1045`, `1142`, `1143`, `1211`, `1370`, `1448`, `1449`, `1698`, `1873`.  MySQL alone: `3118`, `3211`, `3212`, `3639`, `3878`, `3894`, `3895`, `3914`, `3955`, `4060`, `4064`, `4102`, `6126`, `6127`.  MariaDB alone: `1275` (MySQL keeps only an unnamed obsolete text), `1446` (on 12.3 the definer text; 10.11 to 11.8 "Invalid definer"), `1973`, `1974`.
- **A dropped definer** (`SQL SECURITY DEFINER` view, prepared): an account with `SET USER` gets `1449`/`HY000` on My8.4, My9.7, Ma10.11 and `1446`/`HY000` on Ma12.3, both naming `'gone'@'%'`; an account with `SELECT` on the view alone gets `1045`/`28000` on all four.
- **Statement time limits**: MySQL `max_execution_time` stops an executing `SELECT` with `3024`/`HY000` and not a prepare; MariaDB `max_statement_time` stops an executing statement with `1969`/`70100`; neither stopped `open`'s quick `SELECT`.  Too uneven for a database test: held by the script alone.  `3024` on MariaDB is `ER_UNUSED_1`; `1969` on MySQL has no message.
- **MySqlConnector 3.0.0 templates** of the allowlist: `1002` "Data source {DataSourceId} created with pool {PoolId} and no name", `1003` "... with no pool and no name", `2002` "Session {SessionId} resetting connection", `2005` "... closing stream/socket", `2018` "... reset connection", `2104` "... made connection; server version {ServerVersion}; connection ID {ConnectionId}; supports: ..." (booleans), `3013` "Pool {PoolId} clearing connection pool", `3014` "... disposing connection pool", `3017` "Pool {PoolId} found session {SessionId} to clean up", `3018` "Pool {PoolId} has no pooled session available; created new session {SessionId}".  Kept out: `3001` (connection string), `2122`, `2126` (address, host name, local port), `2006` (server's message), `2204`, `2205` (SQL text).

## Review Focus

1. **A lost connection whose exception has a number that a row helps** (a `1205` arriving as the connection drops) must print `LostConnection` with no help.  Task 3 pins it.
2. **An engine-only number answered on the other engine** (`3024` on MariaDB, `1446` on MySQL) keeps the server's message and gets no help; on its own engine it gets its fixed text.  Task 2 and Task 3 pin it.
3. **A connection string with `Pooling=false`** opens a data source with no pool (`1003`, and the non-pooled session ids): the session still opens, prepares and disposes, and `DriverLogTests` lists what it raised.  Task 6 pins it.
4. **`CertificatePassword` given without a certificate file**: if the driver refuses to open, the alias test still searches the refused open's output and log.  Task 7 pins it.
5. **Two sessions in parallel**, as the tool's tests run them, each log only their own data source's events.  Task 6 pins it.

---

### Task 1: The TLS handshake and `DatabaseRefused` at `open`

**Files:**
- Modify: `src/SqlSource.Tool/Describing/Describers/ConnectionTexts.cs` (gain `CertificateRefused`)
- Modify: `src/SqlSource.Tool/Describing/SqlServer/ConnectionErrors.cs` (remove its `CertificateRefused`, use `ConnectionTexts.CertificateRefused`), and every reference in `src` and `tests`
- Modify: `src/SqlSource.Tool/Describing/MySql/ConnectionErrors.cs`
- Test: `tests/SqlSource.Tool.Tests/Describing/MySql/ConnectionErrorsTests.cs`

**Interfaces:**
- Produces: `ConnectionTexts.CertificateRefused = "the server's certificate is not trusted, or the TLS handshake failed"` (text unchanged); `ConnectionErrors.DatabaseRefused = "the server refused the account the database"`; `internal static string TextAtOpen(int number, bool handshakeFailed)`; `AtOpen(MySqlException)` passes `ExceptionChain.Find<AuthenticationException>(exception) is not null`.

- [ ] **Step 1: Write the failing tests** in `ConnectionErrorsTests`: `TextAtOpen(1042, handshakeFailed: true)` is `ConnectionTexts.CertificateRefused`; `TextAtOpen(1042, false)` is `UnreachablePrefix`; `TextAtOpen(1044, false)` is `DatabaseRefused`; `1045`, `1049` and any other number keep their texts whatever `handshakeFailed` says (theory over both values).  Update any existing `TextAtOpen(n)` call to the new signature.
- [ ] **Step 2: Run** `dotnet test tests/SqlSource.Tool.Tests --filter "FullyQualifiedName~ConnectionErrorsTests"`; expect compile failure.
- [ ] **Step 3: Implement.**  Move the constant and its doc comment to `ConnectionTexts` (say both describers give it).  In the MySQL `ConnectionErrors`, add `DatabaseRefused`, the `1044` arm of `TextAtOpen`, and the handshake parameter; update the remark on `UnreachablePrefix` (a handshake with an `AuthenticationException` no longer takes it).
- [ ] **Step 4: Run** the filter above and `--filter "FullyQualifiedName~SqlServer"` of `SqlSource.Tool.Tests`; expect PASS.
- [ ] **Step 5: Commit** `feat: name a refused TLS handshake and a refused database at open`.

### Task 2: Texts by number and flavour

**Files:**
- Modify: `src/SqlSource.Tool/Describing/MySql/MySqlFlavour.cs`
- Create: `src/SqlSource.Tool/Describing/MySql/MySqlServerErrorRow.cs`
- Modify: `src/SqlSource.Tool/Describing/MySql/ConnectionErrors.cs`, `MySqlFamilyLive.cs`, `MySqlFamilySession.cs` (pass the flavour to `MySqlFamilyLive`)
- Test: `tests/SqlSource.Tool.Tests/Describing/MySql/ConnectionErrorsTests.cs`, `MySqlFlavourTests.cs`

**Interfaces:**
- Consumes: Task 1's `ConnectionErrors`.
- Produces:
  - `internal sealed record MySqlServerErrorRow(int Number, string Text, string? Help);`
  - `MySqlFlavour` gains a last positional member `IReadOnlyList<MySqlServerErrorRow> ServerErrors` and `public MySqlServerErrorRow? ServerErrorOf(int number)`.
  - `ConnectionErrors.TextOf(int number, string message, bool open, MySqlFlavour flavour)`; `ConnectionErrors.Of(MySqlException exception, bool open, MySqlFlavour flavour)`.
  - New texts on `ConnectionErrors`: `DefinerMissing = "the definer of a view or routine the query names does not exist"`; `DefinerRefused = "the definer of a view or routine the query names does not exist, or is not valid"` (MariaDB `1446`, which 10.11 to 11.8 give for a malformed definer); `AccountNamed = "the server gave an error whose message names the account"`.
  - `MySqlFamilyLive(MySqlFamilyConnection connection, MySqlFlavour flavour)`.

The rows, in `MySqlFlavour`:

| Flavour | Number | Text | Help |
|----|----|----|----|
| MySQL | `3024` | `ConnectionTexts.NoAnswerInTime` | "the server's max_execution_time stopped a query of the describer's own: describe again on a session whose max_execution_time is 0 or larger" |
| MySQL | `3118`, `3211`, `3212`, `3639`, `3878`, `3894`, `3895`, `3914`, `3955`, `4060`, `4064`, `4102`, `6126`, `6127` | `AccountNamed` | none |
| MariaDB | `1969` | `ConnectionTexts.NoAnswerInTime` | "the server's max_statement_time stopped a query of the describer's own: describe again on a session whose max_statement_time is 0 or larger" |
| MariaDB | `1446` | `DefinerRefused` | none |
| MariaDB | `1275`, `1973`, `1974` | `AccountNamed` | none |

`TextOf`: `!open` gives `LostConnection`; then the shared arms: `1205` `NoAnswerInTime`, `1142` `TableDenied`, `1143` `ColumnDenied`, `1044` `DatabaseDenied`, `1370` `RoutineDenied`, `1045` `ObjectRefused`, `1449` `DefinerMissing`, and `1211`, `1448`, `1698`, `1873` `AccountNamed`; then `flavour.ServerErrorOf(number)?.Text`; then `message`.

- [ ] **Step 1: Write the failing tests.**  `ConnectionErrorsTests`: a theory over `MySqlFamilyScript.Engines` and every shared number above giving its text on both flavours; each flavour row's number giving its text on its flavour and the message on the other; `TextOf(1205, "m", open: false, flavour)` is `LostConnection`; a number no row holds (`1064`) gives the message.  `MySqlFlavourTests`: `ServerErrorOf` of each listed number on its flavour, null on the other; no number repeats within a flavour; no flavour row's number is one of the shared arms (a test lists the shared numbers as data).
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~ConnectionErrorsTests|FullyQualifiedName~MySqlFlavourTests"`; expect compile failure.
- [ ] **Step 3: Implement.**  The class remarks of `ConnectionErrors` say: a number that names an account with its host has a fixed text on every engine's pinned images; a number of one engine alone is read through the flavour.  `MySqlFamilyLive.PrepareAsync` calls `ConnectionErrors.Of(exception, connection.IsOpen, flavour)`.
- [ ] **Step 4: Run** the filter plus `--filter "FullyQualifiedName~MySql"`; expect PASS.
- [ ] **Step 5: Commit** `feat: choose a family error's text by its number and the engine's own rows`.

### Task 3: Id, step and help by number; the map by replay

**Files:**
- Modify: `src/SqlSource.Tool/Describing/MySql/MySqlFamilyErrors.cs`, `MySqlFamilySession.cs` (keep the flavour; pass it to `Rejected`)
- Create: `tests/SqlSource.Tool.Tests/Describing/MySql/MySqlFamilyErrorMapTests.cs`

**Interfaces:**
- Consumes: Task 2's rows and texts.
- Produces: `MySqlFamilyErrors.Rejected(DescribeRequest query, MySqlFamilyServerError error, MySqlFlavour flavour)` with `Help = HelpOf(error, flavour)`; `internal static string? HelpOf(MySqlFamilyServerError error, MySqlFlavour flavour)`.

`HelpOf`: null when `error.Message` is `ConnectionTexts.LostConnection` (the describer's own text, which a lost connection gives whatever its number); `1052` "name the column with its table or its alias"; `1146` "a table is looked up in the connection's database: name a table of another database with its database, db.table"; `1142`, `1143`, `1370`, `1044` "grant the account of the connection string what the query reads, or describe with an account that has it"; `1205` "another session holds a lock on a table the query names, as an ALTER TABLE does; describe again once it ends"; else `flavour.ServerErrorOf(number)?.Help`.  `Open` keeps `OpenHelp`.

- [ ] **Step 1: Write the failing tests** in `MySqlFamilyErrorMapTests`, by replay over `MySqlFamilyScript.Answering(Opened(flavour), Prepared(request, answer))` on each engine: for each row of the spec's table that `prepare` can answer (`1064`/`42000`, `1054`/`42S22`, `1052`/`23000`, `1146`/`42S02`, `1142`, `1143`, `1370`, `1044` each `42000`, `1045`/`28000`, `1449`/`HY000`, `1205`/`HY000`, lost connection with number `1205`, an unlisted number `1215`), the failure is `SQLSRC225` at `DescribeStep.DescribeColumns`, its arguments `[query name, text]`, its `server:` line `Error <n> (<state>): <text>` and its help as above.  Each engine-only row on its engine (fixed text and its help) and on the other (the message, no help).  The answer's message is the server's own text where the row keeps it, and a text naming `'lim'@'10.0.0.1'` where the row replaces it, and the failure's arguments and server line hold no `lim`.  `open` answered with `1044` is `SQLSRC224` with `DatabaseRefused` and `OpenHelp`.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~MySqlFamilyErrorMapTests"`; expect FAIL on the helps.
- [ ] **Step 3: Implement** `HelpOf` and the session's flavour.  `Rejected`'s doc names the map.
- [ ] **Step 4: Run** `--filter "FullyQualifiedName~MySql"`; expect PASS.  Fix any existing test that expected `Help` null for one of these numbers.
- [ ] **Step 5: Commit** `feat: give each family error the help that mends it`.

### Task 4: The list of decisions

**Files:**
- Modify: `src/SqlSource.Tool/Describing/MySql/MySqlFamilyEvents.cs`, `MySqlFamilyDescriber.cs`, `src/SqlSource.Tool/Describing/MySql/AGENTS.md`
- Test: `tests/SqlSource.Tool.Tests/Describing/MySql/MySqlFamilyDescriberTests.cs`, create `tests/SqlSource.Tool.Tests/Describing/MySql/MySqlFamilyDecisionsTests.cs`

**Interfaces:**
- Produces: `MySqlFamilyEvents.Decisions` (`public static IReadOnlyList<string> Decisions { get; } = [];`, documented as the names of the family's decision events, each from the constant its writer uses); `MySqlFamilyDescriber.DecisionEvents => MySqlFamilyEvents.Decisions`.

- [ ] **Step 1: Write the failing tests.**  `DecisionEvents_OfTheDescriber_IsTheEventsList` (same instance, both dialects).  In `MySqlFamilyDecisionsTests`: every recorded case of `mysql` and `mariadb` (`FixtureCases.Of(engine)`), replayed through `FixtureReplay` by a describer wrapper whose `OpenAsync` hands the describer a `ReplayLines(inner, output, verbose: false, engine, Decisions)` behind the run's engine-prefixing log, prints only lines whose event is a name of `Decisions`; and each name of `Decisions` is printed by at least one case of each engine whose flavour can write it.  With `Decisions` empty, the test asserts that nothing is printed, and its comment says a later unit's name makes the second half bite.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~MySqlFamilyDecisionsTests|FullyQualifiedName~MySqlFamilyDescriberTests"`; expect compile failure.
- [ ] **Step 3: Implement**, and add to `Describing/MySql/AGENTS.md` under "The describe": **A decision event's name is added to `MySqlFamilyEvents.Decisions`, from the constant its writer uses, and nowhere else**: `DecisionEvents` is that list, and `replay` prints only its names ([events](../../../../docs/architecture/mysql-describer.md#events-and-the-drivers-log)).  `driver` is never one.
- [ ] **Step 4: Run** the filter; expect PASS.
- [ ] **Step 5: Commit** `feat: list the family's decision events in one place`.

### Task 5: `MySqlConnectorRunLogger`

**Files:**
- Create: `src/SqlSource.Tool/Describing/MySql/MySqlConnectorRunLogger.cs`
- Create: `tests/SqlSource.Tool.Tests/Describing/MySql/MySqlConnectorRunLoggerTests.cs`

**Interfaces:**
- Produces: `internal sealed class MySqlConnectorRunLogger(IRunLog log) : ILoggerFactory` with `public const string EventName = "driver";`, `public static ILoggerFactory? For(IRunLog log)`, a `Forwarded` map `MySqlConnector.MySqlDataSource` → `1002, 1003`; `MySqlConnector.ConnectionPool` → `3013, 3014, 3017, 3018`; `MySqlConnector.MySqlConnection` → `2002, 2005, 2018, 2104`.  Ids are literals with the `EventIds` name in a comment, since `MySqlConnector`'s `EventIds` is internal.  `public const string WrittenFor = "3.0.0";`.

Shape, members (`category`, `level`, `eventId`, `message`, `exception` as the type's full name) and rules (Debug and above, `Trace` and `None` never, a category with no listed id never enabled, no scope, an unlisted id dropped before formatting) as `NpgsqlRunLogger`.  Its remarks name each id kept out and why: `3001`, `2122`, `2126`, `2006`, `2204`, `2205`, and every other id, so `MySqlConnector.MySqlCommand` whole.

- [ ] **Step 1: Write the failing tests**, the same facts as `NpgsqlRunLoggerTests` with this list: each listed id at its level written; an unlisted id of a listed category dropped and its formatter never called; a listed id under another category dropped; `MySqlConnector.MySqlCommand` and an unknown category never enabled at any level; `Trace` and `None` dropped; members in order; level in lower case; exception as its type; `For` null when `!log.Writes`; `MySqlConnector_Loaded_IsTheVersionTheListWasReadFrom` (`DriverVersion` of `MySqlFamilyConnection` equals `WrittenFor`).
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~MySqlConnectorRunLoggerTests"`; expect compile failure.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the filter; expect PASS.
- [ ] **Step 5: Commit** `feat: forward MySqlConnector's log through an allowlist`.

### Task 6: A data source per session

**Files:**
- Modify: `src/SqlSource.Tool/Describing/MySql/MySqlFamilyConnection.cs`, `MySqlFamilySession.cs`
- Modify: `tests/SqlSource.Tool.Tests/Describing/MySql/MySqlFamilyConnectionTests.cs` (constructor)
- Create: `tests/DatabaseTests/MySqlFamily/Describer/DriverLogTests.cs`

**Interfaces:**
- Consumes: Task 5's `For`.
- Produces: `MySqlFamilyConnection(string connectionString, ILoggerFactory? driverLog)`.  `OpenAsync` builds `new MySqlDataSourceBuilder(builder.ConnectionString)`, calls `UseLoggerFactory(driverLog)` only when it is not null, builds the `MySqlDataSource`, and opens its one connection from it; `DisposeAsync` disposes the connection, then the data source.  `MySqlFamilySession.OpenAsync` passes `MySqlConnectorRunLogger.For(log)`.

- [ ] **Step 1: Write the failing database test** `DriverLogTests` (linked in both projects, `UsesFamily`): a session over `new MySqlFamilyConnection(connection, recordingFactory)` where the recording factory keeps every `(category, id)` at every level, opens, prepares a query, is refused a prepare, resets, is disposed, and a second fails a login.  Every `(category, id)` raised is in the logger's list or in the test's own list of ids read and dropped (`1000`-range data source ids, `2000`, `2003`, `2004`, `2006`, `2101`, `2122`, `2126`, `2153`, `2201`, `2202`, `2204`, `2205`, `3000`, `3001`, `3007`, `3010`, `3015`, and what `Pooling=false` raises), each with the reason in a comment, so an unlisted category or id fails it.  Second fact: two sessions in parallel, each with its own recorder, each records only its own pool's id (the `PoolId` of its `1002`).  Third: with `Pooling=false` the session opens, prepares and disposes.  Fourth: after `DisposeAsync`, `SELECT COUNT(*) FROM information_schema.PROCESSLIST WHERE ID = <connection id>` on another connection is 0.  Fifth: `PreparedMetadata` still reads a prepare's columns (an existing `PrepareTests` fact covers it once the connection goes through the data source; name it in a comment).
- [ ] **Step 2: Run** `dotnet test tests/DatabaseTests/MySql --filter "FullyQualifiedName~DriverLogTests"`; expect compile failure.
- [ ] **Step 3: Implement.**  The class remarks say why a data source per session and not `MySqlConnectorLogManager.Provider` (the spec's "How it goes in").  If the reflection of `PreparedMetadata` fails on the data source's connection, stop and report (owner question).
- [ ] **Step 4: Run** `DriverLogTests` and all `Describer` tests on both projects (`tests/DatabaseTests/MySql`, `tests/DatabaseTests/MariaDb`); expect PASS.
- [ ] **Step 5: Commit** `feat: open the family's session from a data source of its own, logging through the allowlist`.

### Task 7: Database tests of errors and redaction

**Files:**
- Create: `tests/DatabaseTests/MySqlFamily/Describer/ErrorTests.cs`
- Modify: `tests/DatabaseTests/MySqlFamily/Describer/SessionTests.cs` (the TLS test)
- Modify: `tests/DatabaseTests/MySql/MySqlDatabases.cs`, `tests/DatabaseTests/MariaDb/MariaDbDatabases.cs` (members for what differs: the definer's number for an account with `SET USER`, `1449` or `1446` by image; whether the server offers TLS is read from the server, not a member)
- Modify: `tests/SqlSource.Tool.Testing/Plans.cs` (`public static TestProject OfDialect(TempFolder folder, string dialect, string name = "App", string? directory = null)`; `Postgres` calls it)
- Create: `tests/DatabaseTests/MySqlFamily/Describer/DescribeCommandTests.cs`

- [ ] **Step 1: `ErrorTests`**, on default and floor (`UsesFamily`): `1064`, `1054`, `1146`, `1052` live through a session's describe, each number and SQLSTATE asserted with the help of Task 3.  A second account made and dropped by the test (name a GUID, `SELECT` on one table and on one column of another), whose describes give `1142`, `1143`, and `1370` for a function the test creates; and a `SQL SECURITY DEFINER` view whose definer the test drops, giving `1045` to the second account and the engine's definer number to the container's account.  No failure, no `--log` event and no capture of any of them holds the account's name or `@`; a `diagnose` capture through `CapturingExchange` of the denied describe holds neither.
- [ ] **Step 2: TLS.**  The `VerifyFull` test expects `Error 1042: ` + `ConnectionTexts.CertificateRefused`, or `UnreachablePrefix` where the server offers no TLS, which the test reads from the server (`SHOW VARIABLES LIKE 'have_ssl'`, or `@@have_ssl`, `YES` meaning offered).
- [ ] **Step 3: `DescribeCommandTests`**, as PostgreSQL's: the fixture cases of the engine described by the command write their `expected.json` entries; `--log` holds `<engine>.driver` events and no word of the connection; and a theory over the aliases `Password`, `pwd`, `CertificatePassword`, `Certificate Password` (each with a distinctive value) with a wrong password, and a refused port: SQLSRC224, and nothing printed or logged holds the password, the user, or the host and port.  `CertificatePassword` without a certificate file: if the driver refuses to open, the test still searches that refused open.
- [ ] **Step 4: Run** `dotnet test tests/DatabaseTests/MySql` and `tests/DatabaseTests/MariaDb` with `--filter "FullyQualifiedName~Describer"`, on the default images, then on the floor images by the commands of `tests/DatabaseTests/README.md`; expect PASS.
- [ ] **Step 5: Commit** `test: hold the family's errors and redaction against the servers`.

### Task 8: The fixture case

**Files:**
- Create: `tests/SqlSource.Tool.Tests/Fixtures/Describers/mysql/insert-null-into-not-null/query.sql` and `mariadb/...` (`-- name: InsertNullName` then `INSERT INTO accounts (name, country) VALUES (NULL, 'NZ');`), then their recorded files
- Modify: the listed-cases facts of `DescriberFixtureTests` for both engines, if it lists them; the templater's corpus

- [ ] **Step 1:** Write both `query.sql`, `./format.sh sql`, then `tools/record-fixtures.sh mysql` and `tools/record-fixtures.sh mariadb`.  Expect `resultKind` `none` in each `expected.json`.  This records every family case again, as the phase's rules ask for any unit; check that only the new cases changed (and say so if another did).
- [ ] **Step 2:** `SQLSOURCE_UPDATE_TEMPLATER_CORPUS=1 dotnet test tests/SqlSource.Tests --filter "FullyQualifiedName~TemplatingCorpusTests"`.
- [ ] **Step 3: Run** `DescriberFixtureTests` and the family's `FixtureCasesTests`; expect PASS.
- [ ] **Step 4: Commit** `test: record an INSERT of NULL into a NOT NULL column on both engines`.

### Task 9: Documents

**Files:**
- Modify: `docs/architecture/mysql-describer.md` ("Errors": the map, the engine-only rows, the handshake; new "Events and the driver's log": the events, the decisions, the allowlist, a data source per session; drop "`DecisionEvents` are none"), `docs/architecture/sqlserver-describer.md` (`CertificateRefused` is `ConnectionTexts`'), `src/SqlSource.Tool/Describing/MySql/AGENTS.md` (rules: text and id by number, never the message; a number of one engine alone is a row of the flavour; a format naming an account has a fixed text; the driver logs only through the data source's factory and its allowlist, never `MySqlConnectorLogManager.Provider`; a new `MySqlConnector` reads the allowlist again beside `PreparedMetadata.WrittenFor`), `docs/tech-debt/TD-0034-redaction-of-a-describers-text-has-holes.md` (the spec's three additions), `docs/superpowers/specs/2026-12-03-mysql-mariadb/verified-findings.md` (a section "Errors a describe meets, 2-4" with the measurements above and the formats read), the outline's units table (2-4 `done`, with: no `1295` routing and no `catalog` step, since 2-3 and 2-1 had not merged), `tests/DatabaseTests/MySql/README.md` and `MariaDb/README.md` if a procedure changed.
- [ ] **Step 1:** Write them; check `AgentsFileTests` limits (80 words a rule, 8 KB a file).
- [ ] **Step 2:** `./format.sh`, then `./pre-commit-validation.sh`; expect PASS.
- [ ] **Step 3: Commit** `docs: the family's errors, events and driver log`.

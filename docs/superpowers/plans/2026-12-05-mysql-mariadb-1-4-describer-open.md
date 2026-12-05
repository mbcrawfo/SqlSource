# 1-4: the describer's connection and open — implementation plan

> **For agentic workers:** the spec is [the 1-4 design](../specs/2026-12-03-mysql-mariadb-1-4-describer-connection-and-open-design.md).  Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `MySqlFamilyDescriber` exists in `SqlSource.Tool.Describing.MySql`, registered for `mysql` and `mariadb`.  It opens a session on either engine through one recorded call, `open`, refuses a server of the other engine, the one unsafe pairing of `NoBackslashEscapes`, and a server below the floor, answers a failure to connect with a number and a fixed text, and gives the run the parts of a connection string to remove.  It describes nothing yet.

**Architecture:** the SQL Server describer is the model: a describer that delegates to a connection and a session, a `live` class whose functions answer each call through `AnswerAsync`, a `ConnectionErrors` that keeps a number and replaces the text, and an opening that `DescriberSession.OpenAsync` follows.  What differs between the engines is a member of `MySqlFlavour`, a record with two instances.

## What merged differs from the spec

- **The ids.**  `SQLSRC200` to `SQLSRC299` are taken (`src/SqlSource/Diagnostics/AGENTS.md`), so the two new diagnostics are `SQLSRC300` (`ServerIsAnotherEngine`) and `SQLSRC301` (`NoBackslashEscapesWithoutTheMode`).  `ToolDiagnosticsTests.All_Ids_AreFrom200` holds only the lower bound.
- **The version the registry holds is not `VERSION()` on MySQL.**  By the owner's ruling on 1-3b, `EngineImage.MySql.VersionSql` is `@@version_with_update`, so the registry records `9.7.4.1` and `8.4.13.1`, while the describer reads `VERSION()`, `9.7.4`, as the spec says.  The database test compares the session's version with `SELECT VERSION()` asked of the same server, not with the registry.
- **Registration and the tests that add a MySQL describer of their own.**  `BundleReplayTests.WithMySql` adds an `UnaskedDescriber(SqlDialect.MySql)` to `ToolHost.CreateDescribers().All`, which the registry refuses once MySQL's describer is there: it takes the released describers but MySQL's.  `DescriberTests.CreateDescribers_EveryDescribableDialect_HasOneDescriber` compares the registry with `SqlDescribableDialects.All(UnreleasedEngines.Off)`; it compares with `All(new UnreleasedEngines(true))`, every dialect the switch can make describable.
- **The tool's describer tests are in `tests/SqlSource.Tool.Tests/Describing/MySql/`**, and its script, `MySqlFamilyScript`, beside `SqlServerScript` at the project's root.

## Names this plan settles

- `MySqlFamilySetting(string Name, string Value)`; the names of the three settings are `sql_mode`, `GLOBAL.sql_mode` and `collation_connection`, in that order.
- `MySqlFamilyServerError(int Number, string? SqlState, string Message)`.
- `MySqlFamilyOpenAnswer(string? Version, string? DriverVersion, IReadOnlyList<MySqlFamilySetting>? Settings, string? Database, bool? NoBackslashEscapes, MySqlFamilyServerError? Error)`.
- `ConnectionErrors.LoginRefused`, `UnknownDatabase`, `UnreachablePrefix`, `UnreadableConnectionString`; `TextAtOpen(int)`, `AtOpen(MySqlException)`, `Own(string)`.
- `MySqlFamilyErrors.Open`, `WrongServer`, `NoBackslashEscapes`, `VersionNotSupported`, `ServerLines`, with `OpenHelp`.
- `MySqlFamilyConnection.Read`, `SecretsOf`, `RewriteOf`, `DriverVersion`, `OwnCommandAsync`, and the nested `UnusableException`.
- The database tests: `tests/DatabaseTests/MySqlFamily/Describer/SessionTests.cs`, with a `Sessions` helper beside it.

## Tasks

### Task 1: the two diagnostics

**Files:** `src/SqlSource/Diagnostics/ToolDiagnostics.cs`, `src/SqlSource/AnalyzerReleases.Unshipped.md`, `tests/SqlSource.Repository/DarkEngines.cs`, `tests/SqlSource.Tests/Diagnostics/ToolDiagnosticsTests.cs`, `src/SqlSource/Diagnostics/AGENTS.md` (the taken range).

- [ ] Tests first: each descriptor's id, title, message format with its arguments, error severity, not configurable.
- [ ] `SQLSRC300` "Server is another database engine", message "The database '{0}' runs {1} {2}, and its queries are in the dialect '{3}'"; `SQLSRC301` "Connection string sets NoBackslashEscapes on a server without the mode", message "The connection of the database '{0}' sets NoBackslashEscapes, and the server's sql_mode lacks NO_BACKSLASH_ESCAPES".  Both in `All`, in `AnalyzerReleases.Unshipped.md` under `### New Rules`, and in `DarkEngines.Diagnostics`, so `site/` does not change.
- [ ] Run `tests/SqlSource.Tests` (the `Diagnostics` classes) and `tests/SqlSource.Repository.Tests` (`DiagnosticsDocumentTests`).

### Task 2: the driver, the flavour and the connection

**Files:** `src/SqlSource.Tool/SqlSource.Tool.csproj` (`MySqlConnector`), the lock files that restore changes, `tools/check-package.sh` (`TOOL_REQUIRED` and head comment), `.editorconfig` (`CA2100` for `MySqlFamilyConnection.cs`); create `src/SqlSource.Tool/Describing/MySql/MySqlFlavour.cs`, `MySqlFamilyConnection.cs`; tests `tests/SqlSource.Tool.Tests/Describing/MySql/MySqlFlavourTests.cs`, `MySqlFamilyConnectionTests.cs`.

- [ ] Tests first.  `MySqlFlavour.Of` for both dialects and a third refused; `OfServer` for each version of the findings' table, the handshake's `5.5.5-10.11.20-MariaDB-ubu2204` included, a lower-case `mariadb`, and a version with no mark (MySQL).  `SecretsOf` for `Password`, `pwd`, `CertificatePassword`, `certificate password`, neither, and a value the builder cannot read; `RewriteOf` of a value that says `IgnorePrepare=true` holds `Ignore Prepare=False`, and of one the builder cannot read is null; `ToString` holds no part of the value.  An own command that holds a value and is not prepared throws on execute, with no server.
- [ ] `MySqlFlavour` as the spec's record.  `MySqlFamilyConnection` as the spec's "The connection" and "The describer's own commands": one `MySqlConnection` opened by the first call that needs it, `UnusableException` of `UnreadableConnectionString` for a value it cannot read, and `MySqlFamilyOwnCommand` that shows `ExecuteReaderAsync` alone, prepared when it carries a value, throwing before it sends anything when it holds a value unprepared.
- [ ] `dotnet restore --force-evaluate` where the tool's references change; `tools/check-package.sh` passes and fails a package without `MySqlConnector.dll`; `tools/check-tool-install.sh` passes (the risk of the driver's newer dependencies).

### Task 3: the call, the errors and the session

**Files:** create `src/SqlSource.Tool/Describing/MySql/MySqlFamilyCallNames.cs`, `MySqlFamilyCalls.cs`, `MySqlFamilyLive.cs`, `MySqlFamilyErrors.cs`, `ConnectionErrors.cs`, `MySqlFamilySession.cs`, `MySqlFamilyDescriber.cs`; tests `tests/SqlSource.Tool.Tests/MySqlFamilyScript.cs`, `Describing/MySql/MySqlFamilyDescriberTests.cs`, `MySqlFamilySessionTests.cs`, `ConnectionErrorsTests.cs`.

- [ ] Tests first, by replay over `MySqlFamilyScript`, each over both engines where it can: each engine opens with its version, driver and three settings; each wrong pairing is `SQLSRC300` with its arguments, message and help, and MariaDB `10.6.18-MariaDB` under a `mysql` file too; `8.0.36` and `10.6.18-MariaDB` are `SQLSRC235` with the floor's text; `8.4.0` and `10.11.2-MariaDB` open; an error is `SQLSRC224` with its line; the escapes: the option with the session's mode absent, and with the global mode absent, are `SQLSRC301` with a help that says to remove the option, the option with both present opens, and the default string opens with the modes present or absent.  `TextAtOpen` for each row; a server line with and without a SQLSTATE and one of the describer's own.  `DescribeAsync` throws naming `1-5b`.  The describer's dialect, a third dialect refused, `DecisionEvents` empty.
- [ ] The records, the `live` function of `open` (`SET SESSION lock_wait_timeout = 30`, then the one `SELECT`), `AnswerAsync`, `ConnectionErrors`, `MySqlFamilyErrors` and the opening in the spec's order: error, wrong server, escapes, floor.
- [ ] Run the tool's tests of `Describing/`.

### Task 4: registration

**Files:** `src/SqlSource.Tool/ToolHost.cs`; `tests/SqlSource.Tool.Tests/Describing/Describers/DescriberTests.cs`, `Bundles/BundleReplayTests.cs`, and any test that adds a describer of the family to the released ones; a registration test.

- [ ] Tests first: the registry finds the describer of each dialect; `CallRecordTests` holds the two records of `open`; with the switch off, a run over a `mysql` file under `Models` with the released describers reports what it does today and opens no session.
- [ ] `ToolHost.CreateDescribers()` gains `new MySqlFamilyDescriber(SqlDialect.MySql)` and `new MySqlFamilyDescriber(SqlDialect.MariaDb)`.
- [ ] Run `tests/SqlSource.Tool.Tests` whole.

### Task 5: fixtures, the database tests and the scripts

**Files:** create `tests/SqlSource.Tool.Tests/Fixtures/Describers/{mysql,mariadb}/{schema.sql,revision.json}`; `tests/DatabaseTests/TestHarness/DescriberFixtures.cs`, `tests/DatabaseTests/MySql/MySqlDatabases.cs`, `tests/DatabaseTests/MariaDb/MariaDbDatabases.cs`; create `tests/DatabaseTests/MySqlFamily/Describer/{SessionTests,Sessions}.cs`; `tools/record-fixtures.sh`, `tools/test-scopes.txt`, `.claude/skills/reviewing-test-quality/scopes.txt`, the templater's corpus.

- [ ] The schema of the spec, the same text in both folders; `revision.json` `{ "revision": 1, "cases": {} }`; `DescriberFixtures.MySql` and `.MariaDb`; each fixture builds `fixtures` from its schema.
- [ ] The database tests, linked into both projects, on default and floor: a session opens with `VERSION()` and its three settings, read from the server; the other dialect's describer is refused with `SQLSRC300`; `NoBackslashEscapes=true` is refused with `SQLSRC301`; a wrong password, a missing database and a port where nothing listens are `SQLSRC224` with the lines of the table and no part of the value; a cancelled token is a cancellation.
- [ ] `record-fixtures.sh` rows `mysql` and `mariadb`, and "nothing to record" for an engine with no case; the scope lines of the spec; the test review's block, counted by one run of `tools/mutation-test.sh`, and the filter of `tool-describing`; the corpus written again with `SQLSOURCE_UPDATE_TEMPLATER_CORPUS=1`.
- [ ] Run both family projects on the default and floor images, then MariaDB 11.4 and 11.8; `DescriberRevisionGuardTests`, `TestScopesFileTests`, `SkillDataTests`.

### Task 6: documents

- [ ] `docs/architecture/tool.md` "The host" (four describers, why the family's are registered whatever the switch, the family's connection and `open`, the driver in the package) and "Adding a describer" if a step reads wrong; `docs/architecture/AGENTS.md`'s row of `src/SqlSource.Tool/Describing/MySql`.
- [ ] `tools/README.md`, `tools/AGENTS.md`, the head comments of `check-package.sh` and `record-fixtures.sh`.
- [ ] `tests/DatabaseTests/MySql/README.md` and `MariaDb/README.md`: "The fixtures"; the fixtures rule of `src/SqlSource.Tool/Describing/AGENTS.md` links them.
- [ ] The outline: a row of "Stubbed arms" for `MySqlFamilySession.DescribeAsync`, filled by 1-5b; the units table's row of 1-4 `done`, with what merged differs.

# MySQL and MariaDB support - epic outline

**2026-12-03.  Open.**  This outline is kept current until the epic closes.  A sub-phase that changes the plan updates it, and its phase's document, in the same pull request.

This is the outline of an epic that adds MySQL and MariaDB as the third and fourth databases SqlSource describes and generates code for.  It records what the owner decided, the design, and the sub-phases that deliver it.  Each phase has a document under [`2026-12-03-mysql-mariadb/`](2026-12-03-mysql-mariadb/) with a brief for each of its sub-phases: what must be true when it is done.  **Each sub-phase of phases 0, 1 and 2 also has a spec of its own**, linked from [The units](#the-units), written from the code and ready for an implementation plan; phase 2's were written on 2026-12-12, from the code as phase 1 left it and, for a unit that builds on another of the phase, as that unit's spec leaves it.  **The sub-phases of phases 3 to 6 have briefs only.**  The owner writes each of those phases' specs before the phase starts, from the findings and from what the earlier phases built; a brief alone is not taken to a plan.  The [audit](2026-12-03-mysql-mariadb/audit.md) lists every place in the repository that assumes two engines.

**Words used here.**  *The family* is MySQL and MariaDB together.  *The research* is `docs/research/additional-databases/mysql-and-mariadb.md`, a snapshot of 2026-11-29.  *The findings* is `2026-12-03-mysql-mariadb/verified-findings.md`, which sub-phases 0-1a, 0-1b and 0-1c write and which wins where it differs from the research.  *Dark* means present in the code and off for every user.  *The flavour* is `MySqlFlavour`, the one record that holds what differs between the two engines.

## Intent

SqlSource describes queries and generates code for PostgreSQL and SQL Server.  MySQL and MariaDB are next by use among .NET developers, and the research found both feasible through one describer.  The owner wants both supported as fully as the engines allow: every feature the two existing databases have, and the same level of testing.

The code grew up with two engines, and some of it still answers "SQL Server, or else PostgreSQL".  A third engine would get the wrong answer in those places with nothing failing.  So the epic starts by finding and closing them, and by making room in local validation and CI for four engines.

## Goals

- A `mysql` or `mariadb` file can have every output the other databases' files can, with every feature of query methods, models, repositories, parameters, list parameters, collection methods, type overrides, converters, the Json, NodaTime and NetTopologySuite libraries, bundles, and `describe --check`.
- The describer answers with the research's parity tier: parameter types inferred from context on both engines, MariaDB's `RETURNING`, both nullability gates, and proofs that narrow over-nullable columns.
- No column is ever reported not null when a row can hold `NULL`.
- Each engine has what PostgreSQL and SQL Server have in tests: recorded fixtures, a describer suite, end-to-end suites, a realistic corpus with hand-written truth, a driver-floor project, golden files, sync-and-async and allocation tests at night, an example project, and five pages of the manual.
- Supported servers: MySQL 8.4 and later LTS lines, tested on 8.4 (floor) and 9.7 (default); MariaDB 10.11 and later LTS lines, tested on 10.11 (floor), 11.4 and 11.8 (nightly) and 12.3 (default).
- Adding a fifth engine later is a matter of following two recipes, with the build and the tests naming every place.
- `pre-commit-validation.sh` runs an engine's container tests only when the change can reach that engine.
- CI starts at most ten jobs at once in each workflow, and a pull request's run takes under 20 minutes.

## Non-goals

- MySQL 8.0, which reached its end of life, and MySQL's Innovation releases and MariaDB's rolling releases, which are not tested.
- `MySql.Data`, Oracle's driver.  It is refused with a diagnostic.
- Describing `CALL`, more than one statement, or more than one result set (D-0002 and D-0006 cover them for the other engines).
- MySQL user variables as anything but what they are today: `@x` is a parameter unless a `-- variable:` marker names it.
- A reading of `EXPLAIN` plans.  MariaDB's `EXPLAIN` runs functions with side effects, and MySQL has two plan formats between its floor and its default.
- A protocol client of the describer's own, and requesting MariaDB's extended type information.
- SQLite and Oracle, the research's other engines.
- Skipping an engine's tests in CI when a change cannot reach it, and splitting one test project across runners.

## Anti-goals

- **A release in which MySQL or MariaDB half works.**  Until launch, a `mysql` or `mariadb` file behaves exactly as it does today.
- **A statement of a user's `.sql` file running during a describe.**
- **An `if (mariadb)` outside the flavour**, or a new "this engine, or else that one".
- **Tests added to match a count.**  Parity is of behaviours tested, and each test earns its place.
- **A manual that says something is coming.**  Nothing a user reads mentions the family before launch.
- **A research finding built on without being measured again.**

## Constraints

- Root `AGENTS.md`: every commit passes `./pre-commit-validation.sh`; deferred work and tech debt are recorded in the pull request that creates them; minor review findings are not deferred; documents change with the code.
- A sidecar's `engine` is its dialect's canonical name, and one describable dialect is one `DatabaseEngine`.
- `MySqlConnector` keeps the prepare's metadata internal, so the describer reads it by reflection, pinned to the driver's version.
- The generator may read build properties only through the analyzer's options, and holds no mutable static state.
- `AGENTS.md` files are capped at 8,192 bytes, 16,384 at the root, which holds 14,573 today.
- The repository is public; GitHub's free plan runs 20 jobs at once across the account, and a pull request's run overlaps the push run after a merge.
- Feature work goes on in other branches while the epic runs.

## Approaches

Where the half-built engines live until launch:

- **A. On `main`, dark behind one switch (chosen).**  Every sub-phase merges to `main`.  One undocumented build property decides whether the two dialects are describable; the family's test projects turn it on.  Launch removes it.  *For*: whoever changes generated code or a describer records the family's golden files, fixtures and sidecars again in the same pull request, because the tests make them; the new CI layout and scopes serve all work at once.  *Against*: the switch is code to write, test and remove, and a release cut mid-epic carries dark code, `MySqlConnector` in the tool's package, and the two names in the sidecar schema.
- **B. Foundations on `main`, engines on an integration branch.**  No switch and nothing of the family in a release, but every change to generated code or a describer on `main` breaks the branch's recorded files, nightly does not run on it, and the final pull request is tens of thousands of lines.
- **C. Everything on an integration branch.**  Dropped: it also delays the fixes of phase 0, which are worth having now.

The owner chose A, because recorded files are most of this repository's test weight and B makes one branch absorb every change to them.

Within A, the engines are built as **a thin slice first, then widened** (the designer's call): phase 1 takes one plain `SELECT` through describe, sidecar, generated code and an end-to-end test on both engines, so that the reflection, the switch, the harness and the CI legs are proven before the bulk is written.  The alternative, each layer whole before the next, would find a problem of the pipeline only in phase 5.

## Decisions made with the owner

1. Parity means the research's parity tier, proofs included (the designer's reading of "as fully as possible", which the owner did not correct).
2. `main` stays releasable throughout; the family looks unsupported until launch.
3. Every pull request runs all four engines' database tests.  CI never skips an engine.
4. MySQL and MariaDB launch together, as one deliverable.
5. The floors are MySQL 8.4 and MariaDB 10.11.
6. At most ten jobs start together in each workflow.  CI may take longer than today's ten minutes.
7. A pull request's run takes at most 20 minutes.
8. Approach A.
9. A change to shared code starts every engine's container tests locally (2026-12-04).  1-3b measures what the two new legs cost on a developer's machine, and the owner looks at that number before deciding anything further.
10. The 20 minutes of decision 7 are a target, not a hard stop (2026-12-04).  It is judged on the mean of `main`'s runs; a single slow run may pass it and still succeed.  A job's timeout only guards against a hang.
11. A `CHAR(36)` column is `Guid` (2026-12-04), as the driver reads it.  A column of that type that holds other text needs `GuidFormat=None` in the connection string and an override to `string`; the manual says so.
12. A result column computed from a parameter is refused for now (2026-12-04).  How it is described is decided when 2-5's spec is written, from 0-1b's measurements.
13. Each of the family's three rules that reach every project takes the dark switch (2026-12-04): the parser's list-parameter rules, a settings file's type keys, and the driver's namespace.  Nothing a user of a mid-epic release sees changes before launch.
14. `SQLSRC243` is kept when 0-2 makes it unreachable (2026-12-04).  Retiring it is not part of this epic.
15. A describe waits at most 30 seconds on a lock (2026-12-04).  Nothing of the driver bounds a prepare that waits on a metadata lock, so `open` sets the session's `lock_wait_timeout` to 30, and 1205 is `NoAnswerInTime` (1-4, 1-5a; measured by 0-1a).
16. The driver's escaping is the `NoBackslashEscapes` option's alone (2026-12-04, measured by 0-1a).  The describer refuses the option when the session's mode at connect or the global mode lacks `NO_BACKSLASH_ESCAPES` (1-4), and nothing more: that a server with the mode needs the option, or every backslash of a string parameter is doubled, is a limit the manual states.
17. A result column computed from a parameter needs a cast (2026-12-12; closes open decision 1).  A use of a parameter in a select list is accepted only as the whole operand of `CAST(@p AS <type>)` or `CONVERT(@p, <type>)`; anything else there is refused, with the help to cast it (2-5).
18. A column whose select item casts a parameter to `SIGNED` or `UNSIGNED`, and that the prepare types as an integer, is `bigint` or `bigint unsigned` on both engines (2026-12-12): MariaDB's run gives `LONG` or `LONGLONG` by the value (2-5).  MariaDB's `INT`, `INTEGER` and `SIGNED INT` cast targets are `SIGNED` there and take the same rule (the review of the specs).
19. MySQL's string type for a parameter never votes (2026-12-12).  The server gives a use with no context and a use beside a string column the same longest `VARCHAR`, so a parameter compared with a string column takes its type from that column (2-6) or a declaration (2-5).
20. `lower_case_table_names` is a limit the manual states (2026-12-12): origins are recorded as the server reports them, and `describe --check` compares no name without case (2-1).
21. A view whose definition the describing user cannot read gives its columns no base origin, and counts as holding an outer join (2026-12-12; 2-1, 2-7).
22. On MariaDB a column with the column-level check `` json_valid(`<column>`) `` is `json`, whether declared `JSON` or `LONGTEXT` with that check (2026-12-12; 2-2).
23. On MariaDB a `JSON` column declared with a check of its own is `longtext`, a limit the manual states, with an override as the way out (2026-12-12; 2-2).
24. A versioned comment whose body the server runs is read as SQL by the describer's token reader, so every reader of phase 2 sees what the server runs, and a parameter inside such a body is refused (2026-12-12; 2-1, 2-3).  The shared lexer is unchanged.
25. The row count of `LIMIT` and `OFFSET` is `bigint`, a `long` in generated code, on both engines (2026-12-12; 2-6).
26. `COALESCE(` and `IFNULL(` do not make a block without `GROUP BY` possibly grouped, as `CAST(` and `CONVERT(` do not, each only as a bare, unqualified word: a qualified call may reach a stored aggregate of that name (2026-12-12, on the review of the specs; 2-11, 2-12).
27. No identifier of a view's definition reaches an event or a log: a later round of `catalog` writes how many names it asked, and the `origin` event writes `in view <schema.name>` for an alias of a definition (2026-12-12, on the review of the specs; 2-1, 2-9, 2-10b).

## The design

### Two engines, one implementation

As the research recommends, and for its reasons:

- **Generator.**  `DatabaseEngine` gains `MySql` and `MariaDb`.  They share one type map (`MySqlTypeMap`), one sidecar type (`MySqlType`, `$defs/mysqlType`), one driver probe, one binder and one row of capabilities; a row that differs takes the engine.  `MySqlConnector.` serves both, so `DriverEngineOf` returns a set of engines, and one repository may hold both engines' queries.
- **Tool.**  One `MySqlFamilyDescriber(SqlDialect)` in `SqlSource.Tool.Describing.MySql`, registered once per dialect.  Every difference is a member of `MySqlFlavour`, with a fixture on each engine.  One `MySqlFamilyRenaming` with a flavour parameter, and a vocabulary per engine.
- **Per engine**, because written in the engine's idiom or recorded on its server: fixtures, sidecars, golden files, realistic corpora, the database-test projects, the examples, the manual's folders, the images.

### How a query is described

The user's text reaches the server only through a server-side prepare (`MySqlCommand.Prepare()`), which executes nothing; the research's 18 canaries hold that, and 2-9 makes them tests.  Never `CommandBehavior.SchemaOnly`, which runs the statement, and never `EXPLAIN`.  The prepare gives each column's wire type, flags and origin, and on MySQL a coarse type for each parameter.  The catalog gives a base column's exact type.  Around that:

- **Parameter types**, in order: a `-- param:` declaration; the parameter's context, the type it is cast to (2-5) or the column it stands beside, where the column is the whole operand (2-6); the server's inference (MySQL), whose category the context may narrow and not override, and whose string type never votes (decision 19); a failure that asks for a declaration.
- **A result column computed from a parameter needs a cast** (decisions 17 and 18).  The describer prepares with `?` and generated code runs with the driver's literal, and the server types the two differently (measured by the review of 2026-12-04 and by 0-1b); a cast gives one C# type at the prepare and at every run.  1-5b refuses every such column; 2-5 accepts a cast parameter.
- **The describer's own SQL never carries the user's text as text.**  A name it looks up may come from the user's SQL, so every command of its own that carries a value is prepared, no SQL is built from a name, and the one pairing in which the driver cannot be trusted to quote a value, `NoBackslashEscapes=true` in the connection string against a session or a global mode without that mode, is refused at open (1-4, 1-5a, 2-9).  The driver's escaping is the option's alone, for the connection's life: it never follows the session's mode (the findings).  With the option absent no value can end its string, and on a session that has the mode a backslash of an unprepared value arrives doubled.
- **Nullability**: the server's flag, widened by the outer-join gate on both engines and the `ROLLUP` gate on MariaDB, then narrowed by proofs from the text that can only undo a widening or prove a class that 0-1c tried and failed to make `NULL`.  The gate reads every spelling of an outer join, finds the views a statement reads from its text and not from origins, and trusts an origin only by the rules of 2-1: the review showed that an alias named like a table, a view inside a derived table and `LEFT OUTER JOIN` each got past the gate as first written.
- **Checks**: one statement; no utility statement; the driver's parameter names equal the lexer's; the file's dialect options equal the server's SQL mode; the server runs exactly the versioned comments the lexer read as SQL; the server is the file's engine and at or above its floor.

### Names without a schema

A MySQL or MariaDB schema is a database, and a database's name differs between a developer's machine, CI and production.  So a column's origin, and the table match, record a null schema for a table of the session's current database and the database's name for a table of any other (2-1).  A committed sidecar then passes `describe --check` wherever the same schema is loaded.  A table-named model of such a table gets the bare name (3-8), and a `columnTypes` key for it is `table.column` (3-1b).

### The dark switch

- One MSBuild property, `SqlSourceUnreleasedEngines`, off unless `true`.  The generator reads it as a compiler-visible property; the tool reads it from the project, and for a command with no project from the environment variable `SQLSOURCE_UNRELEASED_ENGINES`.
- It decides whether `SqlDescribableDialects` counts `mysql` and `mariadb`.  Off, every path is today's, including `EngineOf` giving PostgreSQL's key rules to a `mysql` file's type-override marker.
- **Three rules apply to every file or project, whatever its dialect, and are outside that gate**: the family's list-parameter rules, read by the parser (3-2); its type keys, read from every settings file (3-1b); and its driver's namespace, checked on every repository (3-5).  The owner decided that each takes the switch (decision 13), so the switch is read at these three places as well as at the gates above, and 6-5 removes all of them.
- Test projects and scripts turn it on.  No document a user reads names it.
- `DarkEngines`, a test-support list, exempts the two engines and their diagnostics from the tests that tie the manual to the code.
- An arm that 1-1b cannot fill is listed in [Stubbed arms](#stubbed-arms).  Where the switch runs for every engine in every build it is inert, answering "this engine has none"; elsewhere it throws and names the unit that fills it.
- The switch is read at gates, not in arms: the generator's parse, the tool's plan, and the replay of a bundle that has no project.  Everything after a gate reads the answer the gate left.
- **Off holds for a hand-written sidecar too.**  A sidecar is read whatever its file's dialect, so an entry someone wrote by hand with the engine `mysql` could otherwise gain a warning or a different status.  The revision (1-1b) and the sidecar reader (1-2) take the switch for that reason, and the `unreleased-off` golden cases of 1-1a hold such a sidecar.
- Both engines' describer revisions stay at 1 while dark.  A sub-phase that changes an entry records the family's fixtures and sidecars again and raises nothing, since no user has an entry to go stale; the engines launch at revision 1.
- 6-5 deletes the switch, the list and every read of them, and a test then fails if either name is left.

What a mid-epic release carries, which the owner accepted with approach A: dark code in both packages, `MySqlConnector` in the tool's package, and `mysql` and `mariadb` in the sidecar schema's `engine` list.

**Two channels are not tied to a release**, and the plan covers each:

- **The JSON schemas are served from `main`**, so a change to `schemas/` reaches every user's editor when it merges, whatever version they have installed.  A dark unit that adds a value there (a `typeSource`, a `nullableSource`, the `mysqlType` definition) describes it without naming a release or a plan, and the owner knows the schema is live at merge.
- **A release's notes are generated from pull request titles.**  1-1a adds `.github/release.yml`, which leaves out pull requests labelled `unreleased-engines`; every pull request of the epic from 1-1a on carries the label, and the pull requests of phase 0 have titles that name no engine.  The exclusion stays until the launch release is published, since that release's notes are generated when it is cut and would otherwise list every labelled pull request: 6-5 writes the launch note and hands it to the owner, who removes the exclusion and the label's rule after that release ([phase 6](2026-12-03-mysql-mariadb/phase-6-launch.md)).

### Local validation

`tools/test-scopes.txt` declares engines and maps a path to `none`, `all` or a list of engines (0-5).  No match is `all`.  A file is one engine's when its name or folder carries the engine's name and it is that engine's code alone; the family's shared code is `mysql,mariadb`.  The guards that exist (a container project's inputs must have a scope that runs it; a project refuses to read a path its scope would skip) hold for any set.

### CI

Jobs that start together, after 1-3b:

| `build.yml` | Holds |
|----|----|
| `checks` | lint, site, templater |
| `format` | both halves |
| `package` | as today |
| `test (generator)`, `test (tool)` | as today |
| `test (postgres)`, `test (sqlserver)`, `test (mysql)`, `test (mariadb)` | the engine's default image with coverage, its driver-floor project, then its floor image |

Nine jobs, then `coverage` and the `ci` gate.  `nightly.yml`: Windows and macOS tests and packages (four), one Linux job for the Roslyn floor and the newest sqlfluff, and one job per engine for its in-between images, allocation tests and sync-and-async project.  That is eight from 1-3b, which adds MariaDB's, and nine from 5-10a, which creates MySQL's: MySQL has no in-between image, so it has nothing to run at night before then.

- Today's longest jobs are the generator leg and, once it holds its floor, SQL Server's.  The ceiling is 20 minutes.  0-6's spec gives the expected time of each job, as a mean and a worst, from thirty real runs.
- **Times are means, not single runs, and they are read on `main`.**  The generator leg takes 6.7 to 12.9 minutes on unchanged code, so one run before and one after shows nothing under about three minutes.  The implementation manager merges at a pull request's first green run, so a unit reports that one run's times, and the comparison is made afterwards: the mean and the worst of the last ten green runs of `main` before the merge against those after it, read with `gh` as 0-6's spec writes it, by the manager when it reads the nightly.  Three units hold for a five-run comparison before they merge, because CI's shape is their subject: 0-6, 1-3b and 3-9.
- **The generator leg is the one that grows**: two more engines' golden files and unit tests land in `SqlSource.Tests`.  3-9 measures it.  If its mean passes 14 minutes the owner chooses between accepting it, moving the golden corpus's second compile to nightly, and a tenth job.
- **One spare job cannot relieve two legs.**  Nine of ten jobs are used once the family joins, a database job runs its default and its floor image in turn, so a second of suite costs two, and splitting a project across runners is a non-goal.  So the projection comes early: 1-3b gives each family job's fixed costs (build, pull, start), and 1-6 its seconds per test and its projected time at the other engines' test counts, and the owner rules on the ceiling before phase 2 starts ([Open decisions](#open-decisions)).
- **A stalled image pull should not decide a run.**  Four of 120 pulls stalled, one for almost eleven minutes.  Each pull step has a step timeout (0-6).  That removes the common stall, not every one: the tests pull again on demand, and a second stall still fails the job.
- **The ceiling is a target, judged on means.**  The owner ruled that a slow run may pass 20 minutes and still succeed.  A job of `build.yml` has a timeout only to stop a hang, well above the ceiling (0-6 sets it).  What holds the ceiling is the measure above: when the mean of a database job on `main` passes 12 minutes, or the generator leg's passes 14, or the mean run passes 17, the manager files it for the owner before it opens another gate.
- A database job whose mean passes 12 minutes goes to the owner before the pull request merges.
- Every sub-phase that adds tests to a CI job gives the job's time before and after, by that measure.  A sub-phase that adds generator tests gives the nightly Windows and Roslyn-floor jobs' times too: `RoslynFloor` compiles the generator's tests a second time, and the Windows job runs both, against a 45-minute timeout.

### Limits the manual states

Decided in phases 2 and 3, written for users in phase 6:

- `@x` is a parameter; a user variable needs a `-- variable:` marker, and `SELECT ... INTO @var` cannot be written.
- `CALL`, utility statements and more than one statement are not described.
- A parameter inside a versioned comment is refused, and a file with a versioned comment that the server would run needs a `version=` option that says so (2-3).
- A parameter in a select list must be cast: `CAST(@p AS <type>)` (decision 17).
- On MySQL, a parameter compared with a string column takes its type from the column, or needs a `-- param:` declaration where no column stands beside it (decision 19).
- A table of another database is named with its database in the SQL, in a `columnTypes` key and in a model's default name.
- On MariaDB, a parameter that stands beside no column needs a `-- param:` declaration.
- A column of a view, derived table or CTE in a statement with an outer join may be reported nullable when it is not; a view whose definition the describing user cannot read counts as holding an outer join.
- `DECIMAL` wider than 28 digits overflows `decimal`, or, for a value in range with more significant digits than `decimal` holds, is rounded with no error; override it to `MySqlDecimal`.  It does not read as `string`.
- `TINYINT(1)` is `bool`, `BIT(n)` is `ulong`, `TIME` is `TimeSpan`.  A `CHAR(36)` column reads as `Guid`; one that holds other text needs `GuidFormat=None` in the connection string and an override to `string`; `BINARY(16)` depends on the connection string's `GuidFormat`, and so, before `MySqlConnector` 3.0.0, does `VARBINARY(16)`.  A `Guid` parameter is refused by a `BINARY(16)` column unless the connection string sets `GuidFormat` to `Binary16`, `TimeSwapBinary16` or `LittleEndianBinary16`, or `OldGuids=true`; each of those stores it in its own byte order, and refuses a `Guid` into a `CHAR(36)` column or stores it as text that no longer reads as a `Guid`.  Under `TimeSwapBinary16`, `LittleEndianBinary16` or `OldGuids=true`, a `Guid` parameter into a MariaDB `UUID` column is stored as a different UUID, with no error.  A `TINYINT(1)` overridden to `sbyte` reads any non-zero value as 1 unless the connection string sets `TreatTinyAsBoolean=false`.
- A zero date throws at read unless the connection string sets `ConvertZeroDateTime=true`, which reads it as `0001-01-01`; under `AllowZeroDateTime=true` it reads only as `MySqlDateTime`.  MariaDB stores one under its default mode, MySQL only under a looser one.
- On MariaDB, an expression of type `INET4` or `INET6` is a string, and `UUID()` reads as `Guid`.  A column of those types has its own type when read from its table, and loses it when read through a CTE or an aliased view, as an `ENUM` loses its labels there.
- On MariaDB, a `JSON` column declared with a `CHECK` of its own reads as `longtext`; override it to the JSON type (decision 23).
- A column read through a CTE or a derived table whose inner `FROM` aliases its table, on MySQL, has no origin, so an `ENUM` or `SET` column read so loses its labels, as an expression does.
- **`NoBackslashEscapes=true` in a connection string is unsafe unless the server's mode has it, for every session and for good.**  Generated code sends values unprepared, and on any session without the mode a string parameter can end its own literal: one whose mode is dropped later by `SET SESSION`, by `init_connect`, or by a pool's reset to a global mode without it.  The manual says never to set the option to match a describe refusal: remove it.
- **A server whose `sql_mode` holds `NO_BACKSLASH_ESCAPES` for every session needs `NoBackslashEscapes=true` in the connection string**, or every backslash of a string parameter is doubled (0-1a; decision 16).
- A file with a `-- variable:` marker needs `AllowUserVariables=true` in the connection string at run time, and a parameter of the variable's name takes the variable's place.
- A list or a batch past the server's `max_allowed_packet` fails with a broken connection, not a clean error, and writes nothing; the connection may still say `Open` until its next command fails.
- A method that runs its own transaction leaves the session's isolation level as it found it, by restoring it; the level it runs at when none is given is the session's, not the driver's REPEATABLE READ (3-3).
- For SRID 4326, a point's X is longitude on MySQL as NetTopologySuite reads it, which is the reverse of what `ST_AsText` shows there; MariaDB stores as given.
- A `double` or `float` parameter cannot be NaN or infinite.
- An `Instant` over `TIMESTAMP` is right only when the session's time zone is UTC.  A `DateTime` parameter is stored as its clock whatever its `Kind`, so a `Local` one is off by the client's offset.
- A failed collection method stops at its first error, unless the session prepared its text before; a batch is bounded by `max_allowed_packet`.
- MySQL has no `RETURNING`, so a query cannot insert a row and return its generated key ([Open decisions](#open-decisions)).
- A row count counts matched rows unless the connection string sets `UseAffectedRows=true`, and counts a row an upsert updated, or `REPLACE` replaced, as 2 (3-3).
- A sidecar described on a server with `lower_case_table_names` set may differ from one described where names keep their case (2-1).
- A MariaDB session in Oracle mode is refused.
- `MySql.Data` is not supported, and `MySqlConnector` has a lowest version.
- sqlfluff cannot lint a file under `ansi-quotes` or `no-backslash-escapes`.
- A `-- type-override:` key of a `mysql` or `mariadb` file is read by the family's rules from launch on.

These are limits of the engines, the driver or an accepted trade-off, so each gets a note in the manual and not a tech-debt item.  What SqlSource could do better and does not (an over-nullable class the proofs leave) is tech debt, recorded by the sub-phase that leaves it.

## Delivery

### How a sub-phase is done

1. **Read** this outline, the sub-phase's spec, its phase's document and the audit rows it names.  Find each place by its name; line numbers are of commit `4f58251a`.  A sub-phase with no spec does not start.
2. **Check that it still holds.**  A spec describes the code as it was read on 2026-12-03, and for a unit that builds on another, as that unit was expected to leave it.  If the code now differs so that a requirement no longer reads true, say so in the pull request and note it in the units table; do not apply a requirement the code no longer supports.
3. **Measure before you build.**  A requirement that rests on the research is checked in the findings.  If the findings do not cover it, measure it on the pinned images first and add it to the findings in the same pull request.
4. **Plan in the session.**  The spec is the design; the session writes its implementation plan from it, in `docs/superpowers/plans/`, and commits it with the work.  Where the spec is silent on a choice that matters, the session asks, through the manager, and does not decide alone.
5. **Build test-first**, with both engines in every test that can hold both.
6. **Record** fixtures, sidecars and golden files with the scripts, on both default images, never by hand.
7. **Update the documents** the change makes wrong, in the same pull request: `docs/architecture/`, the `AGENTS.md` of the folders touched, the READMEs of tests, tools and workflows, and this outline's tables.  Nothing under `site/`, `examples/` or the readmes before phase 6.  A change under `schemas/` is live for every user when it merges (see [The dark switch](#the-dark-switch)): its descriptions name no release and no plan.
8. **Record what is left**: deferred work in `docs/deferred`, known problems in `docs/tech-debt`, limits of the engines in "Limits the manual states" above.
9. **Validate and review** as root `AGENTS.md` says: `./pre-commit-validation.sh` before each commit, `branch-review:review` until clean before each push, the floor images after a change to a describer's tests.
10. **Open the pull request** with what the sub-phase's "Done when" asks for in its description and Auto-fix on.  The pull request itself sets the sub-phase's row to `done`, so the row is true once it merges.  Two pull requests that change neighbouring rows of a table here conflict when the second syncs; it keeps both.  From 1-1a on it carries the label `unreleased-engines`; before that its title names neither engine.

A sub-phase that finds it is more than one session's work stops and brings the owner a split, with the outline changed to match.  These say in advance where that is likely: 2-6, 2-10b, 5-1, 5-3, and 6-4.  The units of phases 0 and 1 that the first plan had too large are already split.

### Running it

Phases 0 and 1 are done.  Phase 2's specs are written, and it is ready once the owner has ruled on the CI ceiling ([Open decisions](#open-decisions), 5).  Each of phases 3 to 6 is ready once the owner has written its specs.  Phases 0 to 5 merge to `main` and are one or more runs of the implementation manager.  Phase 6 is a run of its own in integration-branch mode on `integration/mysql-mariadb-launch`, whose final pull request the owner merges by squash.

**Build side by side, land one at a time.**  `main`'s ruleset requires a branch to be up to date, so each merge makes every other open pull request stale: it syncs, validates, is reviewed again and runs its nine jobs again.  Three open pull requests and a merge start 36 jobs against the account's 20, and recorded files (golden files, fixtures, sidecars) are recorded again at each sync.  So the manager lands pull requests in turn, and the number in flight is two in phases 2 and 3, where the units share the session, the call records and the big generator files, and at most four elsewhere.  It is also bounded by Docker's memory: several sessions validating a shared change each start every engine's containers in one VM.

**The real width** is four chains in phase 0, two in phase 1 until 1-3b and then one line through the describer, about two in phases 2 and 3, and three or four in phase 5.

**The manager reads the nightly.**  The in-between MariaDB images, the Windows and macOS jobs and the Roslyn floor run only at night and are not a required check.  Before it opens a gate the manager reads the latest nightly run; a red night that the epic caused holds further merges until it is fixed.  A unit that adds or changes describer tests, from 1-4 on, runs MariaDB 11.4 and 11.8 locally before it asks to push.

**What waits on the owner, and how the manager holds it.**  The manager's merge bar has no line for "the owner's word", so each wait is a hold the manager sets at setup and a decision recorded in its notes:

- **0-1a**: held at setup; when its pull request is ready the manager files the pins as an item for the owner and releases the hold on the answer.  Until it merges, nine of phase 0 and 1's units cannot start (0-1b, 0-1c, 1-2, 1-3a, 1-3b, 1-4, 1-5a, 1-5b, 1-6); the other eleven can finish.
- **0-1b does not wait**: it merges when measured, with the driver's floor proposed.  The owner accepts the floor before 3-5 starts.
- **Before phase 2**: the owner rules on the CI ceiling from 1-6's projection ([Open decisions](#open-decisions)).
- **After a release cut mid-epic**, root `AGENTS.md` has every open pull request ask the owner for a version until `VersionPrefix` passes the new tag; the owner raises it once, on `main`.

**"Needs" starts a unit; "After" only orders its merge.**  The manager opens a unit when its "Needs" have merged and starts it at once whatever its "After" says.  So a unit that must read what another left before it plans has that unit under "Needs".

**The order units are registered in is the order they open.**  With a limit on units in flight, the manager opens the first units of the table whose needs are met.  Phase 0 is registered with the head of the longest chain first: 0-5, 0-2, 0-4a, 0-1a, then the rest in the table's order.

**Merge method.**  Units merge by merge commit, as the repository's pull requests do.  Phase 6's final pull request is squashed.

**The label.**  From 1-1a on, root `AGENTS.md` has a rule that every pull request of the epic carries `unreleased-engines`, which the manager's brief for a child takes from the repository's rules.  A pull request that merges before 1-1a names neither engine in its title.  A label added late still works: labels are read when a release's notes are generated.

**A red night.**  The manager has no event for the nightly, so reading it is a decision recorded in its notes at setup: before it opens a gate it reads the latest nightly run, and a red night that the epic caused becomes a card for a fix and holds further merges until the fix is in.

### The units

"Needs" is code the sub-phase builds on; "after" is an order that matters only at merge.  Sub-phases with no path between them may run side by side.

| Unit | Title | Needs | After | State |
|----|----|----|----|----|
| **Phase 0** | **[Foundations](2026-12-03-mysql-mariadb/phase-0-foundations.md)** | | | |
| [0-1a](2026-12-03-mysql-mariadb-0-1a-verify-describer-findings-design.md) | Verify the research: the pins, and what phase 1 rests on | | | done |
| [0-1b](2026-12-03-mysql-mariadb-0-1b-verify-generator-findings-design.md) | Verify the research: what generated code rests on | 0-1a | | done; `MySqlConnector` 2.5.0 proposed as the floor, for the owner before 3-5 |
| [0-1c](2026-12-03-mysql-mariadb-0-1c-verify-types-origins-nullability-design.md) | Verify the research: types, origins and nullability | 0-1a | | done |
| [0-2](2026-12-03-mysql-mariadb-0-2-sidecar-types-and-typing-design.md) | Generator: sidecar types and typing fail the build for a new engine | | | done |
| [0-3](2026-12-03-mysql-mariadb-0-3-engine-keyed-rules-design.md) | Generator: methods, converters, parsing and connections ask the engine | 0-2, 0-4a | | done |
| [0-4a](2026-12-03-mysql-mariadb-0-4a-dialect-options-reach-the-describer-design.md) | Tool: dialect options reach the describer | | | done; the renaming's tests read a backslash, not `"x"`, since the renamer and the token check read `"` by its opener (4-1) |
| [0-4b](2026-12-03-mysql-mariadb-0-4b-no-list-of-two-describers-design.md) | Tool: no list of two describers | 0-4a | | done |
| [0-5](2026-12-03-mysql-mariadb-0-5-validation-scopes-design.md) | Local validation: scopes that name any set of engines | | | done |
| [0-6](2026-12-03-mysql-mariadb-0-6-ci-ten-jobs-design.md) | CI: at most ten jobs at once | 0-5 | | done |
| [0-7a](2026-12-03-mysql-mariadb-0-7a-image-registry-design.md) | One registry of pinned images | 0-5, 0-6 | | done; `SupportedVersionsTests` names its map of rows `EngineRows`, since an analyzer refuses `Rows` beside `SupportedTable.Rows` |
| [0-7b](2026-12-03-mysql-mariadb-0-7b-agents-room-design.md) | Room in the `AGENTS.md` files | 0-2, 0-3, 0-4a, 0-4b, 0-5, 0-6 | | done; `src/SqlSource/AGENTS.md` also gave up the reason of its `System.Memory` rule, since the rules added before it were over 418 bytes |
| **Phase 1** | **[Dark engines and the thin slice](2026-12-03-mysql-mariadb/phase-1-thin-slice.md)** | | | |
| [1-1a](2026-12-03-mysql-mariadb-1-1a-dark-switch-design.md) | The dark switch | 0-2, 0-4a | | done |
| [1-1b](2026-12-03-mysql-mariadb-1-1b-engine-members-design.md) | The two engine members | 1-1a, 0-3, 0-4b | | done |
| [1-1c](2026-12-03-mysql-mariadb-1-1c-dark-guards-design.md) | The guards of the dark period | 1-1b | | done; `SupportedVersionsTests.ListedEngines` already walked the registry, so it passes over a held engine now |
| [1-2](2026-12-03-mysql-mariadb-1-2-generator-slice-design.md) | Generator slice: sidecar type, first map, probe, binder | 1-1b, 0-1b | | done |
| [1-3a](2026-12-03-mysql-mariadb-1-3a-harness-design.md) | The harness for the two engines | 0-1a, 0-7a | | done; no `AwaitingProjects`, since 1-1c's `DarkEngines` filter of `SupportedVersionsTests.ListedEngines` merged first; MariaDB's container takes `--defaults-file=/etc/mysql/mariadb.cnf`, since the module writes over the server's `my.cnf` |
| [1-3b](2026-12-03-mysql-mariadb-1-3b-projects-and-ci-design.md) | The two database-test projects and their CI legs | 1-3a, 1-1a, 0-5, 0-6 | | done; `SupportedVersionsTests.ListedEngines` already had 1-1c's `DarkEngines` filter, so it is unchanged; each fixture gives its engine's `EngineImage` row as `Images` beside `Dialect`, since the harness keeps its own `private protected`; by the owner's rulings on its review, MySQL's `VersionSql` is `@@version_with_update`, so the registry holds `9.7.4.1` and `8.4.13.1` and the check holds a server to its hotfix, and the test review slices `tests/DatabaseTests/MySqlFamily/` and credits it the times of a project whose `Compile` glob includes it |
| [1-4](2026-12-03-mysql-mariadb-1-4-describer-connection-and-open-design.md) | Describer: connection and open | 1-1b, 1-1c, 1-3b, 0-4b, 0-1a | | done; its diagnostics are `SQLSRC300` and `SQLSRC301`, since `SQLSRC200` to `SQLSRC299` were taken; the session's version is `VERSION()`, so its database test compares it with that and not with the registry, which holds MySQL's `@@version_with_update` |
| [1-5a](2026-12-03-mysql-mariadb-1-5a-prepare-and-its-metadata-design.md) | Describer: prepare, and its metadata | 1-4 | | done; the session now takes the run's log, which 1-4's did not, to write the `prepare` event; the driver's map of prepared texts is emptied by the private `ServerSession.ClearPreparedStatements` after each reset (owner, Q1), which also sets `SET NAMES utf8mb4` again, since MySQL's reset puts back the server's global character set, and `open` reads `collation_connection` after its reset (owner, R1-F1); a `1045` at prepare has a fixed text too (owner, R1-F11) |
| [1-5b](2026-12-03-mysql-mariadb-1-5b-describe-a-plain-select-design.md) | Describer: a plain `SELECT` | 1-5a, 1-2, 0-1c | | done; the fixtures' version test reads the registry through each fixture's `SessionVersionOf`, since a session records `VERSION()` and the registry MySQL's `@@version_with_update`, and the fixture's engine member is `EngineName`, since the harness has an `Engine` of its own |
| [1-6](2026-12-03-mysql-mariadb-1-6-end-to-end-slice-design.md) | End to end: describe, build, run | 1-5b | | done; the projects' settings files leave the input models' suffix at its default, so the tests name `GetAccountParams` where the spec says `GetAccountArgs`, and each fixture gives `CheckTests` its project file as `Project` |
| **Phase 2** | **[The describer](2026-12-03-mysql-mariadb/phase-2-describer.md)** | | | |
| [2-1](2026-12-03-mysql-mariadb-2-1-origins-and-the-catalog-design.md) | Origins and the catalog | 1-6, 0-1c | 0-7b | |
| [2-2](2026-12-03-mysql-mariadb-2-2-types-design.md) | Types | 2-1 | | |
| [2-3](2026-12-03-mysql-mariadb-2-3-statement-checks-design.md) | Statement checks | 1-6 | 0-7b | |
| [2-4](2026-12-03-mysql-mariadb-2-4-errors-events-and-driver-logging-design.md) | Errors, events and driver logging | 1-6 | 0-7b | done; 2-1 and 2-3 had not merged, so `Decisions` is empty, `1295` keeps the server's message at `SQLSRC225` and no `catalog` step is mapped: whichever of 2-1 and 2-3 merges after it adds them; MariaDB 12.3's dropped definer is `1446`, a row of its flavour; a `SocketException` under a call is the lost connection |
| [2-5](2026-12-03-mysql-mariadb-2-5-parameter-types-from-declarations-and-the-server-design.md) | Parameter types from declarations, casts and the server | 2-2 | | |
| [2-6](2026-12-03-mysql-mariadb-2-6-parameter-types-from-context-design.md) | Parameter types from context | 2-5 | | |
| [2-7](2026-12-03-mysql-mariadb-2-7-nullability-the-two-gates-design.md) | Nullability: the two gates | 2-1 | | |
| [2-8](2026-12-03-mysql-mariadb-2-8-mariadb-returning-design.md) | MariaDB's `RETURNING` | 2-2, 2-3 | | |
| [2-9](2026-12-03-mysql-mariadb-2-9-safety-design.md) | Safety: nothing a `.sql` file holds runs | 2-3, 2-1 | | |
| [2-10a](2026-12-03-mysql-mariadb-2-10a-proofs-join-sides-design.md) | Proofs: which side of which join, in the statement's own text | 2-7 | | |
| [2-10b](2026-12-03-mysql-mariadb-2-10b-proofs-following-a-views-definition-design.md) | Proofs: following a view's definition | 2-10a | | |
| [2-11](2026-12-03-mysql-mariadb-2-11-proofs-null-rejecting-predicates-and-aggregates-design.md) | Proofs: null-rejecting predicates and aggregates | 2-10b | | |
| [2-12](2026-12-03-mysql-mariadb-2-12-proofs-total-functions-and-subqueries-design.md) | Proofs: total functions and subqueries | 2-11 | | |
| **Phase 3** | **[The generator](2026-12-03-mysql-mariadb/phase-3-generator.md)** | | | |
| 3-1a | The type map | 2-2, 0-1b | | |
| 3-1b | The type keys | 3-1a | | |
| 3-2 | The parameter binder and list parameters | 3-1a, 2-5 | | |
| 3-3 | Execution: reads, transactions, isolation | 1-6, 0-1b | | |
| 3-4 | Collection methods | 3-2, 3-3 | | |
| 3-5 | Connections and the driver | 1-6, 0-1b | | |
| 3-6 | Libraries: Json and NodaTime | 3-1a | | |
| 3-7 | Libraries: NetTopologySuite | 3-6 | | |
| 3-8 | Models, names, and types a connection string can change | 3-1a | | |
| 3-9 | The golden corpus at parity | 3-1b, 3-4, 3-5, 3-7, 3-8 | | |
| **Phase 4** | **[Bundles and renaming](2026-12-03-mysql-mariadb/phase-4-bundles.md)** | | | |
| 4-1 | The neutral renamer stops knowing two engines' lexical rules | 0-4a | | |
| 4-2 | The family's renaming | 4-1, 2-6, 2-7, 2-8 | | |
| 4-3 | Vocabularies, leak checks, database tests | 4-2 | | |
| **Phase 5** | **[Database tests at parity](2026-12-03-mysql-mariadb/phase-5-database-tests.md)** | | | |
| 5-1 | The describer suite: what both engines share | 2-4, 2-6, 2-8, 2-9, 2-12 | | |
| 5-2 | The describer suite: each engine's own | 5-1 | | |
| 5-3 | End to end: method shapes, models, repositories | 3-9, 2-6, 2-8, 2-12 | | |
| 5-4 | End to end: parameters, lists, collection methods, transactions | 5-3 | | |
| 5-5 | End to end: types, overrides, error paths, reporting | 5-3 | 5-4 | |
| 5-6 | End to end: libraries | 5-3, 3-7 | 5-5 | |
| 5-7a | MySQL realistic corpus: schema, harness, first half | 3-9, 2-6, 2-8, 2-12 | | |
| 5-7b | MySQL realistic corpus: second half, and its renaming test | 5-7a, 4-3 | | |
| 5-8a | MariaDB realistic corpus: schema and first half | 5-7a | | |
| 5-8b | MariaDB realistic corpus: second half, and its renaming test | 5-8a, 4-3 | | |
| 5-9 | The driver-floor projects | 5-5, 3-5 | | |
| 5-10a | The sync-and-async projects | 5-4 | | |
| 5-10b | The allocation tests | 5-4 | 5-10a | |
| 5-11 | The parity review | 4-3, every other unit of phase 5 | | |
| **Phase 6** | **[Launch](2026-12-03-mysql-mariadb/phase-6-launch.md)** | | | |
| 6-1 | The example projects | 5-11 | | |
| 6-2 | The manual's MySQL pages | 5-11 | | |
| 6-3 | The manual's MariaDB pages | 5-11 | | |
| 6-4 | Shared pages, readmes, diagnostics | 6-2, 6-3 | | |
| 6-5 | Switch on | 6-1, 6-4 | | |

Sixty-six sub-phases.  The longest chain, counting merge order, has twenty-three: 0-5, 0-6, 0-7a, 1-3a, 1-3b, 1-4, 1-5a, 1-5b, 1-6, 2-1, 2-2, 3-1a, 3-2, 3-4, 3-9, 5-3, 5-4, 5-5, 5-6, 5-11, 6-2, 6-4, 6-5.  0-1a, 0-2, 0-4a and 0-5 can start on the first day.  In phase 5 every unit that adds shared tests does both engines, since the tests are linked into both projects; only the realistic corpora and each engine's own describer tests are cut by engine.

### Stubbed arms

Arms that 1-1b, or a later sub-phase that stubs one of its own, leaves inert or throwing until their sub-phase fills them.  1-1b fills this table, and 1-4 adds the family's `DescribeAsync`; the sub-phase that fills an arm removes its row; 3-9 finds no arm of `src/SqlSource/` left, and 5-11 finds the table empty.

Each arm is `MySql` and `MariaDb` together.  *Inert* answers "this engine has none" and never throws, since its switch runs for every engine or on the thin slice's path; *throws* is `UnreleasedEngines.FilledBy("<unit>")`.

| Arm | Kind | Filled by |
|----|----|----|
| `SqlSourceGenerator.ReportDrivers`: registers no report | inert | 3-5 |
| `DatabaseEngineExtensions.DriverNamespace`: null, so a `MySqlConnector.` type stays no driver's | inert | 3-5 |
| `TypeKeys.TryNormalizeParts`, `TypeOverrideGrammar.TryNormalize`: read no key | inert | 3-1b |
| `SqlParameterRules` of the two dialects: three `false` (no switch; the parser reads them for every file) | inert | 3-2 |
| `LibraryRows.RowsOf`, `SpatialRowsOf`: no rows, null; `LibraryProbe.IsAvailable`: false | inert | 3-6, 3-7 |
| `JsonConversions.ElementTargets`, `NodeTargets`, `NodaTimeConversions.Targets`: `ConverterTargets.None` | inert | 3-6 |
| `ExecutionCapabilityRules.OfEngine`, a method without a batch: `None` | inert | 3-3 |
| `ExecutionCapabilityRules.OfEngine`, a method with a batch | throws | 3-4 |
| `TypeDiagnostics.Diagnose`, its `NeedsDriver` arm | throws | 3-1a |
| `MethodPlanner.CollectionMethodOf`'s segments | throws | 3-4 |
| `ExecutionCapabilityWriter.AppendFailedCommandSearch` | throws | 3-4 |
| `DatabaseEngineExtensions.RefusesIsolation` | throws | 3-3 |
| `ExecutionCapabilityWriter.SessionIsolationOf` | throws | 3-3 |
| `EngineRenamings.For` | throws | 4-2 |

Two data arms are provisional: `ListWriter.LimitOf`'s 65,535 parameters and `ListNames`' longest prefix, 64 less five digits.  0-1b found 65,535 to be a prepared statement's limit only, and 64 safe rather than required for a parameter's name; 3-2 sets both from the end-to-end tests.  `RowReaderWriter.NullValuesOf` gives the family `DbNull`, which 1-2 measured: `GetFieldValue<object>` of a `NULL` gives `DBNull.Value` on every pinned image and with both drivers.

## Open decisions

Found by the adversarial review of 2026-12-04.  Each is the owner's; the plan says what it does until the owner rules.

1. **A result column computed from a parameter.**  *Decided 2026-12-04: refused until 2-5's spec settles it (decision 12 above).  Settled 2026-12-12: a cast is required (decisions 17 and 18).*  Described from `?` and run with a literal, such a column has one type in the sidecar and another at run time.  Until 2-5's spec settles it from 0-1b's measurements, it is refused.  The choices: describe from a prepare with literals of the parameters' types; run such queries prepared; require a cast around the parameter; keep the refusal.  0-1b's table leaves each open, with what it measured of each.  Running prepared has a cost the second review found and 0-1b measured: a batch of the same text on that session then sends its items one by one, and goes on after a failure.
2. **An inserted row's generated key on MySQL.**  MySQL has no `RETURNING`, and a query is one statement, so the recipe that both examples and the manual lead with has no MySQL form, and a collection method cannot return keys.  The choices: state it as a limit and show the same-connection `LAST_INSERT_ID()` recipe; or add a unit that exposes the driver's last inserted id.  Until ruled, it is a limit.
3. **Three rules of the family that reach every project while dark**  *(decided 2026-12-04: each is gated, decision 13 above)*: the parser's list-parameter rules (3-2), a settings file's type keys (3-1b), and the driver's namespace on any repository (3-5).  Filling them changes what a user of today sees with the switch off.  The choices: a gate for each; or accept the differences and list them among what a mid-epic release carries.  Until ruled, each is gated.
4. **Local runs for shared code.**  *Decided 2026-12-04: shared code starts every engine (decision 9 above).*  0-5 narrows every path that is one engine's; its grammar can narrow further if 1-3b's measurement of the new legs' local cost calls for it.
5. **The 20-minute ceiling.**  *Decided 2026-12-04 that it is a target judged on means (decision 10 above).*  The owner looks at it again when 1-6 gives the projection of each family job at parity, before phase 2 starts.
6. **`SQLSRC243`** becomes unreachable in 0-2.  *Decided 2026-12-04: it is kept (decision 14 above).*
7. **Which item of a collection method failed, for statements that return no rows.**  On this driver an unprepared batch of inserts, updates or deletes merges into one result, so the failed item cannot be found by counting, as it can for `SELECT` and MariaDB `RETURNING` items (measured by the second review).  The choices: a marker result set after each item; one command per item, at the cost of round trips; or no item index for these shapes on these engines, stated as a limit.  0-1b measured the first: unprepared, a `SELECT` marker after each item gives one result per completed item on every image and both drivers, so the failed item is the number of markers read; prepared, the markers interleave with empty results.  3-4's spec is not written before the ruling.
8. **A `CHAR(36)` column.**  *Decided 2026-12-04: `Guid` (decision 11 above).*  The designer's first call, `string`, throws under the default connection string; `Guid` reads under every `GuidFormat`.
9. **`TIMESTAMP` with NodaTime.**  An `Instant` is right only in a UTC session (0-1b: on every image and both drivers; no parameter type avoids it).  The choices: `LocalDateTime` by default with `Instant` as an override that carries the limit; or `Instant` by default with the limit stated.  Until ruled, `LocalDateTime`.

## Left to the builder

- Every name not given here: types, files, job ids, diagnostic ids and their wording.
- How the dark switch travels from the options to its readers.
- The facets of `MySqlType` beyond those 1-2 names, and the form of each call record.
- The form of the image registry and of each vocabulary.
- Which further paths get a narrow scope in 0-5, and which rules move out of which `AGENTS.md` in 0-7b.
- Whether a capability flag of 0-3 is renamed for its engine or switches on it.
- The list of total functions in 2-12 and of utility statements in 2-3.
- How much of each test suite is shared by linking.

## My calls

Decisions the designer made and the owner did not make in conversation.  The owner's approval of this outline decides them; after that, changing one is a change to the plan like any other.

- **Launch is a manager run of its own on an integration branch**, so that the manual and the switch land in one commit of `main`.  It is the one place the work leaves approach A.
- **An origin's schema is null for the current database** ([Names without a schema](#names-without-a-schema)), so that sidecars do not differ by environment.
- **A versioned comment the server runs and the lexer did not read is a refusal**, not a guess: the file sets `version=`.
- **Describer revisions stay at 1 while dark**, and the engines launch at revision 1.
- **The owner accepts 0-1a's pins before it merges, and 0-1b's driver floor before 3-5 starts.**  The floor was first a gate of 0-1b itself, which held the whole describer line behind a number that nothing before 3-5 reads.
- **Thin slice first**, then widen, in place of whole layers.
- **`MySqlConnector` only, read by reflection**, as the research recommends; `MySql.Data` refused with a diagnostic.
- **The generator's driver floor is proposed by 0-1b**: the oldest `MySqlConnector` 2.x on which the whole type map reads on `net8.0`.
- **`DECIMAL` is `decimal`** at every width, with an override to `MySqlDecimal` for wide columns, as PostgreSQL's `numeric` is `decimal`.
- **`CHAR(36)` was first called `string`**; the driver refuses that read, and the owner decided `Guid` (decision 11).
- **Json, NodaTime and NetTopologySuite are all in**, through converters, as SQL Server's are.
- **A file against the other engine's server is refused at open.**
- **A view whose definition cannot be read counts as holding an outer join.**
- **One database-test project per engine**, sharing C# by linked files, and **one driver-floor project per engine**.
- **Tests scope by engine only**, not by area within a project.
- **The image lists leave root `AGENTS.md`** for a registry and the tests' READMEs.
- **MySQL's Innovation releases and MariaDB's rolling releases get no job**, not even a nightly one: their pins would move every quarter.
- **Limits of the engines and the driver are notes in the manual**, not tech-debt items.
- **Phase 2's specs (2026-12-12)**, each marked "(my call)" where it chose: Oracle mode refused at `open` (2-3); an allow-list of statements' first words (2-3); a declaration never sent to the server (2-5); a cast accepted only in the outermost select list (2-5); a relation the catalog does not answer read as an unreadable view, and no base-table origin while one is read (2-1); a proof writes `expression`, or `catalog` for a chain of bare references to the column's origin (2-10a, 2-11); `CONCAT` proven only under 1,024 bytes, the smallest `max_allowed_packet` (2-12); a function joins the list of total functions only with a measurement of its own unit (2-12).
- **Decision 7's twenty minutes are a run's own time**, from its first job's start to its last job's end, not time spent queued behind other runs; the manager keeps runs from queueing by landing one pull request at a time.

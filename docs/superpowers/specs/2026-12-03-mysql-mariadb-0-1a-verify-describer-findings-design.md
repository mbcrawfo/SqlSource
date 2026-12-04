# 0-1a - Verify the research: the pins, and what phase 1 rests on

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 0.  **Needs:** nothing.  **Closes:** no audit id.

## Goal

The epic builds a describer on what `docs/research/additional-databases/mysql-and-mariadb.md` measured on 2026-11-29.  That page is a dated snapshot, its probe programs were not kept, and `docs/research/AGENTS.md` asks that a finding be measured again, on the versions to be supported, before anything is built on it.

When this unit is done, the image and driver versions the epic pins are chosen and accepted by the owner, and the findings that phase 1 rests on have been measured again on those versions and written down with their SQL and their output: that a prepare runs nothing, that the prepare's metadata can be read from the driver, how a session opens, and how errors arrive.  0-1c measures the rest of what the describer rests on, and 0-1b what generated code rests on.

This unit changes no code of the product.  Its deliverable is the findings document and the probe schema, kept beside it.

## Today

- **The research** holds the claims, the SQL of some probes and condensed answers.  It does not hold its schema in full.
- **No code of the repository touches MySQL or MariaDB** but the lexer (`SqlDialectRules.CreateMySqlFamily`) and the sqlfluff templater.  No package of the repository is `MySqlConnector` or a `Testcontainers` module for either engine; `Directory.Packages.props` pins `Testcontainers.PostgreSql` and `Testcontainers.MsSql` at 4.16.0.
- **The images the research used** were `mysql:8.4.13.1`, `mysql:9.7.4.1`, `mysql:26.10.0.1`, `mariadb:10.11.20`, `mariadb:11.8.10` and `mariadb:12.3.4`, on macOS arm64.  `mariadb:11.4.14` was proposed for nightly and never run.

## Design

### The pins

Choose, on the day the unit runs, and record with the date:

| Pin | Rule |
|----|----|
| MySQL floor | The newest `mysql:8.4.x` tag, by its four-part hotfix tag when Docker Hub has one |
| MySQL default | The newest `mysql:9.7.x` tag, the same way |
| MariaDB floor | The newest `mariadb:10.11.x` tag |
| MariaDB nightly | The newest `mariadb:11.4.x` and `mariadb:11.8.x` tags |
| MariaDB default | The newest `mariadb:12.3.x` tag |
| `MySqlConnector` for the tool | The newest stable 3.x on nuget.org that targets `net8.0` |
| `Testcontainers.MySql`, `Testcontainers.MariaDb` | The newest stable version; and whether `Testcontainers.PostgreSql` and `Testcontainers.MsSql` must move to it, since the modules share one core package |

For each image, record the digest, that it has `linux/amd64` and `linux/arm64`, and exactly what `SELECT VERSION()` returns, since 0-7a's registry holds that text for each image.  Check each line's end of life against the vendor's page, and say so if a line the outline names has ended or a newer LTS line exists; a change of line is the owner's decision, not this unit's.

MySQL's Innovation line and MariaDB's rolling line are not pinned and not probed: the outline leaves them out.

### The probe schema

`docs/superpowers/specs/2026-12-03-mysql-mariadb/probes/schema.md` holds the schema and seed that this unit, 0-1b and 0-1c run on, as fenced SQL in a Markdown file.  It is not a `.sql` file: `tools/sqlfluff.sh` lints every `.sql` file of the repository and the templater's corpus holds a case at each one's path, and the probes are not SqlSource query files.  A unit that makes a test of a probe copies its statements into its own test project.

It holds at least what the research names: `customers` with one column of every type of the research's column-type table (36 columns there), `orders` with a `NOT NULL` foreign key to it, the views `v_customers`, `v_cust_orders`, `v_c` and `v_lj` as the research writes them, a `MODIFIES SQL DATA` function `f_side()`, the procedures `p_side()` and `p_orders(IN cid INT)`, an `AFTER INSERT` trigger on `orders`, the tables `canary` and `side_log`, and on MariaDB a sequence `seq1`.  One file serves both engines, with the statements only one engine accepts under a heading that names the engine.

### What is measured

On all six images, with the tool's pinned `MySqlConnector`, through a throwaway console program:

| Item | What is run | What is recorded |
|----|----|----|
| Reflection | `MySqlConnection.Session`, `ServerSession.TryGetPreparedStatement`, `PreparedStatement.Columns` and `.Parameters`, `ParsedStatement.ParameterNames` | The exact member names, their kinds (field or property), their types and accessibility on the pinned version, and each field of `ColumnDefinitionPayload` a describer could read.  Whether a prepared statement can be closed alone, or only by resetting or closing the connection, and what `Prepared_stmt_count` shows after each |
| Canaries | The research's 18 texts, and two it lacks: a function declared `DETERMINISTIC` that writes to `side_log`, called with constant arguments (a server may fold such a call while preparing), and, where the image has one, a loadable function.  Each through `MySqlCommand.Prepare()` with `IgnorePrepare=false` | Prepared or refused with which error; the state before and after: rows of `canary` and `side_log`, whether `created_by_prepare` exists, rows of `orders`, whether the lock is held, the sequence's next value |
| `SchemaOnly` | One canary `INSERT` through `ExecuteReader(CommandBehavior.SchemaOnly)` | That it ran, to keep the reason for never using it |
| `IgnorePrepare` | `Prepare()` under `IgnorePrepare=true` | That nothing is prepared and no statement is found |
| User variables | `Prepare()` of a text with `@p` and no parameter added, under the default `AllowUserVariables` | The exception, and what the describer must add to the command to prepare it |
| Open | Connect; read `VERSION()`, the connection's `ServerVersion`, `@@sql_mode`, the collation, `DATABASE()` | The strings, and that "contains `MariaDB`" tells the engines apart on every image |
| Errors | Syntax, unknown column, unknown table, ambiguous column, bad password, refused port, unknown database, `NULL` into a `NOT NULL` column | `MySqlException.Number`, `SqlState`, `ErrorCode`, and the message, per engine |
| Connection string | The research's example through `MySqlConnectionStringBuilder` | The rewritten string, and every key that holds a secret |
| Versioned comments | `/*! ... */`, `/*!NNNNN ... */` below, at and above the server's version, MariaDB's `/*M! ... */` and `/*M!NNNNNN ... */`, each holding ` + 1` after `SELECT 1` | Whether the server ran the body, per server, and how the version number is compared (five or six digits), for the rule of 2-3 |
| Lexing | The research's six rows of parameter lexing | The driver's parsed names and the result |
| Driver logging | A describe-shaped session with `MySqlConnectorLoggingConfiguration` at trace level | Every category and event id seen, and whether any message holds SQL text, a parameter value or a connection string |
| The describer's own SQL and backslash escapes | A lookup `SELECT ... FROM information_schema.TABLES WHERE TABLE_NAME = @n` and a query `WHERE owner = @owner`, each unprepared and prepared, bound to a value that holds a backslash and a quote, under all four pairings of the connection string's `NoBackslashEscapes` (absent, `true`) and the session's `NO_BACKSLASH_ESCAPES` (off, on), with the mode also changed by `SET SESSION sql_mode` mid-session; and the text the driver sends, from the general log | Which pairing lets a value end its string.  The review of 2026-12-04 measured, on drivers 2.0.0 to 3.0.0 and both engines, that only one does: the option `true` with a session that lacks the mode.  With the option absent the driver follows the session and is safe; prepared is always safe.  1-4 refuses that one pairing and never advises setting the option; the manual warns of it for generated code |
| An alias as an origin | On MariaDB, a derived table and a CTE whose alias is a backtick-quoted name holding a quote and a backslash | The `org_table` the prepare reports, byte for byte: whether the user's alias arrives verbatim |
| Privileges at prepare | A prepare by a user without `SELECT` on the table, without `EXECUTE` on a function, and without access to the database | The error numbers (1142, 1143, 1044, 1370 are expected) and whether each message names the account and the client's host |
| Timeouts | A prepare that waits on a metadata lock held by another session, under a short command timeout | Whether the driver's command timeout applies to `PrepareAsync`, and what is thrown |
| Server settings | `@@lower_case_table_names`, and a session whose `sql_mode` holds `ORACLE` on MariaDB | The values on each image; what an origin's table name looks like under each `lower_case_table_names` the images allow |
| Setup | `CREATE FUNCTION` and `CREATE TRIGGER` as the schema needs them, on each image, as root and as a plain user | What each image needs set (the research names `log_bin_trust_function_creators` on MySQL), and what authentication plugin the driver used |

### The findings document

`docs/superpowers/specs/2026-12-03-mysql-mariadb/verified-findings.md`, in this order:

1. **Head**: the date, the machine, Docker's and the SDK's versions, and the pins as a table.
2. **Part 1, "Phase 1"**: one section per item of the table above, each with the SQL (or a pointer into `probes/`), the condensed output per server in a `text` block, and one line starting **Held**, **Held with a difference** or **Did not hold**, against the research's claim, which it quotes in a few words.
3. **What did not hold**: a list of every "did not hold" and "held with a difference", each with the unit of this epic whose brief or spec it changes.

0-1c adds part 2 and 0-1b part 3.  The same pull request edits each unit's text that a finding changes.  A finding that removes something the outline promises (a prepare runs a statement on some server; the reflection path is gone in the pinned driver) is not edited away: the unit stops and brings it to the owner with the evidence.

### The probe program

A .NET console program over `MySqlConnector`, written for this unit and not committed.  It reads its SQL from `probes/schema.md`, which is committed.  Containers are started with `docker run` on the pinned tags; no harness of the repository is touched.

## Tests

None is added: no code of the product changes.  `./pre-commit-validation.sh` runs on the documents; `docs/*` is scoped `none` in `tools/test-scopes.txt`, so no container project runs.  No `.sql` file is added, so sqlfluff and the templater's corpus are not involved.

## Documents

- `docs/superpowers/specs/2026-12-03-mysql-mariadb/verified-findings.md` and `probes/schema.md`, new.
- The outline's units table: this row `done`.
- Each brief or spec a finding changes.
- `docs/research/` is not edited: it is a snapshot.

## Out of scope

- Column and parameter types, origins, nullability, view definitions and the catalog: 0-1c.
- Everything generated code depends on: 0-1b.
- Timing the images on a GitHub runner: 1-3b measures its own jobs.
- Any test, harness or package change: 1-3a adds the packages at the versions pinned here.

## Left to the plan

- The probe program's structure and how it prints.
- Whether the six containers run at once or in turn.
- The headings and layout of `probes/schema.md`.

## Risks and checks first

- **A tag has moved.**  The research's tags are a week old at the time of writing; a line may have a newer patch.  Use the newest, and note the difference.
- **The reflection path is the epic's top risk.**  Measure it first.  If the pinned `MySqlConnector` no longer has a member the research names, find the member that replaced it and record it; if the metadata cannot be reached, stop and bring the owner the research's two other routes (a protocol client, an upstream API).
- **The owner accepts the pins.**  The pull request waits for the owner's word on the pins table before it merges.

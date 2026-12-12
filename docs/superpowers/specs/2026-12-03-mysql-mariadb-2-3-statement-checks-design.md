# 2-3 - Describer: statement checks

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 2.  **Needs:** 1-6.  **After:** 0-7b.  **Closes:** nothing.

## Goal

A text the describer must not prepare, or that the lexer and the server would read differently, is refused before the prepare or right after it, with a diagnostic that says what to change.  After this unit every reader of a text in this phase can trust the lexer: no reader ever sees SQL the server would run and the lexer hid, or the reverse.

## Today

After 1-6:

- `DescribeAsync` reads declared types, prepares, refuses more than one statement by the driver's count (`SQLSRC230`), compares the count of the lexer's parameter uses with the count of the definitions (`SQLSRC231`), refuses a parameter in a select list (`SQLSRC226`), types the parameters and builds the columns.  Nothing is refused before the prepare but a declared type.
- `open` answers the session's and the global `sql_mode` (`MySqlFamilyLive.SessionMode`, `GlobalMode`); after `open`'s reset, and after every prepare's, the session runs under the global mode, so the global mode is the one every prepare runs under.
- `SqlDialectChoice(Dialect, Options, ServerVersion)` carries the file's options, `SqlDialectOptions.AnsiQuotes` and `NoBackslashEscapes`, and the `version=` option as `ServerVersion` (80036 for 8.0.36; 0 when unset).  `SqlDialectRules.RunsVersionedComment(text, start, out bodyStart)` (`src/SqlSource/Parsing/SqlDialectRules.cs`) decides whether a `/*!` or, under MariaDB, `/*M!` body runs: a comment with no version always runs, and one with a version never runs when `ServerVersion` is 0.  The lexer emits a versioned comment as one `Hint` lexeme, the body read as SQL only to find the comment's end when it runs; nothing in it is a lexeme of its own, and `DescriberSql.IsCommentOrHint` skips it, so no reader of the describer sees a running body.  2-1's `FamilyTokens` reads a running body as SQL (decision 24).
- `RunsVersionedComment`'s remark counts the comment's `*/` as ending a MySQL six-digit version.  The servers do not: MySQL reads six digits as a version only before white space, and otherwise reads five and starts the body at the sixth (the findings, "Versioned comments").
- PostgreSQL's `Postgres/Statements/StatementShape.RefusedKind(sql)` refuses, before anything is sent, a statement its prepare cannot take, by its first word, and `SELECT ... INTO`; the session gives `SQLSRC233` ("The query '{0}' is a {1} statement, which the tool cannot describe") at `describe parameters`.
- `PreparedMetadata` reads by reflection the driver's statements of a prepared text and each one's columns and parameters; it does not read `ParsedStatement.ParameterNames`.
- `DescribeRequest` holds `Name`, `Sql`, `Parameters` and `DialectChoice`; a query's `-- variable:` markers are `SqlBlock.MarkedVariables` and reach no describer.
- The highest diagnostic is `SQLSRC301`; `DarkEngines.Diagnostics` (`tests/SqlSource.Repository/DarkEngines.cs`) lists `SQLSRC300` and `SQLSRC301`.

## Design

### Order

`DescribeAsync` gains its checks in this order; the first failure ends it.

1. **One statement, by the lexer** (before anything is sent).
2. **The shape** (before anything is sent).
3. **The versioned comments** (before anything is sent; it needs only `open`'s version).
4. **The SQL mode** (before anything is sent; it needs only `open`'s answer).
5. Declared types, as today.
6. `prepare`.  More than one statement by the driver's count stays `SQLSRC230`; after step 1 it means the driver split a text the lexer read as one, and its help says so.
7. **The driver's parameter names** against the lexer's.
8. The rest of 1-5b, then what 2-1 and later units add.

Oracle mode is refused at `open` (below).

### One statement

`Statements/StatementCount` reads the tokens under the request's rules, a running versioned comment's body included (decision 24; until 2-1 merges, this unit lexes a running body itself by the same rule, and whichever merges second puts both on `FamilyTokens`): a `;` followed by anything but white space, comments and further `;` is a second statement, `SQLSRC230` at `describe parameters`.  A trailing `;` is one statement.

### The shape

`Statements/StatementShape.RefusedKind(tokens)` reads the first word at depth 0, past `(`:

- **An allow-list** (my call; the outline left the list to this unit): `SELECT`, `WITH`, `INSERT`, `UPDATE`, `DELETE`, `REPLACE`, `TABLE`, `VALUES`.  Anything else is refused with its first word as the kind: `SHOW`, `SET`, `USE`, `EXPLAIN`, `DESCRIBE`, `CALL`, `DO`, `HANDLER`, `LOAD`, DDL, transaction control and the rest.  The server's grammar grows; an allow-list refuses a new utility statement by default and the refusal names it.  `TABLE` is MySQL's, and `VALUES ROW(...)` MySQL's form of `VALUES`; MariaDB rejects them at prepare with `1064`, which needs no check, and takes its own `VALUES (...)`.
- **`SELECT ... INTO`**: an `INTO` at the depth of the statement's outermost `SELECT` that is not the `INTO` of an `INSERT` or `REPLACE` head, read with its modifiers as 2-8 reads it (`INSERT [LOW_PRIORITY | DELAYED | HIGH_PRIORITY] [IGNORE] [INTO]`, `REPLACE [LOW_PRIORITY | DELAYED] [INTO]`), is refused as `SELECT INTO`, which covers `INTO @var`, `INTO OUTFILE`, `INTO DUMPFILE` and a list of variables.
- `WITH` reads on to the statement it heads; a `WITH` heading anything but the allow-list's statements is refused by that statement's word.
- The refusal is `SQLSRC233` at `describe parameters`, through `MySqlFamilyErrors.NotDescribable`.  D-0002 gains a paragraph: `CALL` is refused on MySQL and MariaDB by the same rule, for the same way out (`-- output: sql`).

`StatementShape` reads `FamilyTokens` when 2-1 has merged; until then it reads `DescriberSql.Lex` lexemes, as PostgreSQL's does.  Whichever merges second moves it.

### The versioned comments

For each `Hint` lexeme that opens `/*!` or `/*M!`, `Statements/VersionedComments.Check(sql, choice, serverVersion)` asks `SqlDialectRules.RunsVersionedComment` twice, under the file's choice as it is, and under the same choice with `ServerVersion` the server's (`VERSION()` of `open`, as major × 10000 + minor × 100 + patch).  Where the two disagree, the describe fails before anything is sent:

- **The server runs a body the file reads as a comment**: the file has no `version=`, or one below the comment's version.
- **The file reads as SQL a body the server would not run**: the file's `version=` is above the server's.

The failure is a new diagnostic, `SQLSRC302` `VersionedCommentReadDifferently` at `describe parameters`: "The query '{0}' holds the versioned comment '{1}', which {2} {3} runs and the file reads as {4}", with the help "set version={5} in the file's dialect", `{5}` the server's version as `major.minor.patch`.  The comment is quoted as far as its version and the first 40 characters of its body.

- **The rules are the lexer's, made right.**  This unit corrects `RunsVersionedComment`'s MySQL rule to the findings: six digits are a version only before white space; before `*/` or a seventh digit, the first five are, and the body starts at the sixth.  It changes the reading only of a text MySQL refuses with `1064`, so no working file reads differently; the sqlfluff templater reads `.sql` files as SqlSource does, so `src/sqlfluff-templater-sqlsource/`, its corpus and `site/guides/sqlfluff.md` change in this pull request, as root `AGENTS.md` asks.  MariaDB's rules held as written (the findings).
- **A parameter inside a running body is refused**, `SQLSRC231` before anything is sent, with the help to move it out of the comment (owner, 2026-12-12, decision 24).  The driver does not see it (the findings, "Lexing": no name), and generated code would not bind it, so the server would read `@p` as a user variable.  A parameter inside a body neither reads as SQL is part of a comment, as it is to the driver.  The outline's limit "a parameter inside a versioned comment is refused" holds by step 3 and step 7 together; this unit rewrites the limit to say what a user meets: a file whose comments the server runs sets `version=`.
- Optimizer hints, `/*+ ... */`, are not versioned comments and are not checked.

### The SQL mode

`Statements/SqlModes.Check(choice, globalMode)`: `AnsiQuotes` set in the file and `ANSI_QUOTES` absent from the global `sql_mode` of `open`'s answer, or the reverse, is a difference; so is `NoBackslashEscapes` against `NO_BACKSLASH_ESCAPES`.  The mode is read as its comma list, each name whole, as `MySqlFamilySession.HasNoBackslashEscapes` reads it; a combination mode such as `ANSI` is expanded by the server in `@@sql_mode` and needs no reading of its own.  A difference is a new diagnostic, `SQLSRC304` `SqlModeDiffers` at `describe parameters`: "The query '{0}' is read with {1} and the server's sql_mode {2} {3}", naming the option and the mode, with the help to change the file's dialect to the server's mode.  The global mode and not the session's: every prepare runs under it after the reset of 1-5a.

### Oracle mode

A MariaDB server whose global `sql_mode` holds `ORACLE` is refused at `open`, after `SQLSRC301` and before the floor, with a new diagnostic, `SQLSRC303` `OracleMode`: "The database '{0}' runs MariaDB under sql_mode ORACLE, which the tool cannot describe".  At `open` and not per query (my call; the brief said at describe): the mode is the server's, every describe of the database would fail the same way, and one diagnostic per database is what `SQLSRC301` does.  It changes the grammar, `(+)` among others, in ways no reader of this phase knows, and under it on MariaDB 12.3 the server's flag is wrong for base columns too (the findings, "Other spellings of an outer join").  MySQL has no such mode, so the one rule refuses nothing there and needs no flavour member.

### The driver's parameter names

- `PreparedMetadata` gains the parsed statement's `ParameterNames`, and `MySqlFamilyPrepareAnswer` a new nullable member, `ParameterNames`, in order, prefixes kept as the driver gives them.  `PreparedMetadata.WrittenFor` does not move: the member is of the pinned version, and the AGENTS.md rule for a new member is followed (read it on both database projects).
- Step 7 compares them with the lexer's uses (`ParameterUses.Read`) by name, in order, by `SqlParameterName.Comparison`.  A difference of count or name is `SQLSRC231`, naming `MySqlConnector`, both lists, and the first place they differ.  This replaces 1-5b's comparison of counts, which stays as a second check against the definitions.
- **`-- variable:` markers.**  `DescribeRequest` gains `Variables`, the query's `SqlBlock.MarkedVariables` (empty for every other engine; the other describers ignore it).  The driver prepares every `@name` as a `?`, whatever `AllowUserVariables` says (the findings, "User variables"), so a marked variable is among both lists and has a definition: the comparison counts it, every vote skips its uses, and its definition types nothing.  A use of it in a select list is refused as a parameter's is, and accepted only under a cast (decision 17; my call): the prepare types its column from the marker, and the run from the variable's value, which is decision 17's problem again.  A capture of a request does not change: the sample SQL and the parameters are what they were.

### The result kind and warnings

The result kind stays as 1-5b gives it: rows when the prepare has columns, none otherwise.  `MySqlFamilyPrepareAnswer` gains a nullable `Warnings`, the prepare's warning count, read where the reflection reaches it, and the `prepare` event writes it.  Nothing decides on it: MySQL's `ON DUPLICATE KEY UPDATE name = VALUES(name)` raises one (the findings, "Statements without rows").

### Diagnostics

`SQLSRC302`, `303` and `304` go into `ToolDiagnostics.All`, `AnalyzerReleases.Unshipped.md` and `DarkEngines.Diagnostics`; their sections of `site/diagnostics.md` and `site/reference/errors.md` are phase 6's.

## Fixtures

A refusal has no recorded case (1-5b: a case is a described query).  Recorded cases, with `tools/record-fixtures.sh mysql` and `mariadb`:

| Case | Holds |
|----|----|
| `versioned-comment-run` | A file with `version=` at the default image's version and `/*!50000 , 1 AS v */`: the column `v` described.  MariaDB's case also holds a `/*M!` body |
| `versioned-comment-skipped` | `/*!99999 , 1 AS v */` with `version=` set: no column `v` |
| `variable-marker` | A `-- variable: @v` used in a `WHERE` beside a declared parameter: the parameter typed, the variable not typed and not refused |
| `lexing-rows` | The research's six lexing rows that prepare, each its own case on each engine as the findings give them: a string holding `@p`, a `#` comment, a `"..."` string |

The refusals are held by unit tests over `MySqlFamilyScript` and by database tests.

## Tests

- **Unit**: `StatementCount` (a trailing `;`, `;` in a string, a comment, a running body); `StatementShape` for every allowed word, a sample of refused ones, `WITH` heading each, every form of `INTO` and its near misses (`INSERT INTO`, `REPLACE INTO`, `INSERT IGNORE INTO ... SELECT`, `REPLACE LOW_PRIORITY INTO`, `INTO` in a subquery's `INSERT`); `VersionedComments` for every row of the findings' table on each engine, both directions of disagreement, the help's version; `RunsVersionedComment` for the corrected MySQL rule (`/*!050000*/`, `/*!050000+1 */`, `/*!050000\n+ 1 */`); `SqlModes` for each option in each direction and `ANSI`; Oracle mode at `open`; the names comparison with a variable, a reordered name, a name the driver alone reads (`--@p`), and a versioned comment's parameter.
- **Replay** of the cases.
- **Database**, linked, on default and floor: each refusal live, the server's state unchanged after it (`victim` holds no row); a MariaDB session with `SET GLOBAL sql_mode` holding `ORACLE` refused at open, then the mode put back; the server's mode set to `ANSI_QUOTES` globally, a file without the option refused, then put back.  The global changes run in a test collection of their own, so no other test sees the mode.
- The templater's tests for the corrected rule.

## Documents

- `docs/architecture/mysql-describer.md`: "Statement checks", with the order above and why each check stands where it does.
- `src/SqlSource.Tool/Describing/MySql/AGENTS.md`: every reader of a text trusts the lexer because of these checks; a new reader that reads a versioned comment's body must go through the lexer.
- `docs/deferred/D-0002-describing-call-and-data-definition.md`: `CALL` on the family.
- `docs/tech-debt/TD-0004-lexer-misreads-dialect-specific-sql.md` and its README row: its Impact says the MySQL and MariaDB describer refuses a parameter inside a versioned comment's body the server runs with `SQLSRC231`, and its proposed fix 3 notes decision 24, which reads such a body in the describer and leaves the lexer as it is.
- The outline: the limits of versioned comments and Oracle mode as a user meets them; decision of Oracle mode at `open`.
- `src/sqlfluff-templater-sqlsource/`, its corpus and `site/guides/sqlfluff.md` for the corrected rule; the templater's corpus for the new `query.sql` files.

## Out of scope

- The error map: 2-4.  What reaches a log: 2-4.
- `RETURNING`: 2-8, whose rewrite goes through these checks.
- Session modes other than the two options and `ORACLE`.

## Left to the plan

- The names of readers, members and tests; the exact wording of the three diagnostics.
- Where `Variables` is filled from the planned query.

## Risks and checks first

- **The warning count** may not be reachable by the reflection of 1-5a; read the driver's members first.  If it is not, the member is left out and the pull request says so; nothing decides on it.
- **`ParameterNames` for a text the driver splits** gives one list per statement; step 1 refuses those first, so only the first statement's list is read.
- **The templater** has its own reading of versioned comments; read its tests before changing the rule, and keep the two in step.
- **A global `sql_mode` changed by a test** reaches every session of that server: keep such tests in a collection of their own and put the mode back in a `finally`.

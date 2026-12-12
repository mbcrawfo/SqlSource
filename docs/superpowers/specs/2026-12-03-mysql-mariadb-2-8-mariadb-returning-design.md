# 2-8 - Describer: MariaDB's `RETURNING`

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 2.  **Needs:** 2-2, 2-3.  **Closes:** nothing.

## Goal

On MariaDB, `INSERT ... RETURNING`, `REPLACE ... RETURNING` and `DELETE ... RETURNING` describe their columns: each column's name, type, nullability and origin, as a real execution of the statement gives them, and the result kind `rows`.  The server prepares these statements with no columns, so the describer prepares a rewrite, `SELECT <list> FROM <target>`, for the columns, and the statement itself for its parameters.  A list the rewrite cannot carry is refused with a diagnostic, never answered wrongly.  On MySQL nothing changes: the server refuses the syntax at prepare.

## Today

After 2-1, 2-2 and 2-3:

- `MySqlFamilySession.DescribeAsync` runs 2-3's text checks, reads the declared types, asks `prepare` once, checks the driver's count and names (`SQLSRC230`, `SQLSRC231`), refuses a use `InSelectList` in a statement with columns (`SQLSRC226`), types the parameters, and for a statement with columns asks `catalog` in rounds, judges origins, types the columns and gives the table match.  A prepare with no columns is `SidecarResultKind.None` and asks no `catalog`.
- `prepare` (`MySqlFamilyCallNames.Prepare`) takes `MySqlFamilyPrepareRequest(Sql, Parameters)` and answers `MySqlFamilyPrepareAnswer(Statements, Columns, Parameters, Error)`, with 2-3's nullable `ParameterNames` and `Warnings`.  `MySqlFamilySession.PrepareAsync` asks it through `DescriberSession.AskAsync` and writes the `prepare` event (`MySqlFamilyEvents.Prepare`: `query`, `sql`, `names`, then the answer).  `ReplayingExchange` finds a recorded call by its method and its request.
- `StatementShape` allows `INSERT`, `REPLACE` and `DELETE`; `Statements/FamilyTokens` reads a text into words, punctuation, names and opaque literals.
- `ParameterUses` marks a use `InSelectList` by the innermost `SELECT`'s list; a `RETURNING` list is no select list to it, and since the statement's prepare has no columns, a parameter there is refused by nothing.
- The fixture schema has 2-1's `customers`, `orders` (`id` an `AUTO_INCREMENT`, `customer_id`, `total DECIMAL(10,2)`, `note VARCHAR(200) NULL`, `owner`) and `fixtures_other.items`.

2-5, 2-7 and 2-10a are not among the needs.  The rewrite is described by the path of any statement with columns (below), so each of them applies to it whether it merges before this unit or after.

## Design

### What the findings fixed

"Statements without rows", on MariaDB 10.11, 11.4, 11.8 and 12.3: `INSERT`, `DELETE` and `REPLACE ... RETURNING id, total, note` prepare with 0 columns.  Executed in a transaction rolled back, and prepared as `SELECT id, total, note FROM orders`, each gives the same type, nullability and origin, column by column: `id` and `total` not null, `note` nullable, all from `orders`.  So do `RETURNING *` and the expressions `id + 1`, `CONCAT(note, 'x')` and `total * 2`.  MySQL has no `RETURNING`.

### The flavour member

`MySqlFlavour.RewritesReturning`, true for MariaDB.  When it is false nothing of this unit runs: MySQL's prepare refuses the statement with `1064`, which is `SQLSRC225` as for any syntax error.  A `RETURNING` inside parentheses is not the clause, so MySQL's `JSON_VALUE(doc, '$.x' RETURNING DECIMAL(10,2))` is untouched on either engine.

### Reading the clause

`Statements/ReturningClause.Read(tokens)` reads `FamilyTokens` and gives the target and the list, or the reason it cannot, or nothing when the statement has no clause.  The clause is a word `RETURNING` at depth 0, outside strings, comments and quoted names.

- **The statement kinds.**  The first word is `INSERT`, `REPLACE` or `DELETE`.  Any other statement with a `RETURNING` at depth 0, `UPDATE` and a `WITH` heading a statement included, is refused (`SQLSRC305`): the server would prepare it with no columns, and a result kind `none` would be a wrong answer.
- **The target.**  After `INSERT [LOW_PRIORITY | DELAYED | HIGH_PRIORITY] [IGNORE] [INTO]`, `REPLACE [LOW_PRIORITY | DELAYED] [INTO]`, or `DELETE [LOW_PRIORITY] [QUICK] [IGNORE] FROM`: a name, `name` or `database.name`, each part a word or a quoted name, then an optional `[AS] alias` where the next word is no keyword of the statement (`PARTITION`, `VALUES`, `VALUE`, `SELECT`, `SET`, `WHERE`, `ORDER`, `LIMIT`, `FOR`, `ON`, `RETURNING`) and no `(`.  Whether the server takes an alias there is judged by the statement's own prepare, which comes first.  A multi-table `DELETE` (a name before `FROM`, a `USING`, a comma or a join after the target) with a clause is refused.
- **The list** runs from the word after `RETURNING` to the end of the statement, a trailing `;` left out.  A second `RETURNING` at depth 0 and an empty list are refused: a reader that is unsure proves nothing.
- `INSERT ... SELECT ... RETURNING` and `INSERT ... ON DUPLICATE KEY UPDATE ... RETURNING` need nothing more: the clause is the depth-0 `RETURNING`, and its list reads the target's row, inserted or updated, not the `SELECT`'s tables.

### What the list may hold

The rewrite carries a list only where `SELECT <list> FROM <target>` gives what the statement returns.  Each of these is refused with `SQLSRC305`, naming the item and the reason, before anything is sent:

- **A subquery**: a `(` followed by `SELECT`, `WITH`, `VALUES` or `TABLE` anywhere in the list.  In the rewrite it would read the table, not the row written.
- **A reference to another table**: `q.c`, `q.*` or `db.q.c`, whose qualifier is neither the target's name, its alias, nor `database.name` as written.  The server would reject it on the rewrite with a message about a text the user did not write.
- **An aggregate or a window function** (my call; the brief named the first two only): the name of one of the engines' aggregate functions (`COUNT`, `SUM`, `GROUP_CONCAT`, `JSON_ARRAYAGG` and the rest; the list is the plan's) followed by `(`, or the word `OVER`.  The rewrite makes them legal, one row for the table, where the statement is not; the server's own handling of them in `RETURNING` is measured first (below).
- **A parameter**, as any select list's: the cast rule of 2-5 holds for the list (decision 17).  A use that is the whole operand of `CAST(@p AS <type>)` or `CONVERT(@p, <type>)` is carried as a `?` and its column typed by 2-5's rule, `SIGNED` as `bigint` included (decision 18); any other use is `SQLSRC226` with 2-5's help.  Until 2-5 merges every use there is 1-5b's `SQLSRC226`.

`ParameterUses` changes for these statements: a use inside the list's range is `InSelectList`; a use outside it, in a `VALUES` row or in the select list of `INSERT ... SELECT`, is not, since it reaches no result column, and keeps what it has in a statement without rows.  The select-list refusal reads that range, not the prepare's columns, in a statement with a clause.

### The rewrite

`Statements/ReturningRewrite.Of(sql, clause)` writes `SELECT ` then the source text of the list's lexemes, from the first to the last, then a line break, then `FROM ` and the source text of the target's lexemes: the name with its database and its alias, as written.  Nothing else of the statement is carried: no `PARTITION`, no `WHERE`, no `VALUES`.

- **Built from the lexer's lexemes, as source text**, so a quoted name, a string, an escape and a comment inside the list reach the server byte for byte as the user wrote them, under the `sql_mode` 2-3 checked.  The line break keeps a trailing `--` or `#` comment of the list from swallowing the `FROM`.
- **It is the user's text, rearranged, not an own command.**  It reaches the server only through `prepare`, which executes nothing, and carries no value of the describer's, so the rule for own commands does not reach it; 2-9 names it among the texts `MySqlFamilyConnection.PrepareAsync` takes.
- **It goes through 2-3's checks.**  Before its prepare, `StatementCount`, `StatementShape`, `VersionedComments` and `SqlModes` read it; after it, its statement count and the driver's parameter names against the lexer's uses in the rewrite.  A refusal here names the rewrite in its lines; it is still a refusal, never a guess.

### The second `prepare`

The rewrite is asked as a second `prepare` call, `MySqlFamilyPrepareRequest(rewrite, names)`, `names` the distinct parameters of the list's cast uses, usually none.  The call's name, its records and the event's members do not change (the phase's rule): the capture holds two `prepare` calls, the statement's first, each found at replay by its `sql`, and the log two `prepare` events.  No member is added to the request (my call): the text tells the two apart.

A new decision event, `returning` (`MySqlFamilyEvents.Returning`), in `DecisionEvents`: the query and the rewrite's text, written before the second `prepare`, or the query, the item and the reason of a refusal.  So `replay` prints why a describe asked two prepares or refused a list.

### Order of a describe

For a statement with a clause, under the flavour member:

1. 2-3's text checks, as today.
2. **The clause read**, and the list's refusals, `SQLSRC305` at `describe columns`.  Nothing has been sent.
3. Declared types; the statement's `prepare`, its error `SQLSRC225` against the user's text; its statement count and its names.  If the server answers columns for it, the describe is `SQLSRC305` with the reason "the server described the RETURNING list itself" (my call): a server that changes shows in the floor and nightly runs, rather than being answered by a path no fixture holds.
4. The select-list rule over the list's range, then the parameters typed from the statement's own definitions and uses, every rule of 1-5b, 2-5 and 2-6 applying to the statement's text.  The rewrite's parameter definitions type nothing.
5. **The rewrite**: its checks, its `prepare`, whose error is `SQLSRC225` with a line that quotes the rewrite, so a `1054` names the text the server read; its count and names.
6. The rewrite's columns described as those of any statement with columns, **over the rewrite's text**: the rounds of `catalog` (asked for the rewrite, which has columns; the statement itself asks `catalog` only by 2-6's rule, for its parameters' contexts, and replay finds each call by its request), the origins of 2-1, the types of 2-2, the gates of 2-7 and the proofs of 2-10a where merged, the table match.
7. The description: `SidecarResultKind.Rows`, the statement's parameters, the rewrite's columns, `matchesTable` and `tableMatch` of the rewrite, `plan` `skipped`.

### Nullability and origins

- **The rewrite's flags are the real execution's** for a base table (the findings): an `AUTO_INCREMENT` column is not null in both, the row returned holding its generated value, and a `DEFAULT NULL` column nullable in both.  The database test holds every column of the targets and expressions to it.
- **The gates read the rewrite's text, not the statement's** (my call): every column is computed from the target's row alone, so an outer join in the `SELECT` of an `INSERT ... SELECT` reaches no column of the list, and the target's column types already say what a written value may be.  The rewrite holds no join and no `ROLLUP`, so the gates fire only for a target that is a view whose definition holds an outer join or cannot be read, exactly as for a `SELECT` of that view.
- **Origins** are 2-1's rule over the rewrite: the target is its named relation and its alias its one declared name.  A target of another database keeps that database as its schema; the session's database is null.

### Diagnostic

`SQLSRC305`, `ReturningNotRewritten`, at `describe columns`: "The query '{0}' returns {1} in its RETURNING list, which the tool cannot describe on MariaDB: {2}", with a help for each reason: move a subquery, an aggregate or another table's column into a `SELECT` of its own; `RETURNING` is described after `INSERT`, `REPLACE` and a single-table `DELETE` only.  It goes into `ToolDiagnostics.All`, `AnalyzerReleases.Unshipped.md` and `DarkEngines.Diagnostics`; its sections of `site/diagnostics.md` and `site/reference/errors.md` are phase 6's.  The exact wording is the plan's.

## Fixtures

Recorded on MariaDB with `tools/record-fixtures.sh mariadb`, the parameters declared, since 2-6's context may not have merged:

| Case | Holds |
|----|----|
| `returning-insert` | `INSERT INTO orders (customer_id, total, note) VALUES (@customer_id, @total, @note) RETURNING id, total, note`: the findings' three columns, origins `orders`, `id` an identity |
| `returning-delete` | `DELETE FROM orders WHERE id = @id RETURNING id, total, note` |
| `returning-replace` | `REPLACE INTO orders (...) VALUES (...) RETURNING id, total, note` |
| `returning-star` | `RETURNING *`: five columns, `tableMatch` `matched` and `matchesTable` `orders`; and `RETURNING orders.*` |
| `returning-expressions` | The findings' `id + 1 AS nid, CONCAT(note, 'x') AS nn, total * 2 AS t2` |
| `returning-insert-select` | `INSERT INTO orders (...) SELECT ... FROM customers c LEFT JOIN orders o ... RETURNING id, note`: no gate fires |
| `returning-on-duplicate-key` | `INSERT ... ON DUPLICATE KEY UPDATE total = @total RETURNING id, total` |
| `returning-other-database` | A target `fixtures_other.items`, its columns' schema `fixtures_other`; and a target with an alias where the measured grammar takes one |
| `returning-cast-parameter` | `RETURNING id, CAST(@tag AS CHAR(10)) AS tag`, once 2-5 has merged, else left to 2-5 |

**A refused list has no recorded case**: a case is a described query, and the recording script writes cases alone (1-5b).  It is held by unit tests over `MySqlFamilyScript`, one for each reason of `SQLSRC305`, and by the database test.  MySQL's side of the flavour member is a refusal too, `1064` at prepare, held the same way: a scripted answer, and a database test that asserts the number live.

## Tests

- **Unit**, over tokens and `MySqlFamilyScript`: `ReturningClause` for each statement kind, modifier and target form above, `RETURNING` in a string, a comment, a quoted name and `JSON_VALUE(...)`, and each refusal; `ReturningRewrite` keeping quoting, a backslash and a trailing `--` comment; the order of a describe, an error of each `prepare` with its lines, the server answering columns; a use in a `VALUES` row and in `INSERT ... SELECT`'s list not refused; the `returning` event; the flavour member false asking one `prepare`.
- **Replay** of the cases, and `CallRecordTests` over a capture with two `prepare` calls.
- **Database**, linked into both projects, the engine's expectation from the fixture's dialect member, on default and floor, and on MariaDB 11.4 and 11.8 locally before the push:
  - **The comparison.**  For each fixture statement and a wider set (`customers` as a target, 2-2's expressions), the test describes the statement, then, **as its own work and never the describer's**, executes it with values in a transaction, reads the result's `GetColumnSchema()` and rolls back.  It asserts, column by column, the name, the nullability against `AllowDBNull`, the origin against `BaseSchemaName`, `BaseTableName` and `BaseColumnName`, and the type against `ProviderType`, `ColumnSize`, `NumericPrecision`, `NumericScale` and `IsUnsigned`.  The user's statement is executed in the test only; the describer runs nothing, and 2-9's test over `Describing/MySql/` is untouched.
  - The rows of `orders` are the same after the describe as before it, read before the test's own execution.
  - Each refusal of `SQLSRC305` live, and on MySQL each statement kind refused with `1064`.

- **Safety**, if 2-9 has merged: `SafetyTests` gains the `RETURNING` canaries 2-9's spec names (an `INSERT`, `DELETE` and `REPLACE ... RETURNING` described, the target's rows unchanged); if 2-9 merges after, it adds them.

## Documents

- `docs/architecture/mysql-describer.md`: "MariaDB's `RETURNING`", with the rewrite, its order and why its columns are the execution's; "The calls and their records" says `prepare` is asked twice.
- `src/SqlSource.Tool/Describing/MySql/AGENTS.md`: the rewrite holds the list and the target alone, built from source text of lexemes, and reaches the server only by `prepare`; a list item the rewrite cannot carry is refused, never rewritten further.
- The outline: the limit "On MariaDB, a `RETURNING` list cannot hold a subquery, an aggregate or window function, or a column of another table; `RETURNING` is described after `INSERT`, `REPLACE` and a single-table `DELETE`".  It is the brief's refusal, an accepted trade-off, so no tech-debt or deferred item.
- `phase-2-describer.md`'s brief of 2-8 points at this spec.
- The templater's corpus, for the new `query.sql` files.  `tools/record-fixtures.sh` and `tools/describe-end-to-end.sh` write the family's fixtures and sidecars again (the phase's rule); only the new cases differ.

## Out of scope

- MySQL's generated key: the outline's open decision 2.
- A collection method of `RETURNING` items and its failed item: 3-4.
- Parameter types from the target's columns (`VALUES (@p)` beside `customer_id`): 2-6, which reads the statement's text as for any `INSERT`.
- The renaming of a `RETURNING` statement: 4-2.

## Left to the plan

- The names of the readers, the flavour member, the event's members and the tests; the wording of `SQLSRC305` and its helps.
- Whether `ParameterUses` takes the list's range or the session splits the uses.
- The exact SQL of each case, and the wider set of the database comparison.

## Risks and checks first

- **What MariaDB itself accepts**, measured on 10.11 and 12.3 before the reader is written, and added to the findings: `UPDATE ... RETURNING`, a multi-table `DELETE ... RETURNING`, an alias on each target, an aggregate, a window function and a subquery in the list, each at prepare and executed.  The reader refuses each either way; the findings say which the server would have refused too.
- **Whether `RETURNING` is a reserved word** on each image: if not, an alias `returning` in `INSERT ... SELECT` reads as a clause.  A form the two-clause and empty-list refusals miss goes back to the owner.
- **A view as the target**: whether MariaDB takes `RETURNING` on an insertable view.  If it does, a case `returning-view` records it and the gate's rule for views applies; if not, nothing.
- **A decimal's precision** executed is not in the findings (only `DECIMAL`); read `GetColumnSchema()` first and compare the facets the sidecar records.

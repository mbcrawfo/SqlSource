# 2-6 - Describer: parameter types from the parameter's context

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 2.  **Needs:** 2-5 (the merge, casts, `typeSource` `context`), 2-1 (the catalog, `FamilyTokens`, `TableReferences`).  **Closes:** nothing.

## Goal

A parameter that stands beside a column, as a whole operand, takes that column's type on both engines, and one in `LIMIT` or `OFFSET` takes the row count's.  On MariaDB this is what lets a query need no `-- param:`; on MySQL it narrows the server's coarse type and types a parameter beside a string column, which the server's type never does (decision 19).  2-5 settled the merge; this unit adds a source of context votes and changes one category (below).

## Today

After 2-1, 2-2 and 2-5:

- `MySqlFamilySession.DescribeAsync` prepares, checks the statement and its uses, refuses a select-list use that is not a cast's operand, types each parameter in `DescribedOf` (`MySqlFamilySession.Builders.cs`), and then, for a statement with columns only, asks `catalog` in rounds and builds the columns.
- `DescribedOf` is 2-5's merge: a declaration; else context votes, equal or `SQLSRC262`, `context`, one of another category than the server's voting type for that use being dropped on MySQL; else the server's votes, `inferred`; else `SQLSRC226`.  The only context is a cast's target (`Statements/ParameterCasts`).
- `Statements/ParameterUses` gives `ParameterUse(Name, HasNoContext, InSelectList)` over `Statements/FamilyTokens`: `Word`, `Punctuation`, `Name` (a quoted identifier's value), `Opaque`, `Use`.  `Statements/TableReferences.Read(tokens)` gives each query block its `WITH` names and its `FROM` items, marking what it cannot place as unknown.  It reads no target of an `INSERT`, `REPLACE`, `UPDATE` or `DELETE`.
- `catalog` answers each relation's `Kind` and `Columns(Name, ColumnType, DataType, IsNullable, Extra)`, and on MariaDB `JsonColumns` (2-2); relation names are compared by `lower_case_table_names`.  `Types/ColumnTypeText.Read` makes a `MySqlType` of a `COLUMN_TYPE`.
- MySQL's prepare types a `?` beside a column by the column's category (the findings, "Parameter types"): `Longlong` beside any integer, `DateTime` beside `DATETIME` **and `TIMESTAMP`**, `VarString` beside every string, `ENUM` and `CHAR(36)`, `Longlong UNSIGNED` in `LIMIT`.  MariaDB answers `NULL` for every parameter.
- `select-inferred-parameters` and `select-optional-filter` (MySQL) record `bigint`.  The end-to-end `GetAccountInferred` is MySQL's alone, `bigint`, called with `2L` by the MySQL project's `EndToEnd/InferredParameterTests.cs`; every MariaDB query declares its parameters.

## Design

### The reader

`Statements/ParameterContexts.Read(tokens, references)` gives each use at most one context, a **column reference** with its form or **the row count**, from `FamilyTokens` and `TableReferences` alone.  A use of a `-- variable:` marker's name, once 2-3 has merged, gets none, as it casts no vote.

**A column reference** is one to three names joined by `.`, each a `Name` token or a word that does not start with a digit, is not one of the words that read as a value (`NULL`, `TRUE`, `FALSE`, `DEFAULT`, `UNKNOWN`, and the functions called without parentheses, `CURRENT_DATE` to `UTC_TIMESTAMP`), and, for the last, is not followed by `(`.  Parentheses around a reference alone or a use alone are looked through, as `ParameterUses` looks through them.

### The forms

| Form | The use's context |
|----|----|
| `<col> <cmp> @p`, `@p <cmp> <col>`; `<cmp>` one of `=`, `<=>`, `<>`, `!=`, `<`, `>`, `<=`, `>=` | `<col>` |
| `<col> [NOT] IN (@a, @b, ...)` | `<col>`, for each item that is a use alone; a list parameter is one such item |
| `<col> [NOT] BETWEEN @lo AND @hi` | `<col>`, for each bound that is a use alone |
| `<col> [NOT] LIKE @p [ESCAPE ...]` | `<col>`, only when it is a string column (below) |
| `INSERT [LOW_PRIORITY \| DELAYED \| HIGH_PRIORITY] [IGNORE] [INTO] t` or `REPLACE [LOW_PRIORITY \| DELAYED] [INTO] t`, then `[PARTITION (...)] (c1, c2, ...) VALUE[S] [ROW](...), ...` | item *i* of each row that is a use alone takes `ci`, when the row has as many items as the list |
| `INSERT` or `REPLACE ... SET c = @p, ...`; `UPDATE ... SET c = @p, ...`; `ON DUPLICATE KEY UPDATE c = @p, ...` | `c`, an assignment |
| `LIMIT @n`, `LIMIT @m, @n`, `LIMIT @n OFFSET @m` | the row count |

Everything else gives nothing (my call: the brief names the forms above; the others are in the tech-debt item below): an `INSERT` without a column list, whose implicit list leaves out invisible columns, `INSERT ... SELECT`'s items, a row comparison, `@p IN (a, b)`, `@p BETWEEN a AND b`, `REGEXP`, `MEMBER OF`, MariaDB's `FETCH FIRST @n ROWS`, `IN (SELECT ...)`, and a `RETURNING` list, which is 2-8's.

### The whole operand

**The column and the use must each be a whole operand of the form** (the brief): `total * customer_id > @p` gives nothing, as does `name COLLATE utf8mb4_bin = @p`, `BINARY name = @p` and `name = @p COLLATE x`.  A form stands only between two bounds, read on the token before its first operand and the token after its last:

- **Before**: `(`, `,`, `WHERE`, `ON`, `AND` that is not a `BETWEEN`'s own, `OR`, `XOR`, `WHEN`, `THEN`, `ELSE`; for an assignment, `SET`, the `UPDATE` of `ON DUPLICATE KEY UPDATE`, or a comma of its list.
- **After**: `)`, `,`, `;`, the end, `AND`, `OR`, `XOR`, `THEN`, `ELSE`, `END`, and a word that starts a clause or a join (`WHERE`, `GROUP`, `HAVING`, `ORDER`, `LIMIT`, `WINDOW`, `UNION`, `INTERSECT`, `EXCEPT`, `FOR`, `LOCK`, `INTO`, `ON`, `RETURNING`, `JOIN`, `INNER`, `CROSS`, `LEFT`, `RIGHT`, `NATURAL`, `STRAIGHT_JOIN`, `USING`); `ESCAPE` after a `LIKE`'s use.
- A token outside both lists gives nothing.  `NOT` is not a bound before (my call): under `HIGH_NOT_PRECEDENCE`, which the describer does not read, it binds tighter than a comparison.  `&&` and `||` are not bounds (my call): `||` concatenates under `PIPES_AS_CONCAT`.  A comparison is not a bound on either side, so `a = b = @p` gives nothing.

**A use in `HAVING`, `GROUP BY` or `ORDER BY` gives nothing**: a name there may be a select list's alias, and the server compares with the alias (the findings: `SELECT status AS id ... HAVING id = ?` is `VarString`).  `GROUP BY` and `ORDER BY` are my call: MySQL reads an alias in both.  A use's clause is the last clause word at its block's depth before it, so a subquery in a `HAVING` has its own `WHERE`.

### Resolving the column

A reference resolves to **exactly one column of a relation the catalog answered, a base table or a view, or to nothing**; it never guesses (the brief).

- **The blocks searched** are the use's own block, then each enclosing block, innermost first, as the server scopes a correlated reference.  An assignment's column is searched in the statement's target alone (below).
- **`t.c`** and **`s.t.c`**: the item of the block whose alias is `t`, or whose name is `t` when it has no alias, compared by 2-1's comparison of relation names; `s.t` names the relation itself.  The item must be a named relation the catalog answered, and its columns must hold `c`.
- **A bare `c`** resolves to the one item of the first block, searched in order, whose columns hold `c`.  Two items holding `c`, a `USING` or `NATURAL` pair among them, give nothing.  So does a block with any item whose columns the reader does not know (a derived table, a CTE, an unknown stretch, a named relation the catalog did not answer) before a match: `c` could be that item's.
- **A CTE's or a derived table's name shadows a table of that name** (the brief), in the scope 2-10a's reader gives a CTE's name (after it in its `WITH`, and in the block the `WITH` heads; never in its own or an earlier body, where the name is the table's; under `WITH RECURSIVE` an earlier body naming a later CTE gives nothing): a named relation that is a CTE in scope gives nothing.
- **A column of a derived table or a CTE gives nothing** (my call): following it to its own column is 2-10a's reader's work, which 2-6 does not need.  The tech-debt item records it.
- **A view's column counts** (my call): 2-2 types a column whose origin is a view from the same catalog row.
- Column names are compared ignoring case, as the server compares them.

### The statement's target

`TableReferences` gains the target block of an `UPDATE`, `DELETE`, `INSERT` or `REPLACE`, read by its rules (my call: one reader of relations):

- `UPDATE [LOW_PRIORITY] [IGNORE] <table references> SET`, multi-table included.
- `DELETE ... FROM <table references>`, and `DELETE FROM t1 USING <table references>`; the names before `FROM` or `USING` are targets, not items.
- `INSERT` and `REPLACE`'s one table, after the head's modifiers (`LOW_PRIORITY`, `DELAYED`, `HIGH_PRIORITY`, `IGNORE`) and optional `INTO`, as 2-8 reads it, with its optional `PARTITION (...)`, its column list, and MySQL's row alias `AS new [(...)]` after the rows, which is stepped over.

`WHERE`, `ORDER BY` and `LIMIT` of an `UPDATE` or a `DELETE` are clauses of this block.  An `INSERT`'s column list, its `SET` and its `ON DUPLICATE KEY UPDATE` resolve against the target table alone; an `INSERT ... SELECT`'s select is a block of its own.

### What the column gives

**The parameter takes the column's whole `MySqlType`**, as `ColumnTypeText` reads its `COLUMN_TYPE`, every facet kept (my call: the generator can then give the parameter what it gives the column): `char(36)` with its length, so that `g = @p` is a `Guid` as the column is (decision 11); `tinyint(1)`, which 3-8 reads as `bool`; an `enum` or a `set` with its labels; `decimal(10,2)`'s precision and scale; `timestamp(3)`'s fractional seconds; MariaDB's `json` from `JsonColumns`, `uuid`, `inet4`, `inet6`.  A generated column gives its type like any other; a write to one is the server's to refuse.

**`LIKE`** gives a type only against a string column: `char(n)` and `varchar(n)` give `varchar(n)`, and `tinytext` to `longtext` their own type (my call: a pattern is a text, never the `Guid` that `char(36)` reads as; its length is informational, since 1-2's binder sends by value alone).  An `enum`, a `set`, a binary string, `json` and MariaDB's own types give nothing.

**The row count** of `LIMIT` and `OFFSET` is `bigint`, a `long` in generated code, on both engines (owner, 2026-12-12, decision 25): friendlier to a caller than MySQL's own `bigint unsigned`, and what PostgreSQL gives.  On MySQL it is of the server's category and narrows its `bigint unsigned`; a negative value is the server's to refuse at run time.

### The merge

2-5's merge takes a column or the row count as a context vote, `typeSource` `context`, beside a cast's target.  **In the category check of MySQL, `datetime` and `timestamp` are one category**, as 2-5's list of categories has it: the server types a `?` beside a `TIMESTAMP` column `DATETIME` on all six images (the findings).  The rule is 2-5's; this unit's fixtures show it.  Each other measured column type is of its server type's category.

So the optional filter `(@p IS NULL OR id = @p)` takes `id`'s `int` on both engines, `context`; `id = @p OR name = @p` is `SQLSRC262`, `int` against `varchar(100)`; and on MySQL `total * customer_id > @p` keeps the server's `decimal(65,30)`, `inferred`.  `SQLSRC226`'s help is unchanged.

### When the catalog is asked

2-1 asks `catalog` for a statement with columns.  2-6 needs it before the parameters' types, and for a statement without rows:

- **The catalog moves before the parameters' types.**  The order becomes: `prepare`; one statement; the parameters; a parameter in a select list; **the contexts**; **`catalog`**; the parameters' types; the columns; the gates; the table match.  A `catalog` error is `SQLSRC225` at the step `catalog`, as 2-1 and 2-4 have it, and now comes before `SQLSRC226` or `262`.
- **A statement without rows asks it when, and only when, a parameter without a declaration has a use with a column reference**, the first round alone (my call: a declared query's capture does not change, so `insert-values`, `update-set` and `delete-where` keep theirs).

### The event

`parameter-type`, a decision event of `DecisionEvents` (my call: with three sources `replay` must say which won): for each undeclared parameter, each use's vote (`cast`, `column <schema.table.column>`, `row-count`, `server`, with the type) or its reason for none (`no-form`, `alias-clause`, `unresolved`, `ambiguous`, `derived`, `not-a-string`, `category`), then the outcome.

## Fixtures

Recorded on both engines with `tools/record-fixtures.sh mysql` and `mariadb`, over 2-1's `customers`, `orders`, `v_customers` and `fixtures_other.items` and 2-2's `every_type` and `engine_types`; no parameter is declared:

| Case | Holds |
|----|----|
| `context-comparison` | Each comparison and its mirror over `int`, `decimal(10,2)`, `date`, `varchar`; parentheses around the use |
| `context-facets` | `tinyint(1)`, `char(36)`, `enum` and `set` with labels, a `bigint unsigned` column, `bit(8)`, `binary(16)`, `datetime(6)`, `timestamp(3)` (on MySQL the server's `datetime` narrowed) |
| `context-engine-types` | MySQL's `json`; MariaDB's `json` by its check, `uuid`, `inet6` |
| `context-in-between` | `IN (@a, @b)`, `NOT IN`, a list parameter, `BETWEEN @lo AND @hi` |
| `context-like` | `LIKE` over `varchar(n)`, `char(36)` (`varchar(36)`), `text`, with `ESCAPE` |
| `context-limit` | `LIMIT @n OFFSET @m`, and `LIMIT @m, @n` in a subquery: `bigint` |
| `context-resolution` | An alias, a schema, `fixtures_other.items`, a correlated outer alias, a view's column |
| `context-insert` | A column list and two rows, `INSERT ... SET`, `REPLACE`; MySQL's case also `VALUES ROW(...)` |
| `context-on-duplicate` | `INSERT ... VALUES (...) ON DUPLICATE KEY UPDATE c = @p`; MySQL's case also its row alias |
| `context-update`, `context-delete` | A multi-table `UPDATE ... SET a.c = @p WHERE ... LIMIT @n`; `DELETE` single and multi-table |
| `select-optional-filter` | Gains a MariaDB case; both record `int`, `context` |
| `select-inferred-parameters` (MySQL) | Recorded again as the findings' `total * customer_id > @p`: no context, `decimal(65,30)`, `inferred` |

Every other case of the family is recorded again; one changes only where an undeclared parameter stands beside a column.  A refusal has no recorded case (1-5b).

## Tests

- **Unit**, over tokens and `MySqlFamilyScript`'s `Catalog`: each form, each bound on both sides, and each near miss named above, with `->>`, a value word, a number and a row of another length; each rule of resolution, each statement's targets, the facets, `LIKE`, the row count, the `timestamp` category, a context dropped by category, when `catalog` is asked, the event.  1-5b's and 2-5's tests of an undeclared use beside a column script `catalog` too, or move to a use beside no column.
- **Replay** of the cases.
- **Database**, linked, on default and floor: every case live; `SQLSRC226` on MariaDB, and on MySQL the server's answer, for `id LIKE @p`, `HAVING id = @p` over `status AS id`, `total * customer_id > @p`, a derived table's column, `COLLATE`; `SQLSRC262` on both for `id = @p OR name = @p`.  `DescribeTests`' undeclared case types `id = @id` `int`, `context`, on both, and its split by engine (`FamilyDatabases.TypesUndeclaredParameters`) moves to `total * customer_id > @p`.
- **The end-to-end `app`, with no declaration** (the brief's realistic-style test).  A linked test of `Describer/` parses each query of the project's `EndToEnd/Queries/*.sql` with `SqlFileParser`, describes it on `app` with every declaration removed, and asserts each parameter's type equal to what `DeclaredType` reads of the removed one, `context`.  The files are read in place, not copied, so the test cannot drift from them (my call).  `GetAccountInferred` becomes a query of both engines, renamed by the plan to say it is undeclared, and its test moves to `MySqlFamily/EndToEnd/`, called with an `int`: built and run on MariaDB, `int`, `context`.
- Run on MariaDB 11.4 and 11.8 locally before the push.

## Documents

- `docs/architecture/mysql-describer.md`: "Parameters" gains "From the parameter's context", with this design; "One describe, step by step" moves `catalog`.
- `src/SqlSource.Tool/Describing/MySql/AGENTS.md`: a context is a column only when the reference resolves to exactly one column the catalog answered, and gives nothing otherwise, since a wrong context types a parameter wrongly with no error; a form stands only between the bounds of the architecture page; `catalog` is asked for a statement without rows only when an undeclared parameter has a column reference.
- `schemas/sidecar-v1.schema.json`: `context`'s description gains "or the row count of a LIMIT or OFFSET".  Live at merge; it names no engine and no release.
- The outline: the limit "On MariaDB, a parameter that stands beside no column needs a `-- param:` declaration" says what beside means (a whole operand of the forms above, against a column of a table or a view, or a `LIMIT`); the units table's row.  `phase-2-describer.md`'s brief of 2-6 points at this spec; `phase-6-launch.md`'s `parameters.md` gains the forms, `LIKE`'s `varchar` and `LIMIT`'s `bigint`.
- `docs/tech-debt/`, a new item at the next free id: the forms that give nothing and could give a type, each above with "(my call)", and `LIKE CONCAT('%', @p, '%')`.
- Both projects' `EndToEnd/Queries/Accounts.sql` headers, which say MariaDB types no parameter; the templater's corpus; the end-to-end sidecars, by `tools/describe-end-to-end.sh`.

## Out of scope

- A select-list use, and casts: 2-5.  A `RETURNING` list: 2-8.
- Following a derived table's or a CTE's column: the tech-debt item, for a unit after 2-10a.
- What C# type each parameter type binds as: 3-1a, 3-2 and 3-8.

## Left to the plan

- The names of the reader, its result, the event's members and the tests; the exact SQL of each case.
- Whether the target block is a kind of `TableReferences`' block or a record beside it.

## Risks and checks first

- **Size.**  The research estimates 1.5 to 2.5 thousand lines.  Build the bounds, comparisons, `IN`, `BETWEEN`, `LIKE`, `LIMIT` and resolution first, then the targets and the writes.  If the reader passes 1,500 lines of source before `INSERT` and `UPDATE` are done, stop and split into 2-6a (comparisons, `IN`, `LIMIT`) and 2-6b (`INSERT`, `UPDATE`), and update the outline and `phase-2-describer.md`.
- **2-10a may replace `TableReferences` with `QueryBlocks`**: whichever merges second moves the targets.
- **The `timestamp` category**: measure `ts = ?` and `born = ?` (a `DATE`) on MySQL 8.4 and 9.7 through the session first; a server type that is not of the column's category under 2-5's list goes back to the owner, not into a wider category.
- **Moving `catalog` before the types** changes the order of every capture with columns; all are recorded again.
- **A column context the run disagrees with** goes back to the owner, not into a wider rule.

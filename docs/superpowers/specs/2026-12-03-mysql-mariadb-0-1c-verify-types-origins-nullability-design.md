# 0-1c - Verify the research: types, origins and nullability

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 0.  **Needs:** 0-1a.  **Closes:** no audit id.

## Goal

Phase 2 builds the describer's types, origins, parameter typing, nullability gates and proofs on tables of results in `docs/research/additional-databases/mysql-and-mariadb.md`.  The research kept the tables but not the statements behind most of their rows, and its two nullability probe sets, of about 150 columns each, exist only as counts.

When this unit is done, both probe sets are written again and kept, and every finding phase 2 rests on has been measured on the pinned images and written into the findings.  Like 0-1a it changes no code of the product.

## Today

- **0-1a** has chosen the pins, written `probes/schema.md` and part 1 of `verified-findings.md`, and confirmed the reflection path that reads a prepare's column and parameter definitions.
- **The research's nullability tables** give, per probe, the answer on each server and the rows that differed from the truth, with these counts: a first set of 154 or 155 columns on MySQL and 144 or 145 on MariaDB, a second of 153 on every server; 47 wrong flags on MySQL and 26 on MariaDB in the second set; 21 and 23 exact answers that its outer-join gate widens.
- **Later briefs cite those counts**: 2-7, 2-10a, 2-10b, 2-11 and 2-12 in `phase-2-describer.md`.

## Design

### The two nullability sets

Kept beside the findings as Markdown files of fenced SQL, for the reason `probes/schema.md` is one (0-1a):

- **`probes/nullability-1.md`**: one statement per probe of the research's first table ("Probe by probe"), each column with a hand-written truth on a comment line above it (`-- truth: id NN, total N`).  The truth is written from the schema and the statement, before the statement is run.  Statements one engine alone accepts sit under a heading that names it.
- **`probes/nullability-2.md`**: the outer-join set.  Each of the eight kinds of column of `v_c` (a `NOT NULL` base column twice, a literal, arithmetic, `UPPER`, `CONCAT`, `COALESCE` with a literal default, a `CASE` of literals), read on the nullable side of a `LEFT` and of a `RIGHT JOIN` to the view, to a derived table of the same `SELECT`, to a CTE of it, through two nested derived tables, through a derived table over the view, and through the view inner-joined inside a parenthesised group; then the research's "More cases" rows, controls included.  The join condition never matches, so the truth of every column of the nullable side is "nullable", and the probe program confirms it by running the statement and seeing a `NULL`.

The sets need not reproduce the research's counts; they must cover every row of its two tables.  **The counts the findings report replace the research's** wherever a later unit's text cites one, and this unit edits those texts in its pull request.

### What is measured

On all six images, with the tool's pinned `MySqlConnector`, reading each prepare's definitions by the reflection 0-1a recorded:

| Item | What is run | What is recorded |
|----|----|----|
| Column wire metadata | `SELECT * FROM customers`, and the research's expressions (`SELECT 1`, `NOW()`, `UUID()`, `LENGTH()`, `TRUE`, the JSON functions, `VECTOR`) | Type, length, decimals, flags and charset per column, per server; the differences between the engines and between versions of one engine |
| MariaDB's `JSON` | `information_schema.COLUMNS` and `information_schema.CHECK_CONSTRAINTS` for a `JSON` column | `COLUMN_TYPE` is `longtext` (measured by the review); how the `json_valid` check constraint is found, since it is the only mark of the type |
| The catalog | `information_schema.COLUMNS` for `customers` (`COLUMN_TYPE`, `DATA_TYPE`, `IS_NULLABLE`, `EXTRA`, `COLUMN_KEY`), `information_schema.TABLES` (`TABLE_TYPE`), `information_schema.KEYWORDS`, and on MariaDB `SQL_FUNCTIONS` | The columns that exist on each server, the row for each type (so that 2-2 knows how `COLUMN_TYPE` spells `ENUM` labels, `unsigned`, MariaDB's `uuid`, `inet4`, `inet6`, `vector(n)` and JSON), and the row counts of the keyword lists.  Where MySQL's function names can be read, for 4-3 |
| Parameter types | The research's table of probes; and the cases where the column beside a parameter is not its type: `total * customer_id > ?`, `id LIKE ?`, an alias in `HAVING` that shadows a column, `(? IS NULL OR id = ?)`, one name used against columns of two types | The parameter definition's type, length, decimals and flags, per server.  On MySQL these say where the server is right and a reading of the neighbouring column is wrong, for 2-6 |
| Origins | The research's base, outer-join, view, derived-table, CTE, `UNION` and expression cases; one statement that reads a table of a second database; **a CTE and a derived table whose alias is the name of a real table**, with computed columns named like that table's columns; a view under an alias; a view read inside a derived table and inside a CTE; a computed column of a view | `schema`, `table`, `org_table`, `name`, `org_name`; what `schema` holds for the current database, for the other, and for a computed column (the review of 2026-12-04 measured it empty); whether an alias named like a table can be told from the table; for the rules of 2-1 and 2-7 |
| Nullability | Both sets | Per column: truth, the flag at prepare, and for set 2 whether a `NULL` was seen.  The summary table of exact, over-nullable and wrong, per server.  The research's outer-join gate evaluated on set 2, in its three forms (the statement's text only; text and view definitions; the alias rule): wrong flags left and exact answers widened |
| `ROLLUP` | The research's two `WITH ROLLUP` statements, run; and a `ROLLUP` inside a view, a derived table and a CTE | The flags and that a `NULL` was seen, per server |
| Other spellings of an outer join | `LEFT OUTER JOIN`, `RIGHT OUTER JOIN`, `NATURAL LEFT JOIN`, `NATURAL LEFT OUTER JOIN`, the ODBC escape `{ OJ ... }`, and on MariaDB under `sql_mode=ORACLE` the `(+)` form, each over the view `v_c` with a condition that never matches | Which the server accepts, the flags, and that a `NULL` was seen, so that the gate of 2-7 names every spelling |
| Functions thought never null | For each function 2-12 would call total (`CONCAT`, `UPPER`, `LOWER`, `CAST ... AS CHAR`, `CAST ... AS DATE`) over `NOT NULL` arguments: an attempt to make it return `NULL` (a binary argument that is not valid in the character set; a result past `max_allowed_packet`; a zero date) | The flag, and whether a `NULL` was produced.  The truth of a function row is set by this attempt, not by reasoning: the review of 2026-12-04 produced a `NULL` from three of the five |
| Rejecting predicates and aggregates | An outer join whose own `ON` holds `o.total > 0`; the same predicate in `WHERE`; `<=>`, `IS NOT TRUE` and `COALESCE(o.x, 0) > 0` in `WHERE`; an aggregate with no `GROUP BY` in a derived table that the outer query groups; a windowed aggregate over an empty frame | Whether a `NULL` was seen, for the near misses of 2-11 |
| Statements without rows | `INSERT`, `UPDATE`, `DELETE`, `INSERT ... SELECT`, `ON DUPLICATE KEY UPDATE`, `CALL`, MariaDB's `RETURNING` on `INSERT`, `DELETE` and `REPLACE`, `SHOW TABLES`, MySQL's `TABLE t` and `VALUES ROW` | The column count at prepare, the warning count, and for `RETURNING` both the metadata of a real execution in a transaction that is rolled back and the prepare of the rewrite `SELECT <list> FROM <target>` that 2-8 proposes, compared column by column |
| View definitions | `information_schema.VIEWS.VIEW_DEFINITION` as root, as the definer, as a user with `SELECT` only, and as a user with `SHOW VIEW`; and a view over a view | What each sees, and how a view's own reads of other views are found, so that 2-7 knows when a definition cannot be read |
| Declared types | For each type name a `-- param:` declaration could give, a prepare of `SELECT CAST(? AS <type>)` where the engine allows it | Which names `CAST` accepts; the research did not test this.  2-5 decides from it whether a declaration can be checked by the server |

### Where it is written

Part 2, "The describer", of `docs/superpowers/specs/2026-12-03-mysql-mariadb/verified-findings.md`, one section per row above in 0-1a's form: the SQL or a pointer into `probes/`, the condensed output per server in a `text` block, and a line starting **Held**, **Held with a difference**, **Did not hold** or **New**.  It ends with:

- **The counts**: the two sets' sizes and results per server, in the layout of the research's summary table, so that they can be read against it.
- **The gate**: the form of the outer-join gate the findings support, and its cost in widened columns.
- **What changes**: each finding that did not hold, with the unit of phase 2 it changes.  The pull request edits those briefs, replacing each cited count.

A finding that removes something the outline promises (the gate leaves a wrong flag; origins cannot tell a base table from an alias) is brought to the owner with the evidence; the unit does not redesign the gate itself.

### The probe program

0-1a's throwaway program, extended and still not committed.  It reads its SQL from the three files under `probes/`, which are committed, so that a later unit takes the same statements into a test.

## Tests

None is added.  `./pre-commit-validation.sh` runs on the documents.

## Documents

- `verified-findings.md`: part 2.
- `probes/nullability-1.md` and `probes/nullability-2.md`, new; `probes/schema.md` where a probe needed a column or a second database.
- `phase-2-describer.md`: each brief whose count or claim a finding changes.
- The outline's units table: this row `done`.

## Out of scope

- The pins, the canaries, the reflection path, open and errors: 0-1a.
- What generated code reads and binds: 0-1b.
- Any decision the findings call for: the units of phase 2 make them, from the findings.

## Left to the plan

- The layout of the two probe files.
- How the truth comments are checked against the output (by the program, or by eye with a printed table).

## Risks and checks first

- **The truth of set 1 is the unit's own work**, and a wrong truth hides a wrong flag.  Write it before running anything, and where the server disagrees, decide which is right by running the statement on data that would show a `NULL`, not by trusting either.
- **A count will differ from the research's.**  That is expected and is not a finding that "did not hold"; a class of column answered differently is.
- **The review's probe can be reused.**  The adversarial review of 2026-12-04 ran a raw-protocol client against four images; its client and inputs were left outside the repository and may be gone.  Its measured results are quoted in this spec's table rows and in the briefs of phase 2; this unit measures each again on the pinned images and does not rely on them.
- **Set 2 depends on data where the nullable side never matches.**  Check, per statement, that a `NULL` was in fact seen in every column of that side; a column that never held one proves nothing.

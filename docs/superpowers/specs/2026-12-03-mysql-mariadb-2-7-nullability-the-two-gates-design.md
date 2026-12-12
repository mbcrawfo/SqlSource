# 2-7 - Describer: nullability, the two gates

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 2.  **Needs:** 2-1.  **Closes:** the unsafe nullability the slice left (1-5b's comment in `MySqlFamilyColumns`, and the rule of `AGENTS.md` that says so).

## Goal

No column is reported not null when a row can hold `NULL`.  Two gates widen the server's flag where the findings saw it wrong; everything else keeps the server's answer.  After this unit the engines' nullability is safe, and 2-10a to 2-12 only narrow what the gates widened.

## Today

After 2-1:

- `MySqlFamilyColumns.Build` gives each column `nullable` as the complement of flag 1, with `nullableSource` `server`, under a comment that says the answer is unsafe.  `src/SqlSource.Tool/Describing/MySql/AGENTS.md` has the rule "the nullability ... is unsafe until the gates of unit 2-7".
- 2-1's describe asks `catalog` in rounds and holds, for each relation the statement reads, its kind and definition (`""` when unreadable), with the views of the first round read from the statement's own text and deeper ones from the definitions, followed down.  Each column has an origin by 2-1's rule, or none; a view's own column, read directly, has the view.
- `Statements/FamilyTokens` reads a text into words, punctuation, names and opaque literals; `TableReferences` reads its `WITH` and `FROM`.
- `SidecarValues.NullableSource.Heuristic` exists; the schema's description of it names PostgreSQL and SQL Server.
- PostgreSQL's `Postgres/OuterJoinGate` matches the words `LEFT`, `RIGHT`, `FULL`, `OUTER`, `ROLLUP` and more, whole and anywhere in a `Text` lexeme, a word followed by `(` being a function.

## Design

### Where the server is wrong

From the findings ("Nullability", "`ROLLUP`", "The gate", "Other spellings of an outer join"), on every pinned image:

- **A computed column of a view, a derived table or a CTE read through an outer join** keeps `NOT_NULL` though every row is `NULL`: MySQL's literal, arithmetic, `COALESCE` with a literal default and `CASE` of literals; MariaDB's literal and `COALESCE`.  The outer join may be in the statement's text or only inside a view's definition (`SELECT x.lit FROM (SELECT lit FROM v_lj) x`).
- **On MariaDB, base columns too**, read through two nested derived tables, a derived table over a view, or a parenthesised group.  Each reports a derived table's alias or a view as its origin, which 2-1 drops or keeps as a view, except under an alias named like a real table, which 2-1's declared-alias rule drops.
- **MariaDB's own `WITH ROLLUP`** flags the grouped columns not null; inside a view, a derived table or a CTE it is right.
- Base columns with an origin that stands are flagged right on both engines.

### The outer-join gate, both engines

`Nullability/OuterJoinGate.Fires(statement, relations)` is true when either holds:

- the statement's tokens, or the tokens of a readable definition of any view 2-1's rounds found, hold an outer join; or
- any view those rounds found has an unreadable definition (owner, 2026-12-12: a view the user cannot read counts as holding an outer join), or a relation named in the text or a readable definition was not answered by the catalog, or 2-1's reader marks a stretch of the text or a readable definition unknown, each of which 2-1 treats as such a view.

**An outer join is a sequence of tokens, not a word**: `LEFT` or `RIGHT`, an optional `OUTER`, then `JOIN`, wherever it stands (after `NATURAL` too); and `{` followed by the word `OJ`, in any case.  `LEFT(` and `RIGHT(` are functions and match nothing, since `JOIN` does not follow.  `FULL JOIN` is refused by both servers (`1064`) and needs no rule; MariaDB's `(+)` needs Oracle mode, which 2-3 refuses at `open`.  A word in a string, a comment or a backticked name is not a token of the sequence.

When the gate fires, a column that **has no base origin** and that the server flagged not null becomes `nullable` true with `nullableSource` `heuristic`.  "No base origin" is 2-1's: no origin, or an origin on a view.  A column with a base-table origin keeps the server's flag; a column the server flagged nullable keeps it, `server`.  A statement that reads an unreadable or unanswered relation has no column with a base-table origin (2-1), so there the gate widens every column flagged not null.

### The `ROLLUP` gate, MariaDB

When the statement's tokens hold the word `ROLLUP`, every column the server flagged not null becomes nullable, `heuristic`.  It reads the statement's own tokens only, not the views' definitions: inside a view MariaDB is right.  A `ROLLUP` inside the statement's own derived table or CTE still fires it, which widens columns the server had right; that is safe, and 2-11's aggregate proof is where a narrower rule would go.

It is a flavour member, `MySqlFlavour.GatesRollup`, true for MariaDB.  MySQL flags `ROLLUP` right (the findings) and its `GROUP BY ROLLUP (...)` too, so the gate there would only widen.

### Order and provenance

The gates run in `MySqlFamilyColumns.Build` after the types and origins, before the table match, so `nullability-differs` reads the widened answer.  1-5b's comment at the flag becomes one saying the gates stand after it, and `AGENTS.md`'s rule is replaced by: "the server's flag is wrong in the classes of the findings; the gates widen it, and nothing narrows a column but a proof (2-10a on)".

`heuristic`'s schema description gains: "on MySQL and MariaDB, the statement, or a view it reads, holds an outer join and the column has no base-table origin, or MariaDB's statement holds ROLLUP; always with nullable true."  Live at merge; it names no release.

### The event

`gate`, a decision event of `DecisionEvents`: the query, which gate fired and why (`outer-join` in the statement, in the view `<schema.name>`, or an unreadable view `<schema.name>`; `rollup`), and the columns it widened.  A describe where no gate fires writes none.  So `replay` prints why a column is nullable.

### Implicit grouping, measured first

A block with an aggregate and no `GROUP BY` returns one row over no input, with its other columns `NULL`: `SELECT c.id, MAX(c.price) FROM customers c WHERE 1 = 0`.  MariaDB may flag `c.id` not null there, and MySQL without `ONLY_FULL_GROUP_BY` too; the findings did not measure it.  This unit measures it first on every pinned image, under each engine's default mode and without `ONLY_FULL_GROUP_BY`.  If any image flags such a column not null, a third gate widens every column flagged not null of a statement any of whose blocks is possibly grouped by 2-11's rule (no `GROUP BY`, and a call that may aggregate), on that engine, a flavour member if one engine alone is wrong, with its fixture; if none does, the architecture page records the measurement and 2-10a's undo may trust the flag there.  Either way the probe test gains the case.

### `RETURNING`

For MariaDB's `RETURNING` the gates read the text of 2-8's rewrite, not the statement's: the returned columns come from the target's row alone.  Whichever of 2-7 and 2-8 merges second makes `MySqlFamilyColumns.Build` take that text.

## Fixtures

`schema.sql` of both folders gains what 2-1's relations lack of the probe schema (`probes/schema.md`): `v_c` with its eight columns, `v_c_tt` (`ALGORITHM = TEMPTABLE`), `v_rollup`, `v_cust_orders`, and the seed's rows, ids 1 to 3.  Recorded on both engines:

| Case | Holds |
|----|----|
| `gate-left`, `gate-right`, `gate-left-outer`, `gate-natural-left`, `gate-odbc` | A computed column of a derived table on the nullable side, in each spelling |
| `gate-view-definition` | `SELECT x.lit FROM (SELECT lit FROM v_lj) x`: no outer join in the text |
| `gate-view-of-view` | `v_v_lj`, the outer join two views down |
| `gate-view-in-derived`, `gate-view-in-cte` | `v_lj` read inside each |
| `gate-view-alias` | `v_c vc` on the nullable side |
| `gate-cte-named-like-table` | A CTE `customers` of computed columns on the nullable side |
| `gate-group-view-alias` | `v_c orders` inside a parenthesised group (MariaDB's wrong base column) |
| `gate-base-columns` | A plain `LEFT JOIN` of base tables: the server's flags kept, no event |
| `gate-function-left` | `LEFT(name, 2)` with no join: nothing widened |
| `rollup-statement` | `GROUP BY status WITH ROLLUP`: MariaDB widened, MySQL as the server says |
| `rollup-in-view` | `SELECT status FROM v_rollup`: right on both, MariaDB's gate does not fire |

The unreadable view needs a second account, so it is a database test, not a case.

## Tests

- **Unit**: `OuterJoinGate` over every spelling, `LEFT(`, a `LEFT JOIN` in a string, a comment and a backticked name, a definition that holds one, an unreadable one; the `ROLLUP` gate under each flavour, `ROLLUP` in a string; widening only the columns without a base-table origin and only those flagged not null; the event.
- **Replay** of the cases; the 1-5b to 2-5 cases are recorded again and change only where a gate fires.
- **Database, the probe sets.**  A linked `Describer/NullabilityProbeTests.cs` holds the statements of `probes/nullability-2.md` and set 1's `ROLLUP` rows, as theory data in C# (the folder may hold no `.sql` file, TD-0033), with the truth of each column.  For each it runs the statement, which is the test's own work and not the describer's, records which columns held a `NULL`, then describes it, and asserts that **no column is described not null where a `NULL` was seen**.  It also asserts each column's described nullability against an expected column in the data, so that 2-10a to 2-12 change expectations, not the test: today 21 of set 2's columns widened on MySQL and 23 on MariaDB beyond the truth (the findings, "The gate").  The objects of `probes/schema.md` the statements need are in `schema.sql` by then.
- **Database, an unknown stretch**: the review's trigger, an account granted `SELECT` and `SHOW VIEW` on `outer_v` alone, whose definition joins a `JSON_TABLE` to a hidden view of `v_lj`'s shape: the gate fires and `lit` is nullable.
- **Database, the unreadable view**: a second account with `SELECT` and no `SHOW VIEW` describes a statement over `v_by_def`, a view another account defined with a `LEFT JOIN`, on the preserved side: the gate fires and the event names the view.
- These run on default and floor in CI, and on MariaDB 11.4 and 11.8 locally before the push, as "done when" asks for every pinned image.

## Documents

- `docs/architecture/mysql-describer.md`: "Nullability", with the classes the server gets wrong, the two gates, and what they cost (21 and 23 of set 2's 195).
- `src/SqlSource.Tool/Describing/MySql/AGENTS.md`: the rule above in place of the unsafe one.
- `schemas/sidecar-v1.schema.json`: `heuristic`.
- `docs/tech-debt/`: none here; the over-nullable columns are 2-12's to record, once the proofs have narrowed what they can.
- The templater's corpus, for the new `query.sql` files.

## Out of scope

- Narrowing: 2-10a to 2-12.  Following a view's definition for proofs: 2-10b.
- `ROLLUP` inside a derived table on MariaDB answered more narrowly: 2-11, if a proof covers it.

## Left to the plan

- The names of the gate's types, the event's members and the tests.
- Whether the probe data is one theory or one per group of cases.

## Risks and checks first

- **The token sequence on view definitions**: the server writes `left join` in lower case with its own spacing and parentheses; read two definitions of each engine from the default images before writing the matcher.
- **2-1's rounds must find every view the statement reads**: a view named only in a definition two levels down is the findings' `gate-view-of-view`, and a missed one leaves a wrong flag.  The probe test catches it; read its failures before widening the matcher.
- **The second account** is created and dropped by the test; on the floor images check that `CREATE USER` and `GRANT` run as the harness's user.

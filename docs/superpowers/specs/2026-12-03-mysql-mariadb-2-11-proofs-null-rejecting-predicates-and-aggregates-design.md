# 2-11 - Describer: proofs, predicates that reject null, and aggregates

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 2.  **Needs:** 2-10b.  **Closes:** 2-7's "`ROLLUP` inside a derived table on MariaDB answered more narrowly".

## Goal

Columns the server answers nullable, and that no row can make `NULL`, are described not null: a column of an outer join's nullable side that a predicate turns inner, and `SUM`, `MIN`, `MAX` and `AVG` over a proven argument in a grouped block or in a frame that holds its row.  The joins a predicate turns inner count for 2-10a's sides too, and MariaDB's `ROLLUP` gate gives back what it widened of a `ROLLUP` inside a derived table or a CTE.  Each proof is written in the `proof` event.

Set 1's over-nullable rows of these classes become exact on every image: `left-join-where-notnull`, `t-left-nullreject`, `agg-group` but `gc`, `window-aggregate`, `t-rollup-2`, and MariaDB's `window.id`.

## Today

After 2-10b:

- `MySqlFamilyColumns.Build` gives each column the server's flag (`server`); 2-7's outer-join gate and `ROLLUP` gate (`MySqlFlavour.GatesRollup`, MariaDB) widen some to `heuristic`.
- `Proofs/QueryBlocks.Read(tokens, catalog)` gives each block's select items, its `FROM` tree with each join's kind and its `ON` or `USING` as a token range nothing reads, and its `WITH` list.  A view's item carries its definition's blocks (2-10b).  A reference resolves to one item or none; what the reader does not place gives up the block.
- 2-10a's proof gives an outer-join-gated column back the server's flag, `expression`, when its items stand on preserved sides; it never touches a column the server answered nullable, nor the `ROLLUP` gate.  `Proofs/AGENTS.md`: "a proof only undoes a gate's widening".
- 2-1's `catalog` gives each relation's `Kind` and its columns' `IsNullable`.  `Statements/FamilyTokens` keeps no record of whitespace between tokens.
- `NullabilityProbeTests` (2-7) holds set 2 and set 1's `ROLLUP` rows.  `nullableSource` `catalog` exists: on PostgreSQL, the origin's `NOT NULL` with the origin on no null-extending side.

## Design

### What differs from 2-10a, and why it stays safe

2-10a and 2-10b give back the server's answer where a gate overrode it.  This unit overrides the server, saying not null of a column it answered nullable, and a wrong not null fails at run time.  It stays safe by these rules, which `Proofs/AGENTS.md` states:

- **Only the rules below prove.**  The list is closed, and every near miss the findings measured on all six images ("Rejecting predicates and aggregates") proves nothing.
- **A misread proves nothing.**  Every reference on the path resolves and every block on it is read whole; a token a rule does not expect ends the rule with no proof.
- **The leaves are the catalog and the text, never the server's flag of an inner expression.**  A proof ends at a base table's column whose `IsNullable` is `NO`, a literal, or a rule's own result.  `IS_NULLABLE` is the declaration the server reads for its own flag of `SELECT c FROM t`, so the leaf is as sure as a plain read.
- **Each proof is in the `proof` event**; the probe test still asserts no not null where a `NULL` was seen.

### Predicates that reject `NULL`

**Where they count.**  A conjunct counts for the outer joins of its own block when it is in the block's `WHERE`, or in the `ON` of an inner join (`[INNER] JOIN`, `CROSS JOIN`, `STRAIGHT_JOIN`) whose operands hold the outer join.  **An outer join's `ON` rejects nothing**, for itself or any join inside it (findings: `ON ... AND o.total > 0` lets `NULL` through on all six; the inner half is my call, since the columns stay nullable through the outer join itself and no probe needs it).  `USING`, `NATURAL` and `HAVING` reject nothing (my call: 2-10a leaves a `USING` column unresolved, and no probe has the others).

**The conjuncts.**  A condition splits at `AND` and `&&` outside parentheses and `CASE ... END`; the first `AND` after a `[NOT] BETWEEN` at the same level is the `BETWEEN`'s.  A level holding `OR`, `||`, `XOR` or `:=` gives no conjunct at all: `a AND b OR c` is an `OR`.  A conjunct wholly in parentheses splits again inside them.

**The forms.**  A conjunct rejects `NULL` for an item when it is exactly:

- `r IS NOT NULL`; or
- `a op b`, `op` one of `=`, `<>`, `!=`, `<`, `<=`, `>`, `>=`, and `a` and `b` each one operand: a column reference, a parameter, or a literal other than `NULL` (a number with an optional sign, a string, a hex or bit literal, `TRUE`, `FALSE`).

Each reference operand that resolves rejects for its own item, since a comparison with a `NULL` operand is never true: `o.note = c.name` rejects for `o` and `c`, `o.total > @min` for `o` whatever `@min` holds.  The column's own nullability does not matter: a null-extended row has every column of the side `NULL`, so `WHERE o.note IS NOT NULL` rejects although `note` is nullable.  The selected `o.note` stays nullable by its catalog (my call: a column proved by the filter that tests it is a third rule with no probe).

**Near misses**, proving nothing: `OR` at the level; `NOT` or `!` (my call: `NOT (o.total < 0)` rejects but `NOT (o.total IS NOT NULL)` does not, and no probe needs the rule); `<=>`; `IS NOT TRUE` and every `IS` form but `IS NOT NULL`; an operand that is an expression, `COALESCE(o.total, 1) > 0`; `ALL`, `ANY`, `SOME`; `[NOT] IN`, `LIKE`, `BETWEEN`, `REGEXP` (my call, closed to the brief's list; `NULL NOT IN (empty)` is true); the literal `NULL` (my call, as SQL Server's `RowFilter`).

**The effect.**  An outer join is **inner for the proofs** when a counting conjunct rejects for an item anywhere in its nullable side: in `c LEFT JOIN (o LEFT JOIN p ON ...) ON ... WHERE p.x > 0` both joins are, with `WHERE o.x > 0` only the outer one.  Everything that reads sides reads these kinds, 2-10a's condition 2 included, so a gated column on a side turned inner takes back the server's flag by 2-10a's proof.

### Proven not null

An expression is proven in one of two contexts, as SQL Server's proofs have them: the **rows' context**, the argument of an aggregate without `OVER`, over the block's `FROM` and `WHERE` rows; and the **select's context**, everything else.

- **A literal** other than `NULL`.
- **A column reference** whose item stands on the preserved side of every enclosing outer join of its block, by the kinds above, and whose column is proven: of a `BASE TABLE`, when its `IsNullable` is `NO`; of a derived table, a CTE or a view, when its item (by position for a view) is proven in the select's context of its block, in every member of a set operation.  A recursive CTE, a `SYSTEM VIEW`, a `SEQUENCE`, a `JSON_TABLE` and a relation the catalog did not answer prove nothing.
  In the select's context the block must also be neither a `ROLLUP` block, whose total rows hold the grouping columns `NULL`, nor **possibly grouped**: no `GROUP BY`, and in its select list, `HAVING` or `ORDER BY`, outside subqueries and `OVER` clauses, a `HAVING` or a call not followed by `OVER`, but `CAST(` and `CONVERT(` written as bare, unqualified words (a qualified `app.cast(` may be a stored aggregate); and also a call inside a subquery whose arguments are only references to this block, `(SELECT SUM(c.price))`, and a call inside an `OVER` clause's `ORDER BY` or `PARTITION BY`, each of which groups this block (found by the review of these specs).  `SELECT id, MAX(x) FROM t` gives `id` `NULL` over no rows, and MariaDB's stored aggregates and both engines' loadable ones are called by a bare name, so any other call may group (my call; 2-12's built-in functions join `CAST` and `CONVERT`).
- **An aggregate**, below.

Nothing else proves here; 2-12 adds its total functions.

### Aggregates

An item whose whole expression is `F(x)` or `F(DISTINCT x)`, `F` one of `SUM`, `MIN`, `MAX`, `AVG`, is proven when `x` is, and:

- **without `OVER`**, `x` in the rows' context: the block has `GROUP BY`, and no `ROLLUP` unless the check of "`ROLLUP`" holds.  A group exists only for a row.  With no `GROUP BY` there is one row over possibly none, so an ungrouped aggregate in a derived table stays nullable though the outer block groups (findings).
- **with `OVER (...)`**, `x` in the select's context, since a window runs over the result rows; `F` may also be `FIRST_VALUE` or `LAST_VALUE` (my call: each returns one row's value unchanged, and `window-aggregate.fv` needs it).  The frame must hold the current row: no frame clause, whose default holds it with or without `ORDER BY`; `ROWS` with a start of `UNBOUNDED PRECEDING`, `CURRENT ROW` or `n PRECEDING` and an end, `CURRENT ROW` when none is written, of `CURRENT ROW`, `n FOLLOWING` or `UNBOUNDED FOLLOWING`, `n` an unsigned integer literal; `RANGE` with those bounds but no `n` (my call: an offset over a `NULL` key was not measured).  `ROWS BETWEEN 2 FOLLOWING AND 3 FOLLOWING` proves nothing (findings), nor do a named window, `EXCLUDE`, or `RESPECT`/`IGNORE NULLS` (my call).

**The call must be the built-in.**  Without `IGNORE_SPACE`, `SUM (x)` calls a stored function `sum` of the current database, which may return `NULL`.  So `F` must touch its `(`, and `FamilyTokens` gains whether anything stood between a token and the one before.  A qualified `db.sum(x)` is never `F`.

**Not here.**  `COUNT`: the server answers it not null (set 1's `count`), and its proofs, in a scalar subquery and under `ROLLUP`, are 2-12's.  `GROUP_CONCAT` builds a string that, like `CONCAT`, may pass `max_allowed_packet`, so `agg-group.gc` is 2-12's to measure (my call).  The other aggregates, `NTH_VALUE`, `LAG`, `LEAD` and `GROUPING` are not on the list.

### `ROLLUP`

- **An aggregate under `ROLLUP`** (`WITH ROLLUP`, or MySQL's `GROUP BY ROLLUP (...)`) is proven as under `GROUP BY` only if no image writes a total row over no rows: a total aggregates the union of its groups, never empty, but a grand total over an empty input, as the standard's grouping sets give, would hold `SUM` `NULL`.  **The first check**, on all six images: `SELECT status, SUM(price) FROM customers WHERE 1 = 0 GROUP BY status WITH ROLLUP`, MySQL's `ROLLUP (status)` form, and both in a derived table, return no row.  If one returns a row, `ROLLUP` stays the brief's near miss, `t-rollup-2.s` is left for 2-12, and the plan tells the owner.  The extension is my call: the brief says "no `ROLLUP`", yet the findings put `t-rollup-2.s` among this unit's rows.
- **A grouping column under `ROLLUP`** is never proven; `t-rollup-2.status` and `.name` stay nullable.
- **`COUNT` under MariaDB's gate** stays widened here: 2-12 proves `COUNT` in every block, `ROLLUP` included, and so gives back set 1's three (`rollup.n`, `t-rollup-2.n`, `rollup-expression.n`).
- **A `ROLLUP` inside a derived table or a CTE**: when the reader places every `ROLLUP` of the statement in such blocks, the gate's widening is undone for every column (findings: MariaDB right there).  Anywhere else it keeps the gate: not measured.
- A column both gates widened is narrowed only when each widening is undone.

### Order, sources and the event

In `MySqlFamilyColumns.Build`, after the gates: the join kinds are read once; 2-10a's and 2-10b's undo runs with them; the `ROLLUP` undos run; then every column still nullable is tried at its result position, through every block as 2-10a resolves it; then the table match.

**`nullableSource`** of a proven column (my call):

- **`catalog`** when the proof is a chain of bare references to a base column that is the column's 2-1 origin.  It is what `catalog` means on PostgreSQL, the origin's `NOT NULL` with the origin on no null-extending side.  `left-join-where-notnull.total` is `catalog`.
- **`expression`** otherwise: an aggregate, or a base column 2-1 dropped as the origin (MariaDB's derived tables).

The schema's `catalog` gains "on MySQL and MariaDB, the origin is declared NOT NULL and the query's text proves it on no null-extending side, always with nullable false"; `expression` gains "or that the column can never be NULL".  Live at merge.

**The `proof` event** gains rules: `rejected`, naming each join made inner, its item and where its conjunct stood (`where`, or the `on` of an enclosing join); `aggregate`, `window`, `base-column`, `rollup-inner`.  A column the server answered nullable that is a bare reference or one of the aggregates, and not proven, gets its first reason: `nullable-side <item>`, `catalog-nullable <relation.column>`, `ungrouped`, `rollup`, `possibly-grouped`, `frame`, `not-built-in`, `unresolved <reference>`.  Other nullable columns write nothing (my call: not a line per column).

No flavour member: each rule serves both engines, and the `ROLLUP` undos read 2-7's `GatesRollup`.

## Fixtures

No new object in `schema.sql` (the plan adds a column 2-1's tables lack).  Recorded on both engines:

| Case | Holds |
|----|----|
| `reject-is-not-null`, `reject-comparison` | Set 1's `left-join-where-notnull` (`catalog`) and `t-left-nullreject` |
| `reject-parameter`, `reject-nullable-column` | `WHERE o.total >= @min`; `WHERE o.note = c.name`, `o.total` proved and `o.note` kept |
| `reject-inner-on` | `(c LEFT JOIN o ON ...) JOIN customers c3 ON c3.id = c.id AND o.total > 0` |
| `reject-nested` | `o LEFT JOIN customers c2` on a nullable side, `WHERE o.total > 0`: `o` proved, `c2` kept |
| `reject-derived` | A derived table turned inner: base column proved, literal given back by 2-10a |
| `reject-own-on`, `reject-or`, `reject-not`, `reject-null-safe`, `reject-is-not-true`, `reject-coalesce` | The findings' near misses: kept, each with its reason |
| `aggregate-grouped`, `aggregate-nullable-argument`, `aggregate-ungrouped` | Set 1's `agg-group` (`gc` kept), `agg-group-nullable`, `agg-nogroup` |
| `aggregate-derived-grouped`, `aggregate-derived-ungrouped` | `SUM` in a derived table, grouped (proved) and ungrouped with the outer grouping (kept) |
| `aggregate-rejected-side` | `SUM(o.total)` grouped by `c.id` with `WHERE o.total > 0` |
| `aggregate-spaced` | `SUM (price)`: kept, `not-built-in` |
| `implicit-grouping` (MariaDB) | `SELECT c.id, MAX(c.price) FROM customers c`: `id` kept; MySQL's default mode refuses it (`1140`) |
| `window-aggregate`, `window-empty-frame` | Set 1's, with `ROWS BETWEEN 1 PRECEDING AND 1 FOLLOWING`; the findings' `2 FOLLOWING AND 3 FOLLOWING` |
| `window-base-column` | Set 1's `window`: MariaDB's `id` proved, `catalog` |
| `rollup-aggregate` | Set 1's `t-rollup-2`: `s` proved, grouping columns kept |
| `rollup-in-derived` | MariaDB's gate undone |
| `rollup-function-form` (MySQL) | `GROUP BY ROLLUP (status)` with `SUM` |

## Tests

- **Unit**, over tokens and a scripted catalog: the splitter (`BETWEEN`, `CASE`, `OR`, `||`, `XOR`, `:=`, `&&`); each form, operand and near miss; each place a conjunct counts or not; nested joins; both contexts; each relation kind as a leaf; set operations; each aggregate and frame with its near misses; each `ROLLUP` rule under each flavour, both gates on one column; the sources; the event, with no text of a definition.
- **Replay** of the cases; every family case is recorded again and changes only where a proof narrows.
- **Database**, linked, on default and floor, and on MariaDB 11.4 and 11.8 locally before the push:
  - `NullabilityProbeTests` gains the rest of set 1 (`probes/nullability-1.md`, each engine's sections) with each column's truth, and the findings' statements of "Rejecting predicates and aggregates" with a condition that never matches, so the near misses show a `NULL`.  Set 1's over-nullable columns become 14 on MySQL, 15 on MariaDB 10.11 and 11.4, 14 on 11.8 and 12.3, all 2-12's (`literals.u`, `division.d`, `expr-notnull`, `cast-conv`, `intersect.name`, `scalar-subquery.n`, `cte-recursive.n`, `generated.g2`, `json`, `t-rollup-mysql-grouping.g`, `seq-nextval.n`, `agg-group.gc`), one more if the `ROLLUP` check fails, and on MariaDB the three `COUNT` columns its `ROLLUP` gate widened, which 2-12 gives back.  Set 2 does not move: `outer-select-absorbing` is 2-12's.  The no-wrong-not-null assertion is unchanged.
  - The `ROLLUP` check, on every image, so a version that writes a total over no rows fails here.
  - A stored function `sum` in the fixtures' database, called as `SUM (price)` in a grouped query: the column stays nullable.

## Documents

- `docs/architecture/mysql-describer.md`: "Proofs" gains "Predicates that reject `NULL`", "Proven not null", "Aggregates" and "`ROLLUP`", with the forms each leaves for 2-12's parity table.
- `src/SqlSource.Tool/Describing/MySql/Proofs/AGENTS.md`: "a proof only undoes a gate's widening" becomes "a proof undoes a widening, or proves not null by the closed rules of the architecture page"; a leaf is a catalog `NOT NULL`, a literal or a rule's result, never the server's flag of an inner expression; a level with `OR`, `||`, `XOR` or `:=` gives no conjunct; an outer join's `ON` rejects nothing; an aggregate's name touches its `(`.
- `schemas/sidecar-v1.schema.json`: `catalog` and `expression`.
- `phase-2-describer.md`: the 2-11 brief gains `FIRST_VALUE`, `LAST_VALUE`, the frames, the `ROLLUP` rules and `GROUP_CONCAT` left to 2-12.
- `docs/tech-debt/`: none; 2-12 records what stays over-nullable, as 2-7 and 2-10b say.
- The templater's corpus, for the new `query.sql` files; `tools/describe-end-to-end.sh` writes the family's sidecars again.

## Out of scope

- Total functions, absorbing expressions, `COUNT`, recursive CTEs, `GROUP_CONCAT`, `GROUPING`, `INTERSECT` and `EXCEPT` read by their own rules: 2-12.
- A column proved by its own filter, `NOT`, `IN`, `LIKE`, `BETWEEN`, `HAVING`, named windows, `RANGE` offsets: no probe has them; 2-12's record names them.

## Left to the plan

- Names of types, members, the event's words and tests; each case's SQL; whether the splitter and the walk are types of their own.

## Risks and checks first

- **The `ROLLUP` check** decides a rule: run it first, and if a total row appears, drop the `ROLLUP` half and tell the owner before going on.
- **The spaced call**: confirm on defaults and floors that `SUM (price)` calls a stored `sum` when one exists; under `IGNORE_SPACE` the rule only proves less.
- **The default frame**: confirm on all six that `SUM` over a not-null argument with `ORDER BY` and no frame, over duplicate and `NULL` keys, is never `NULL`.
- **Implicit grouping**: if MariaDB flags `implicit-grouping`'s `id` not null, that is a wrong flag no gate catches; bring it to the owner before going on.
- **Precedence**: `HIGH_NOT_PRECEDENCE` and `PIPES_AS_CONCAT` change `NOT` and `||`, and neither reaches a rule.  An operator the splitter does not know ends the level, never joins a conjunct.
- **2-10a's walk is shared**: read each `nullable` the join kinds change in the recorded cases before accepting it.

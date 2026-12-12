# 2-12 - Describer: proofs, total functions and subqueries

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 2.  **Needs:** 2-11 (and through it 2-10b, 2-10a and 2-7).  **Closes:** the nullability of phase 2: the parity table of the architecture page, and a tech-debt item for what stays over-nullable.

## Goal

The over-nullable answers 2-10a to 2-11 leave are narrowed where a proof holds: a closed list of functions the findings could not make return `NULL`, over proven arguments; `COUNT` in a scalar subquery; a recursive CTE whose members are proven; `INTERSECT`; and a widened column that absorbs a `NULL`.  No column of either probe set is described not null where a `NULL` can be, on any image, and what stays over-nullable is listed and recorded as tech debt.

## Today

After 2-11 (its spec; 2-10b as its brief leaves it; risk 4):

- `MySqlFamilyColumns.Build` runs the gates (2-7), 2-10a's and 2-10b's undo, 2-11's `ROLLUP` undos, then tries every column still nullable.  A proven column is `catalog` when its proof is a chain of bare references to its own 2-1 origin, `expression` otherwise.
- `Proofs/QueryBlocks` (2-10a, 2-10b for views) resolves each reference to one item or none.  `FamilyTokens` records whether whitespace stood before a token (2-11).
- 2-11's **proven not null**, in the rows' context (an aggregate's argument) and the select's context: a literal; a reference on preserved sides, after its null-rejected joins turn inner, to a base column `NOT NULL` by the catalog or to a proven item of a derived table, CTE or view, but in the select's context of a `ROLLUP` block or a **possibly grouped** one (no `GROUP BY` and a call not followed by `OVER` but `CAST(` and `CONVERT(`); `SUM`, `MIN`, `MAX`, `AVG` grouped, under `ROLLUP` if its first check holds, and windowed with `FIRST_VALUE` and `LAST_VALUE` over a frame holding the row.  A recursive CTE proves nothing.  It leaves `COUNT` to this unit.
- `NullabilityProbeTests` holds both sets, set 1 over-nullable in 14 columns on MySQL and 15 on MariaDB 10.11 and 11.4, 14 on 11.8 and 12.3, plus MariaDB's three gated `COUNT` columns (one more each if 2-11's `ROLLUP` check failed).

## Design

### What is proven

2-11's proven not null, its two contexts, leaves and exclusions unchanged, gains:

1. **An entry of the list** below, its arguments proven in the same context and meeting the entry's conditions.
2. **`COUNT`**, **`COUNT` in a scalar subquery**, **a recursive CTE's column** and **an `INTERSECT`'s column**, by their rules below.

The listed names, but `COUNT`, join `CAST(` and `CONVERT(` among the calls that do not make a block possibly grouped, and so do `COALESCE(` and `IFNULL(` (owner, 2026-12-12, on the review of these specs): each is a built-in that groups nothing, and no stored function shadows one written as a bare word touching its parenthesis.  Each exemption, `CAST(` and `CONVERT(` included, holds only for that bare, unqualified form: a qualified call (`app.ifnull(`, `app.coalesce(`, `app.cast(`) reaches a stored function of that name, which may be an aggregate, and makes the block possibly grouped (measured by the review of these specs on `mariadb:12.3.4` with a stored aggregate `ifnull`); the unit tests hold each qualified near miss.  So `v_c`'s definition, whose select list holds `COALESCE(email, 'none')` beside `UPPER(name)` and `CONCAT(name, 'x')`, is not possibly grouped, and its `up` and `cc` can be proven; a unit test over that definition holds it.  Never proven: a parameter, `CAST(@p AS t)` included (decision 17), since generated code may send `NULL`; a user variable; any other subquery or window function; an unlisted function.

**A proven column** is `nullable` false, with 2-11's source: `catalog` for a chain of bare references to its own origin, `expression` for everything this unit adds.  It is the outline's second kind of proof, "a class that 0-1c tried and failed to make `NULL`".

### The list

Closed: an entry is added only with a measurement on all six images in the findings and a test on both engines, never by reasoning.

| Entry | Engines | Conditions | Measured by |
|----|----|----|----|
| `UPPER(x)`, `LOWER(x)` | both | `x` proven, of a string or binary type of 2-2, the kinds 0-1c tried (my call) | the findings |
| `CONCAT(x, ...)` | both | every argument proven and bounded, the result's greatest length below the bound | the findings |
| `CAST(x AS CHAR)`, `CONVERT(x, CHAR)` | MySQL | `x` proven, of a numeric, temporal, `char`, `varchar` or text type | the findings |
| the same | MariaDB | `x` proven and bounded, its greatest length below the bound | the findings |
| `CAST(x AS CHAR(n))`, `CONVERT(x, CHAR(n))` | both | MySQL as above; MariaDB `x` proven, `n` × 4 below the bound | the findings |
| `x + y`, `x - y`, `-x`, `x * y` | both | operands proven, of an integer type | this unit (risk 1) |
| `COUNT(...)`, with or without `OVER` | both | none: any argument, any block, under `ROLLUP` too | set 1's `count`, `window`, `rollup` and `t-rollup-2` rows |

- **Dropped**, with no condition 0-1c failed to make `NULL` under: `CAST(... AS DATE)`.  Not listed, so nullable: `/`, `DIV`, `%`, `CONVERT(... USING ...)`, `CONCAT_WS`, any other `CAST`, `UUID()`, `GROUPING`, the JSON functions, `NEXT VALUE FOR`.
- **The difference is a flavour member**, `MySqlFlavour.BoundsCastToChar`, true for MariaDB: its `CAST AS CHAR` is `NULL` past the packet under a strict mode and keeps invalid bytes; MySQL's is `NULL` for invalid bytes, never past the packet.
- **A listed name** is a bare word, in any case, touching its `(` by 2-11's whitespace member, as an aggregate's must: `UPPER (x)` may call a stored function `upper`, and a qualified or quoted name is one.  A view's definition may write `cast(x as char charset utf8mb4)`: `CHARSET` or `CHARACTER SET utf8mb4` after `CHAR` reads as the plain form, `utf8mb4` being the driver's connection set; any other set proves nothing (my call; risk 3).
- **Integer arithmetic and `COUNT`** go beyond 0-1c's candidates (my call): arithmetic is there for the brief's recursive CTE (`n + 1`), only if risk 1 finds overflow an error, never `NULL`, on all six; otherwise `cte-recursive` joins the tech-debt item.

### The bound

**The bound is 1,024 bytes, the least `max_allowed_packet` either engine accepts** (my call; risk 2).  The describer cannot see the server a query runs on, and its own server's value would make an entry differ between a developer's machine, CI and production, failing `describe --check`, and let a smaller production setting put a `NULL` into a non-nullable property.  1,024 holds everywhere.

**A greatest length** is in characters at four bytes each (my call): the longest character of `utf8mb4`, the connection's set, and of any set either engine has, so the bound needs no collation aggregation; a `latin1` result pays for it.  From 2-2's types:

- `char(n)`, `varchar(n)`, `binary(n)`, `varbinary(n)`: `n`.  `tinytext`, `tinyblob`: 255.  Larger text and blob types, `enum`, `set`, `bit`, `json`, spatial types, `vector`, MariaDB's `uuid` and `inet` types, `float` and `double`: not bounded.
- Integers: 4, 6, 8, 11, 20 (`tinyint` to `bigint`, signed or not); `decimal(p,s)`: `p` + 2; `date` 10; `time` 10, `datetime` and `timestamp` 19, each with `fsp` + 1 when it has `fsp`; `year` 4.
- A literal: its characters or bytes.  `CONCAT`: the sum.  `UPPER`, `LOWER`, `CAST` to `CHAR`: the argument's; to `CHAR(n)`: `n`.  Arithmetic, `COUNT`: 20.  A reference: its source's; a recursive CTE's column: not bounded.

So `CONCAT(name, 'x')` over `VARCHAR(100)` is 404 bytes and proven; `CONCAT(v255, 'x')`, 1,024, is not.

### `COUNT` in a scalar subquery

A scalar subquery is proven when it is one block, not a set operation, whose select list is one item that is exactly `COUNT(...)` with no `OVER`, and which has no `GROUP BY`, `HAVING`, `LIMIT`, `OFFSET` or `WINDOW`.  With no `GROUP BY` it returns one row; each excluded clause can return none, and so `NULL`.  It is an integer operand for arithmetic.

### A recursive CTE

For `WITH RECURSIVE r`, a set `S` starts as every column of `r`.  Each pass reads every member, with references to `r` resolved to its columns and those in `S` taken as proven, and removes from `S` each column a member does not prove.  When a pass removes nothing, `S` is proven.  Sound by induction: each row comes from an anchor or from a recursive member over earlier rows.  `r` on a nullable side proves nothing, by 2-11's sides.  `cte-recursive.n` is proven: `1`, then `n + 1`.

### Set operations

A set operation of `INTERSECT` alone proves a column when **one** member does, each result row being a row of every member (my call; set 1's `intersect`, over-nullable on MariaDB).  Any other, a mix included, needs every member, as in 2-10a; `EXCEPT` gets no first-member rule (my call: not measured).

### A widened column that absorbs a `NULL`

A column the outer-join gate widened, which the server flagged not null, takes the server's answer back, `expression`, when its expression in the block that computes it is `COALESCE(...)` or `IFNULL(...)` with a proven argument, or `x IS NULL` or `x IS NOT NULL` for any `x`, and every block above reads it from an item on the preserved side (2-10a's path).  Set 2's `outer-select-absorbing` (`COALESCE(v.lit, 'z')`, `v.lit IS NULL`, `IFNULL(v.ce, 'q')`) is not null on all six with every `v` `NULL`, as set 1's `coalesce` is.  These forms only restore the server's not null: they are no argument of an entry (my call: their arguments' edges were not tried).

### `ROLLUP`

2-11's rule stands: a `ROLLUP` block proves no reference in the select's context, so set 1's `rollup-expression` (`UPPER(name)`) stays nullable, and its aggregates take its first check.  `COUNT` is proven there whatever that check finds, since a total row over no input still counts 0, undoing MariaDB's `ROLLUP` gate for set 1's three `COUNT` columns (my call: it held a count in every super-aggregate row measured).  A column both gates widened is narrowed only when each widening is undone, as in 2-11.

### Where it applies

Every statement with columns, 2-8's `RETURNING` rewrite included.  The `proof` event gains rules (`concat 404`, `scalar-count`, `recursive`, `intersect`, `absorbs`) and, where a rule was reached and failed, a first reason (`unlisted <name>`, `bound <bytes>`, `parameter`); inside a view's definition the reason is `unlisted in view <schema.name>`, as 2-10b's are, since no token of a definition reaches an event (2-10b, 2-9), and the event's tests hold that no reason carries text of a definition.

### The parity table

`docs/architecture/mysql-describer.md` gains "Parity with the research": each row of the research's "Probe by probe", with what the describer answers and why.

| The research's row | Answer now, and why |
|----|----|
| Plain column; base column through an outer join | exact: the server, and the gate for MariaDB's lost base columns |
| Computed column of a view, derived table or CTE through an outer join | exact: the gate, narrowed on a preserved side by 2-10a and 2-10b |
| Outer join made inner by `WHERE`; grouped `SUM`, `MAX`, `MIN`, `AVG`; `SUM OVER`, `FIRST_VALUE`; a plain column in a windowed query | exact: 2-11 (the plain column by the server on MySQL) |
| `COUNT`, ungrouped aggregates, `COALESCE` and kin, nullable functions, arithmetic, views without an outer join, `EXISTS`, ranking and offset windows, `JSON_TABLE` | exact: the server; the absorbing rule and `COUNT` undo a gate |
| Grouped `GROUP_CONCAT`; `id / 2`; `NEXT VALUE FOR` | over-nullable: not listed |
| Literals | exact, but `UUID()` over-nullable on MySQL and MariaDB 10.11 and 11.4: not listed; not null from 11.8 by the server.  `NOW()` is not null everywhere; only its type moves by version |
| `CONCAT`, `UPPER`, `CAST AS CHAR`, `CONVERT CHAR(5)`; `CAST AS DATE` | exact within the bound: the list; `CAST AS DATE` truly nullable |
| `UNION`, `INTERSECT`; scalar subquery with `COUNT`; recursive CTE | exact: their rules |
| Generated columns | exact, but an undeclared `a * 2` over-nullable: the generation expression is not read |
| `WITH ROLLUP` | exact: the server on MySQL; MariaDB's gate, `COUNT` by this unit, `SUM` by 2-11 if its first check held, else over-nullable |
| MariaDB's `RETURNING` | the real execution's: 2-8's rewrite, through the proofs |

The findings' `JSON_OBJECT`, `JSON_ARRAY` and `GROUPING` join it, over-nullable.  The page lists each over-nullable column of the probe sets with its reason.

### The counts

The findings' "The counts", after this unit:

| Server | Set 1: columns, exact / over-nullable / wrong | Set 2 |
|----|----|----|
| MySQL 8.4, 9.7 | 160: 153 / 7 / 0 | 195: 195 / 0 / 0 |
| MariaDB 10.11, 11.4 | 153: 146 / 7 / 0 | 195: 195 / 0 / 0 |
| MariaDB 11.8, 12.3 | 153: 147 / 6 / 0 | 195: 195 / 0 / 0 |

Set 1's seven on MySQL: `agg-group.gc`, `literals.u`, `division.d`, `generated.g2`, `json.jo` and `.ja`, `t-rollup-mysql-grouping.g`.  MariaDB's: the same without `GROUPING`, with `seq-nextval.n`, and without `literals.u` from 11.8.  If 2-11's `ROLLUP` check failed, `t-rollup-2.s` is one more on every image.  This unit narrows, of 2-11's 14 or 15, `expr-notnull` (4), `cast-conv`, `scalar-subquery.n`, `cte-recursive.n` and MariaDB's `intersect.name`, and MariaDB's three gated `COUNT` columns; of set 2, the six `up` and `cc` of its controls and the three of `outer-select-absorbing`.

## Fixtures

`schema.sql` of both folders gains a table of `NOT NULL` columns for the list: `n INT`, `p DECIMAL(10,2)`, `dt DATETIME(6)`, `v255 VARCHAR(255)`, `s TEXT`, `vb VARBINARY(16)`.  Recorded on both engines:

| Case | Holds |
|----|----|
| `proof-functions` | `UPPER(s)`, `LOWER(vb)`, `CONCAT(n, 'x', dt)`, `CAST(n AS CHAR)`, `CAST(dt AS CHAR)`, `CONVERT(s, CHAR(10))`: proven; `CAST(vb AS CHAR)` proven on MariaDB alone, `CAST(s AS CHAR)` on MySQL alone; `CONCAT(v255)` proven at 1,020 bytes, `CONCAT(v255, 'x')` not at 1,024; `CONCAT(s, 'x')`, `CAST(dt AS DATE)`, `n / 2`: nullable |
| `proof-function-near-misses` | `CAST(@p AS CHAR(5))`, `upper` qualified by the database, `CONCAT` over a nullable column and over a nullable side, `UPPER(name)` under `ROLLUP` |
| `proof-scalar-count` | Set 1's `scalar-subquery`; the same `COUNT` with `GROUP BY`, `HAVING`, `LIMIT` each: nullable |
| `proof-recursive-cte` | Set 1's `cte-recursive`; an anchor of a nullable column, and a member reading `r` on a nullable side: nullable |
| `proof-set-operations` | Set 1's `intersect`; a `UNION` and an `EXCEPT` with a nullable member: nullable |
| `proof-absorbing` | Set 2's `outer-select-absorbing`; `COALESCE(v.lit, v.ce)`, no proven argument: kept widened |
| `proof-rollup-count` | Set 1's `rollup` and `rollup-expression`: `n` proven, `status` and `un` nullable |
| `proof-spaced-call` | `UPPER (name)` beside a stored function `upper` of the fixtures' database: nullable |

## Tests

- **Unit**, over tokens and a scripted catalog: each entry, condition and near miss on each flavour; the length table and the bound's edge; a listed name qualified, quoted, spaced from its `(`, and in each `charset` spelling; a listed call leaving a block not possibly grouped, `COUNT` making it so; the parameter; the scalar subquery's exclusions; a recursive pass that removes a column; `INTERSECT` alone, mixed, `EXCEPT`; the absorbing rule against a server's nullable; `ROLLUP`; the event's reasons.
- **Replay** of the cases; every family case is recorded again and changes only where a column is proven.
- **Database**, linked, on default and floor in CI, on MariaDB 11.4 and 11.8 locally before the push:
  - `NullabilityProbeTests` gains no statement (2-11 added the rest of set 1), its expectations moved to the counts above (`literals.u` by version), which it asserts; its no-wrong-not-null assertion is unchanged.
  - A test of the list repeats 0-1c's attempt (zero dates, invalid bytes, long texts) at a `max_allowed_packet` of 1,024: each form within its conditions shows no `NULL` and is described not null; each outside is described nullable, with a `NULL` where the findings saw one.  It sets a global, so runs alone and restores it (risk 5).

**Done when**: no wrong not null on either probe set on any pinned image; the remaining over-nullable columns are in the architecture page with reasons; the tech-debt item is in.

## Documents

- `docs/architecture/mysql-describer.md`: "Proofs" gains the list, the bound, the subquery, recursive, set-operation, absorbing and `ROLLUP` rules; "Parity with the research", with the counts and each remaining column.
- `Describing/MySql/Proofs/AGENTS.md`: the list is closed, an entry needing a measurement in the findings and a test on both engines; a listed name touches its `(`; the bound is 1,024 whatever the server says; a parameter is never proven.  The schema's `catalog` and `expression` need nothing beyond 2-11's.
- `docs/tech-debt/`: a new item at the README's `Next id` when the pull request opens (2-6 takes one before it), "The MySQL and MariaDB describer answers nullable for columns that cannot be NULL", in TD-0051's sections, impact Low, with its row.  Problem: set 1's seven or six above with their reasons, and the forms 2-11 left with no probe (a column proved by its own filter, `NOT`, `IN`, `LIKE`, `BETWEEN`, `HAVING`, named windows, `RANGE` offsets); `NullabilityProbeTests` holds the counts.  Why: an entry needs a measurement, and noise is safe.  Proposed fix: measure and list `JSON_OBJECT`, `JSON_ARRAY`, `UUID()`, `GROUPING`, `NEXT VALUE FOR`, `GROUP_CONCAT`, `/` by a non-zero literal; 2-11's forms above; a generated column's `GENERATION_EXPRESSION`, a new member of `catalog`; the result's real character set in the bound; and, if 2-11's `ROLLUP` check failed, aggregates under `ROLLUP` over a non-empty input.  Trigger: the realistic corpora of 5-7 and 5-8, or the owner.  Its `site/` limit is 6-2's and 6-3's.
- `verified-findings.md`: a section for risks 1 and 2, and its line in "What changes".
- The outline: "a class that 0-1c tried" becomes "a class the findings tried"; "The list of total functions in 2-12" leaves "Left to the builder".
- The templater's corpus, for the new `query.sql` files.

## Out of scope

- What the tech-debt item lists; a realistic corpus's noise budget (5-7, 5-8); `CAST AS DATE`, rightly nullable.

## Left to the plan

- Names of the flavour member, the expression reader (its own type or part of `QueryBlocks`), the event's words and the tests.
- How the test of the list holds its global: a collection run alone, or a container of its own.

## Risks and checks first

1. **Integer overflow**: measure `+`, `-`, unary `-` and `*` at the edges of `BIGINT` and `BIGINT UNSIGNED`, under an empty `sql_mode`, the default and `TRADITIONAL`, and with `NO_UNSIGNED_SUBTRACTION`, on all six.  Error 1690 everywhere puts arithmetic on the list; a `NULL` anywhere drops it, with the counts and the tech-debt item moved by `cte-recursive`.
2. **The packet's floor**: `SET GLOBAL max_allowed_packet` to 512 and 1,000 reads back 1,024 on all six.  A lower floor lowers the bound.
3. **The server's spelling** of each listed form in a view's definition, on each default image: a view of each form, read from `VIEW_DEFINITION`.  A spelling the reader does not take proves nothing.
4. **Read what 2-10b and 2-11 merged**: the reader of definitions, the contexts and the possibly-grouped rule, the result of 2-11's `ROLLUP` check (it decides `t-rollup-2.s`), the event and the probe test.  This unit adds to 2-11's rules and replaces nothing.
5. **The attempt sets a global**: read first how 1-3a's harness shares a container; at 1 KiB the test's own statements must fit, as 0-1c's did.
6. **Size**: past 1,500 lines before the subquery, recursive and set-operation rules, stop and bring the owner a split: 2-12a the list and bound, 2-12b the rest.

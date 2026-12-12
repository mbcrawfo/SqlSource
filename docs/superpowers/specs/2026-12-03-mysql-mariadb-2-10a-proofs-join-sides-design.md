# 2-10a - Describer: proofs, which side of which join, in the statement's own text

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 2.  **Needs:** 2-7.  **Closes:** nothing.

## Goal

A column the outer-join gate widened is narrowed back to the server's answer when the statement's own text proves that everything it is made of stands on the preserved side of every outer join between it and the result.  A statement that reads a view keeps the gate's answer until 2-10b.  A proof never makes a column not null on its own: it only removes the gate's widening, and where the reader is unsure it proves nothing.

This unit builds the reader that 2-10b, 2-11 and 2-12 extend: the structure of a statement's query blocks, their joins and their columns.

## Today

After 2-7:

- `MySqlFamilyColumns.Build` widens, when the outer-join gate fires, each column that has no base-table origin and that the server flagged not null, to `nullable` true, `heuristic`; and on MariaDB every such column when `ROLLUP` is a token.  It writes the `gate` event.
- `Statements/TableReferences.Read(tokens)` (2-1) gives each query block's `WITH` names and its `FROM` items: a named relation with its alias, a derived table with its block and alias, a parenthesised group, and the words between neighbouring items.  A stretch it cannot place is marked unknown.
- 2-1's `catalog` answer gives each named relation's kind and columns.
- SQL Server's text proofs live in `src/SqlSource.Tool/Describing/SqlServer/Proofs/`, with the rule "a misread must prove nothing" in their `AGENTS.md`; a proved column gets `nullableSource` `expression`.

## Design

### The reader

`Proofs/QueryBlocks.Read(tokens, catalog)`, in a new folder `Describing/MySql/Proofs/`, widens 2-1's `TableReferences` into a tree; it does not read the text a second way.

- **A block** is a `SELECT` with its select list, its `FROM` tree, and its `WITH` list; a set operation (`UNION`, `UNION ALL`, `INTERSECT`, `EXCEPT`) is a block whose members are blocks.
- **The `FROM` tree** is the join structure with each join's kind: `INNER`, `CROSS`, `STRAIGHT_JOIN` and a comma are inner; `LEFT [OUTER]` and `RIGHT [OUTER]`, with or without `NATURAL`, are outer, `RIGHT` read as the mirror of `LEFT`; `{ OJ ... }` is its inner join tree.  Its precedence is the servers': `JOIN` binds tighter than a comma, joins associate to the left, and a parenthesised group is one item.  Each join keeps its `ON` or `USING` as a token range; nothing here reads it (2-11 does).
- **A select item** is its expression as a token range, its name (the alias, or the column's name for a bare reference), and the column references it holds: `q.c` and bare `c`, outside any subquery of the item.
- **Resolution.**  A reference resolves to one item of its block's `FROM` tree: `q.c` to the item whose alias, or whose name when unaliased, is `q`; a bare `c` to the one item whose columns hold `c`, a named relation's columns from the catalog, a derived table's or a CTE's from its select items' names.  A reference that resolves to no item or to more than one, a correlated reference to an outer block, `*` in an item that is not the whole list, and a name of a `USING` column, are unresolved.  `SELECT *` and `q.*` expand to the item's columns in order, leaving out a column whose `EXTRA` holds `INVISIBLE` (MySQL's invisible columns and generated primary key, MariaDB's invisible and system-versioning columns); `*` over a `NATURAL` or `USING` join gives up, since the shared columns come once and first; and an outermost list whose expansion does not have the prepare's count of columns gives up (my call: a position that shifts maps a nullable column onto a preserved item).
- **Names in scope.**  A name of a `FROM` item is first a CTE name in scope, innermost `WITH` first, and only then a relation of the catalog.  In a plain `WITH`, a CTE's name is in scope in the bodies of the CTEs after it and in the block the `WITH` heads, never in its own body or an earlier one's, where the name is the catalog's relation: `WITH a AS (SELECT x FROM b), b AS (SELECT 1 AS x) SELECT x FROM a` reads the table `b` on both engines, and `WITH customers AS (SELECT ... FROM customers c)` reads the base table inside its body (measured by the review of these specs on `mysql:9.7.4.1` and `mariadb:12.3.4`).  Under `WITH RECURSIVE` a CTE's own body sees itself, and an earlier body that names a later CTE makes the reader give up for the block, since the engines differ there (MySQL reads the table, MariaDB the CTE).  A CTE's or a derived table's column list (`WITH r (a, b) AS ...`, MySQL's `(...) AS x (a, b)`) names its columns by position, as 2-10b maps a view's; a list whose count differs from the body's gives up.
- **Engine syntax** that the reader must step over, each a flavour switch where one engine alone has it: `LATERAL` (both; a lateral derived table's references to the items before it are unresolved here), MariaDB's `FOR SYSTEM_TIME ...` after a table, index hints, `PARTITION (...)`.  Each switch is a member of `MySqlFlavour` with a fixture on the engine that has it.

Anything the reader does not place, an unknown stretch of 2-1, a token it does not expect, a block shape it does not know (a window clause's frame is known and skipped), makes the reader give up **for the block**, and a column that passes through a block given up on has no proof.

### The proof

For a column the outer-join gate widened, in a statement whose text reads no view and names no relation the catalog did not answer (2-1 treats such a relation as an unreadable view; my call: a reference into it, qualified or bare, is unresolved, and the statement is `reads-a-view`), the proof holds when:

1. Its result position resolves through every block it passes: the outermost block's item; for a reference into a derived table or a CTE, that block's item of the column's name, recursively; for a set operation, the item at the same position in **every** member.
2. **Every item of the `FROM` trees that the column is made of** stands on the preserved side of every outer join of its block that encloses it.  An item is part of the column when a reference of the column's expression resolves to it, and a derived table or a CTE is part of each of its columns, a literal of it included, since its rows are what the outer block reads: so `x.lit` of `orders o LEFT JOIN (SELECT 'k' AS lit FROM customers) x` is made of `x`, on the nullable side, and has no proof.
3. Every reference resolves.

When it holds, the column takes the server's flag back: `nullable` false, `nullableSource` `expression`.  The server is right on a preserved side for every expression the findings tried ("Nullability", the controls, no outer join on the view's side: exact or over-nullable, never wrong), so its `NOT_NULL` there can be trusted.  A proof does not touch the `ROLLUP` gate's widening, nor a column the server answered nullable.

`expression` and not a new value (my call): it says the tool proved from the query's text that the column cannot be `NULL`, which is what SQL Server's proofs write; the schema's description of `expression` gains "on MySQL and MariaDB, the tool proved from the query's text that the server's answer stands".  Live at merge.

### The event

`proof`, a decision event of `DecisionEvents`: the query, the column, and the path that proved it (each block and the side it stood on), or, for a widened column that kept the gate's answer, the first reason (`reads-a-view`, `unresolved <reference>`, `nullable-side <item>`, `gave-up <block> at <token>`).  So `replay` shows why a widened column is or is not narrowed.

### `AGENTS.md`

`Describing/MySql/Proofs/AGENTS.md`, new: a misread must prove nothing; this unit's proof only undoes a gate's widening, and a later rule that proves a column the server answered nullable (2-11, 2-12) is one of a closed list, each backed by a measurement and a fixture; a new form of syntax is read only with a fixture on each engine that has it.

## Fixtures

The case `proof-cte-scope` holds the review's trigger: `WITH a AS (SELECT h.lit FROM v_lj h), v_lj AS (SELECT 'k' AS lit) SELECT a.lit FROM a`, nothing narrowed; a unit test holds each scoping rule.


Recorded on both engines:

| Case | Holds |
|----|----|
| `proof-derived-preserved` | Probe set 2's `derived-preserved`: the derived table's columns on the preserved side, narrowed |
| `proof-cte-preserved` | The same through a CTE |
| `proof-nested-derived` | Two nested derived tables, preserved at each level: narrowed; and the same with the inner one on a nullable side: kept |
| `proof-right` | A `RIGHT JOIN` whose preserved side is on the right |
| `proof-comma-and-join` | `a, b LEFT JOIN x ON ...`: `a` preserved by precedence |
| `proof-union` | A `UNION` whose members are each preserved, and one whose second member is not |
| `proof-nullable-literal` | `x.lit` of a derived table on the nullable side: kept |
| `proof-gives-up` | A `LATERAL` derived table, a correlated reference, an unresolved bare name: kept, each with its reason |
| `proof-system-time` (MariaDB) | `FOR SYSTEM_TIME ALL` on a preserved table |

## Tests

- **Unit**, over tokens and a scripted catalog: `QueryBlocks` for each join kind and spelling, precedence, `NATURAL`, `{ OJ`, groups, nested derived tables and CTEs, recursive CTEs (the recursive member's references to the CTE itself unresolved), each flavour switch, `*` expansion, and every form it gives up on; the proof's three conditions and each near miss; that a proof never narrows a column the server answered nullable, nor a `ROLLUP` widening.
- **Replay** of the cases; every family case is recorded again and changes only where a proof narrows.
- **Database**: `NullabilityProbeTests` of 2-7 with its expectations moved: set 2's columns that the gate widened and the server had right, in statements that read no view, are narrowed, on every image; none of the columns where a `NULL` was seen is narrowed.  The test's assertion that no column is described not null where a `NULL` was seen is unchanged.  Run on MariaDB 11.4 and 11.8 locally before the push.

## Documents

- `docs/architecture/mysql-describer.md`: "Proofs", with the reader's structure, the proof's conditions and what it gives up on.
- `src/SqlSource.Tool/Describing/MySql/Proofs/AGENTS.md`, new, with the maintenance footer.
- `schemas/sidecar-v1.schema.json`: `expression`.
- `tools/test-scopes.txt` needs nothing: `Proofs/` is under `Describing/MySql/*`.
- The templater's corpus, for the new `query.sql` files.

## Out of scope

- A view's definition: 2-10b.  Predicates that reject `NULL` and aggregates: 2-11.  Functions and subqueries: 2-12.
- The `ON` condition's meaning: the token range is kept for 2-11.

## Left to the plan

- The names of the reader's types and the event's members.
- Whether `QueryBlocks` replaces `TableReferences` or wraps it; 2-1's origins must read the same structure either way.

## Risks and checks first

- **Precedence of the comma** differs from the old MySQL 5.0 rule a text may assume; the servers' rule is the one the reader follows, and `proof-comma-and-join` holds it on both engines.
- **A bare reference's resolution** needs every item's columns: a named relation the catalog did not answer (another database, a temporary table) makes the reference unresolved, not guessed.
- **Size.**  The reader is the largest piece of the phase after 2-6.  If it passes 1,500 lines of source before the proof is written, stop and bring the owner a split (the reader alone, then the proof).

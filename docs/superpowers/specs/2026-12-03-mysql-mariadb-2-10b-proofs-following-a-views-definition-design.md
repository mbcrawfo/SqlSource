# 2-10b - Describer: proofs, following a view's definition

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 2.  **Needs:** 2-10a.  **Closes:** nothing.

## Goal

The reader of 2-10a follows a view into its definition, so that a column of a view, or of a view read inside a derived table, a CTE or another view, is narrowed as a column of a derived table is.  A view's definition is SQL the server wrote: it is lexed under the server's own quoting, read by the same `QueryBlocks` reader, and stands where the view is named.  A definition that cannot be read, or that the reader does not read whole, leaves the gate's answer for every column made of that view.

No existing describer reads a view's definition.  The proof's rule is still 2-10a's: it only undoes the gate's widening, and a misread proves nothing.

## Today

After 2-10a:

- `Proofs/QueryBlocks.Read(tokens, catalog)` gives a statement's blocks, each with its select items, its `FROM` tree with each join's kind, and its `WITH` list.  A reference resolves to one item of its block, `q.c` by alias or unaliased name and a bare `c` by the item's columns: a named relation's from the catalog, a derived table's or a CTE's from its select items' names.  What the reader does not place makes it give up for the block.
- The proof narrows a column the outer-join gate widened when its position resolves through every block, every item it is made of stands on the preserved side of every outer join of its block that encloses it, and every reference resolves; the column then takes the server's flag, `nullableSource` `expression`.  It runs only for a statement whose text reads no view (2-1's first round found none), and the `proof` event gives `reads-a-view` for the rest.
- 2-1's `catalog` answer holds, for each relation of every round, a `MySqlFamilyRelation(Schema, Name, Kind, Definition, Columns)`: `Definition` is `VIEW_DEFINITION` for a view, `""` when the user cannot read it, null for anything else; `Columns` are in `ORDINAL_POSITION` order.  The rounds follow every readable definition down, so the answer already holds each view a statement reads at any depth, and the tables those views read.  2-1 already lexes each readable definition under the server's quoting, for its candidate names and its declared aliases, through `Statements/FamilyTokens` and `TableReferences`.  The `catalog` event writes whether a definition was readable and never its text.
- 2-7's gate fires when the statement or a readable definition holds an outer join, or a view's definition is unreadable (decision 21), and writes the `gate` event.
- `MySqlFlavour.Dialect` is the engine's dialect; `SqlDialectRules.For(SqlDialectChoice)` gives the lexer's rules of a dialect, its options and a server's version.
- `Describing/MySql/Proofs/AGENTS.md` says a misread must prove nothing and a proof only undoes a gate's widening.

## Design

### The definition's tokens

A definition is lexed by `SqlDialectRules.For(new SqlDialectChoice(flavour.Dialect, SqlDialectOptions.None))`: the engine's rules with no option and no server version, whatever the file's options say (my call, the one choice that matches what the server writes).  Both servers print a view's definition from its parse tree with `ANSI_QUOTES` turned off, so every name is backticked and every string is `'...'` with backslash escapes, under any mode of the session that created it (2-1, "a definition is read under the server's own quoting").  A server version of 0 leaves a versioned comment unread, which here is a sign the text is not the server's.

- **One place gives these rules**, and 2-1's reading of definitions for its rounds and origins uses it too, so the two readings of a definition cannot differ.  If 2-1 lexed definitions with other rules, this unit moves it to this one.
- **A definition that lexes into anything the server does not write proves nothing**: a comment, a hint, a parameter use, or a quoted region left open at the end (my call, since a stored definition holds none and each means the rules misread the text).  The reader gives up for the view.
- No flavour member: the same rules serve both engines' printing (below), and a difference that a fixture shows is a member then, as the phase's rule says.

### A view stands where it is named

When `QueryBlocks` meets a named relation whose catalog `Kind` is `VIEW`, its item carries the blocks of the view's definition, read by the same reader over the definition's tokens, as a derived table's item carries its block.  It is read once per describe, however often it is named.

- **A definition is a scope of its own.**  No `WITH` name or alias of the statement reaches into it, and nothing of it reaches out but the view's columns.  A view of a view is the same step again, down to base tables; the rounds of 2-1 end, so does this.
- **Names in a definition carry their database.**  The servers write every table and view of a definition qualified (the findings, "View definitions"), and a reference is looked up in the catalog answer by schema and name, compared as 2-1 compares them under `lower_case_table_names`.  An unqualified relation name in a definition that is not a `WITH` name of the definition makes the reader give up for the view (my call: 2-1's rounds asked such a name in the session's database, and a definition resolves names in the view's own).
- **A three-part reference** `s.t.c` resolves to the unaliased named relation `s.t` of its block.  MySQL writes them in a definition's blocks that read a table unaliased (`` `spike`.`customers`.`id` ``); a user may write one too, so the reader reads it in either text.
- **The forms the servers print** that a user's text rarely holds are read, not given up on: the whole `FROM` in parentheses, `` from (`spike`.`customers` `c` left join (...) `d` on((...))) ``, which is a parenthesised group; `on(` with no space; a charset introducer before a string, `_utf8mb4'k'`, which is a literal and not a bare reference; a stored function called by its qualified name, `` `spike`.`f`(...) ``, which is a call and not a reference.  MySQL writes `` `spike`.`v_lj`.`id` `` and MariaDB `` `v_lj`.`id` `` for the same column of `v_v_lj` (the findings, "View definitions"): the first is a three-part reference and the second a two-part one, and both resolve to `` `spike`.`v_lj` ``.  Anything else the reader does not place gives up, as 2-10a has it.

### A view's column and its definition's item

A view's column maps to its definition's select item **by position**: the `n`th of the relation's `Columns` is the `n`th item of the definition's outermost select list, after 2-10a's expansion of `*`, and for a definition that is a set operation, the item at that position in every member.  When the counts differ the reader gives up for the view.

Names are not compared (my call): a view made with a column list, `CREATE VIEW v (a, b) AS SELECT ...`, keeps the list apart from its definition, whose aliases are then the select list's own, so a match by name would fail where the server's mapping is by position.  Without a column list the aliases are the column names (`` AS `id` ``) and the two agree.

Through a view, the proof's conditions read:

1. A reference into a view resolves, by the column's name among the relation's `Columns`, to its position, then to the definition's item there, recursively through views, derived tables and CTEs.
2. A view is part of each of its columns, as a derived table is, and must stand on the preserved side of every outer join of its block that encloses it; inside the definition, every item the column is made of must stand on the preserved side of every outer join of the definition's block that encloses it.  So `v_lj.id`, `c.id` of `customers c LEFT JOIN (...) d`, is proved, and `v_lj.lit`, `d.lit`, is not.
3. Every reference resolves, in the definition too.

The server's flag stands where the proof holds: on a preserved side it was exact or over-nullable for every column of a view the findings tried ("Nullability", the controls, and the `id` of every probe over `v_lj`).

### What proves nothing

Each of these leaves the gate's answer for every column made of the relation, and the `proof` event names the relation and the reason:

- **An unreadable view**, `Definition` `""` (decision 21): `unreadable-view`.
- **A definition the reader does not read whole**: a lexeme the server does not write, an unqualified name, a count of items unlike the view's, or anything 2-10a gives up on, in any block of the definition: `view-not-read`, with the offset in the definition where it stopped.  A view is read whole or not at all (my call): the definitions are the server's canonical print, so a part the reader cannot place says its idea of that print is wrong, and the brief asks for every column of the view.
- **A relation the catalog did not answer**, in the statement or in a definition: `not-in-catalog`.  Its kind is unknown, so it may be a view (my call: `information_schema` lists only what the user holds a privilege on, so a definer's view can read a view the user cannot see; a temporary table is absent too, and loses its proofs, which costs only narrowing).
- **A `SYSTEM VIEW`**, the catalogs' own: `system-view`.  Its definition is not in the answer, and its columns are rarely what a user's query reads (my call).

A column not made of such a relation is still proved: `x.lit` of a derived table joined inner to an unreadable view stands on its own side.

### `ALGORITHM = TEMPTABLE`

Nothing changes, and the algorithm is not asked (my call).  The algorithm changes how the server evaluates a view, not which of its rows can hold `NULL`, and the proof reasons from the text alone.  The findings' controls show the server right on a materialised nullable side (`view-temptable-left`: every column answered nullable, so the gate widens nothing there and the proof has nothing to undo), and a materialised view on a preserved side is proved as a merged one is; its fixture holds that the server's flag there is the truth.  MySQL's `information_schema.VIEWS` has no `ALGORITHM` column.

### The catalog

Unchanged.  2-1's rounds already hold every readable definition followed down.  `VIEW_TABLE_USAGE` exists on MySQL alone and lists a view's tables only to a user who can read its definition, and `VIEW_COLUMN_USAGE` exists on neither engine (the findings, "The catalog", "View definitions"), so neither would tell the reader more than the definition does; neither is asked.

### The event

2-10a's `proof` event loses `reads-a-view` and gains the reasons above.  A path through a view writes the view's schema and name and the column's name as the catalog gives it.  **No text of a definition reaches an event, a log or a message**: no alias, reference or token of it, only the relation's name, a reason, and an offset (my call, keeping 2-1's rule for the `catalog` event until 2-9 says what of a definition may reach a log).  So a reason found inside a definition reads `nullable-side in view <schema.name>`, `unresolved in view <schema.name>`, and so on.

## Fixtures

`schema.sql` of both folders gains, beside 2-1's and 2-7's views: `v_named_cols`, `v_c`'s columns under a column list of other names; `v_union`, a `UNION ALL` of two blocks over `customers`; `v_quoting`, a string holding a quote and a backslash and a column whose name holds a backtick, created under `ANSI_QUOTES` and `NO_BACKSLASH_ESCAPES`; `v_not_read`, a view whose definition holds a `FROM` item 2-10a's reader gives up on (a `JSON_TABLE`, which both floors have); and `fixtures_other.v_items` over `items`.  Recorded on both engines:

| Case | Holds |
|----|----|
| `proof-cte-scope` | The review's trigger of 2-10a's scoping rule: `WITH a AS (SELECT h.lit FROM v_lj h), v_lj AS (SELECT 'k' AS lit) SELECT a.lit FROM a`, where `a`'s body reads the view, not the later CTE: `lit` stays nullable, `heuristic` |
| `proof-view-preserved` | Probe set 2's `view-preserved`: six columns narrowed, `up` and `cc` as the server answered |
| `proof-view-nullable` | `view-left`: `v_c` on the nullable side, nothing narrowed |
| `proof-view-definition` | `SELECT id, lit, ar, ce FROM v_lj`: `id` narrowed through the definition's preserved side, the rest kept |
| `proof-view-of-view` | `v_v_lj`: `id` narrowed through two definitions, in each engine's spelling of the reference |
| `proof-view-in-derived`, `proof-view-in-cte` | `v_lj` read in each: `id` narrowed |
| `proof-view-temptable` | `v_c_tt` on the preserved side: narrowed |
| `proof-view-column-list` | `v_named_cols` on the preserved side: narrowed by position |
| `proof-view-union` | `v_union` on the preserved side, and on the nullable side |
| `proof-view-quoting` | `v_quoting` on the preserved side: narrowed, its definition read whole |
| `proof-view-other-database` | `fixtures_other.v_items` on the preserved side |
| `proof-view-not-read` | `v_not_read` on the preserved side: kept, `view-not-read` |

2-7's `gate-view-of-view`, `gate-view-in-derived` and `gate-view-in-cte` now narrow their `id`.  The unreadable view needs a second account, so it is a database test, not a case.

## Tests

- **Unit**, over tokens and a scripted catalog: a view, a view of a view, a view inside a derived table and inside a CTE, and an unreadable view, each on the preserved and on the nullable side; MySQL's and MariaDB's printed forms of `v_lj` and `v_v_lj`, as the fixtures recorded them; the definition lexed by the engine's rules with no option, under a request whose options are `ansi-quotes` and `no-backslash-escapes` (a unit test, since a file whose options differ from the server's mode is `SQLSRC304` live); three-part references, introducers, a qualified call, the parenthesised `FROM`, `on(`; mapping by position with a column list, and a count that differs; each reason of "What proves nothing", a column beside such a relation still proved, and a statement's CTE named like a table the definition reads; a definition holding a comment, a hint or a parameter; that the `proof` event and every message hold no text of a definition.
- **Replay** of the cases; every family case is recorded again and changes only where a proof through a view narrows.
- **Database**, linked, on default and floor:
  - `NullabilityProbeTests` with its expectations moved: of set 2's columns the gate widened and the server had right, the ten in statements that read a view are narrowed on every image: the `id` of `view-lj`, `derived-over-view-lj`, `cte-over-view-lj` and `view-of-view-lj`, and `id`, `name`, `lit`, `ar`, `ce` and `cs` of `view-preserved`.  None of the columns where a `NULL` was seen is narrowed, and the assertion that no column is described not null where a `NULL` was seen is unchanged.  2-10a narrowed 8 on MySQL and 10 on MariaDB, so of the gate's 21 and 23, the three of `outer-select-absorbing` are left, which read `v_c` on the nullable side and absorb its `NULL` in `COALESCE`, `IS NULL` and `IFNULL`: no proof of sides can narrow them, and they are for 2-11 and 2-12 to narrow or record.
  - The unreadable view: 2-7's second account, with `SELECT` and no `SHOW VIEW`, describes `v_by_def` on the preserved side; its columns keep the gate's answer with `unreadable-view`.  The same statement described by the harness's user narrows them.
  - A hidden view: an account with `SELECT` and `SHOW VIEW` on a definer's view over a view it holds no privilege on describes it on the preserved side; the inner view is absent from the catalog's answer, and the columns keep the gate's answer with `not-in-catalog`.
  - Every view of the fixture schema read as each image prints it: the reader reads each definition whole, but `v_not_read`, so a version that prints a definition another way fails here and not in a user's build.
- Run on MariaDB 11.4 and 11.8 locally before the push, as the phase's rule asks.

## Documents

- `docs/architecture/mysql-describer.md`: "Proofs" gains "Through a view": the definition's rules, the scope, the mapping by position, the forms the servers print, and what proves nothing.
- `src/SqlSource.Tool/Describing/MySql/Proofs/AGENTS.md`: a definition is lexed by the engine's rules with no option, never the file's; a view is read whole or not at all; a view's column is its definition's item by position; no text of a definition reaches an event, a log or a message; a relation the catalog did not answer proves nothing.
- The templater's corpus, for the new `query.sql` files.  `tools/describe-end-to-end.sh` writes the family's end-to-end sidecars again.
- `docs/tech-debt/`: none.  The three columns left are 2-12's to record, as 2-7 says.

## Out of scope

- Predicates that reject `NULL`, aggregates, and the absorbing expressions over a nullable side: 2-11 and 2-12.
- What a definition's text may reach in a log: 2-9.
- A view's columns' types and origins: 2-1 and 2-2, unchanged.

## Left to the plan

- The names of types, members, tests and the views' exact SQL.
- Where the definition's rules live (a member of `QueryBlocks`, of `FamilyTokens`, or a type of their own), so long as it is one place that 2-1's rounds read too.
- Whether a view's blocks are read when first met or before the proof.

## Risks and checks first

- **Read the definitions first.**  On the four default and floor images, read `VIEW_DEFINITION` of every view of the fixture schema, `v_quoting` and `v_named_cols` included, before writing the reader's additions: the forms above are expected, and one not listed (a `RIGHT JOIN` rewritten as `LEFT`, `USING` printed as `on`, a doubled `''` in place of `\'`) joins the list or the reasons.  If a view made with a column list prints its definition with the list's names as aliases, mapping by position still holds and nothing here changes.
- **A view the user cannot see.**  The hidden-view test is also a measurement: if `information_schema` omits a view a readable definition names, 2-7's gate never sees that view's outer joins, and a column of it through an outer join keeps the server's wrong flag.  2-1 and 2-7 already treat a relation the catalog does not answer, and a stretch 2-1's reader cannot place, as an unreadable view, so the gate fires for it and nothing narrows it; the test confirms that on every image, and a case where the gate does not fire is a bug of 2-1's rounds.
- **The second account** is created and dropped by the tests, as 2-7's is; on the floor images check that `CREATE USER`, `GRANT` and a definer's view run as the harness's user.
- **Size.**  The outline names 2-10b as likely more than one session's work.  If the reader's additions for the printed forms pass about 600 lines before the proof through views is written, stop and bring the owner a split: the definitions read and held by the database test of every view, then the proof.

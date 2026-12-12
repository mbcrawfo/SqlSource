# 2-1 - Describer: origins and the catalog

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 2.  **Needs:** 1-6, 0-1c.  **After:** 0-7b.  **Closes:** nothing.

## Goal

Each result column knows the table and column it comes from, when the server names one and nothing in the statement or the views it reads could have put that name there falsely.  The describer looks every relation the statement reads up in the catalog in one call per level of views, keeps what later units need of it (column types, nullability, identity, generated, view definitions), and gives the table match.

This unit lays three things the rest of the phase builds on: the `catalog` call, the shared token reader, and the reader of `WITH` and `FROM` that 2-7 and 2-10a widen.

## Today

After 1-6:

- `MySqlFamilySession.DescribeAsync` asks one call, `prepare`, through `DescriberSession.AskAsync`, and answers from it alone: no origin, `identity` and `computed` null, `Plan` `skipped`, `TableMatch` `no-origin`, no `MatchesTable` (`MySqlFamilySession.cs`, the last return).
- A column definition (`MySqlFamilyCalls.cs`, `MySqlFamilyColumnDefinition`) carries `Schema`, `Table`, `OrgTable`, `Name`, `OrgName`; nothing reads the first, third and fifth.
- `open` answers `Database`, `DATABASE()` at open, and three settings: the session's and the global `sql_mode` and `collation_connection` (`MySqlFamilyLive.OpenAsync`).
- Every command of the describer's own is made by `MySqlFamilyConnection.OwnCommandAsync(sql, values, token)`; one that carries a value is prepared, and its disposal resets the session (`AGENTS.md` of the folder).
- `Statements/ParameterUses.cs` holds a private token reader over `DescriberSql.Lex`: `Token(TokenKind Kind, string Text)` of `Word`, `Punctuation`, `Opaque` (a quoted lexeme), `Use`, with comments and hints skipped.  A backticked identifier is `Opaque` with empty text.
- `Describers/TableMatchChecks` runs the format's six checks in order; PostgreSQL's `Columns/PostgresTableMatcher.Match` and SQL Server's matcher hand it delegates and write `DescriberEvents.TableMatch` (`table-match`) through their events.  `MySqlFamilyDescriber.DecisionEvents` is empty.
- The fixture schema (`tests/SqlSource.Tool.Tests/Fixtures/Describers/{mysql,mariadb}/schema.sql`, the same text) has `accounts`, `integer_values` and `victim`, in the database `fixtures`.

## Design

### What the server says, and why it is not enough

The findings ("Origins", "The gate", "An alias as an origin") fix the rules:

- `schema` is the table's database, for the current database too; a computed column has an empty `schema`, a computed column of a view too.
- MariaDB reports a derived table's or a CTE's alias as `org_table`, and a view under an alias as that alias, a quote or backslash of the alias arriving byte for byte.
- MySQL reports, through a derived table or a CTE, the inner query's table reference: the table when the inner `FROM` names it bare, its alias when aliased (`customers c` gives `c`), and through a view read inside one, the table reference of the view's definition, followed down.
- **On both engines an alias named like a real table passes a catalog lookup**: a CTE `orders` over `customers` on MariaDB, `FROM customers orders` inside a derived table on MySQL, a view aliased `orders` inside a parenthesised group on MariaDB, each reports `<db>.orders.id`, which the real `orders` has with the same type.  Only the declarations of the statement's text, and of the definitions of the views it reads, tell them apart.

### The rule of an origin

A column has an origin, `SidecarOrigin(schema, table, column)`, when all of these hold, and none otherwise:

1. Its wire `schema` and `org_name` are not empty.
2. `org_table` names a relation the catalog answered (below), a base table or a view, in the wire `schema`.
3. **The relation is accounted for**: its name is named as a relation, not only declared, in the statement's text or in the definition of a view the statement reads, followed down.  An origin that only an unreadable definition could hold is not accounted for, so a column read through a view the user cannot read has none unless it is the view's own column read directly, whose origin is the view (owner, 2026-12-12).
4. **No alias of that name is declared** in the statement's text or in any readable definition followed down: a CTE's name, a derived table's alias, or a table's or a view's alias, compared as the server compares table names (below).  A name the reader cannot place counts as declared.
5. The catalog's column of that name exists and its `DATA_TYPE` is of the wire type's kind: the integer codes each to their type, `NEWDECIMAL` to `decimal`, `FLOAT` and `DOUBLE`, each temporal code to its type, `BIT`, `STRING` to `char`, `binary`, `enum`, `set` and MariaDB's `uuid`, `inet4`, `inet6`, `VAR_STRING` and `VARCHAR` to `varchar`, `varbinary` and MariaDB's `vector`, the blob codes to the text and blob types and MariaDB's `json` (`longtext`), `JSON` to MySQL's `json`, `GEOMETRY` to every spatial type, `VECTOR` to MySQL's `vector`.

A dropped origin is never a failure.  It loses the table match, the column's `columnTypes` key and, from 2-2, what only the catalog knows of its type; and from 2-7 the outer-join gate widens it.

- **The schema of an origin is null for the session's database** (`Database`, read at open) and the database's name otherwise, compared as the server compares database names.  A MySQL schema is a database, named differently on a developer's machine, in CI and in production, so a name recorded for the current database would make a committed sidecar fail `describe --check` elsewhere; a table of another database is named in the user's SQL already.  The same holds for `matchesTable`'s schema.  A session with no database (`Database` null) records every schema.
- **`lower_case_table_names`** joins `open`'s settings, as the setting of that name, read with `@@lower_case_table_names` in `open`'s constant text; `MySqlFamilyLive.OpenAsync` rebuilds `Settings` with three entries after its reset today, and carries the fourth through.  Names are compared ordinally under 0 and ignoring case under 1 and 2.  Origins are recorded as the server reports them, so a sidecar described where the setting is 1 holds lower-case names and differs from one described where it is 0: that is the outline's limit (owner, 2026-12-12), which this unit confirms and the manual states in phase 6.  No case-blind comparison is added to `describe --check`.

### Identity, generated, nullability

- `identity` is true when the origin column's `EXTRA` holds `auto_increment`, as a word, ignoring case; false otherwise; null for a view's column or no origin.
- `computed` is true when `EXTRA` holds `VIRTUAL GENERATED` or `STORED GENERATED`; MySQL's `DEFAULT_GENERATED` is not computed.  Null as above.
- Nullability is unchanged here: the server's flag, `nullableSource` `server`.  2-7 widens it.

### The catalog call

A new call, `catalog` (`MySqlFamilyCallNames.Catalog`), asked after `prepare` succeeds, and only for a statement with columns: a statement without rows has no origin to judge, and 2-6 asks the call for its own reasons.

- **Request**: `MySqlFamilyCatalogRequest(IReadOnlyList<MySqlFamilyRelationName> Names)`, each `(string? Schema, string Name)`, schema null for the session's database.
- **Answer**: `MySqlFamilyCatalogAnswer(IReadOnlyList<MySqlFamilyRelation>? Relations, MySqlFamilyServerError? Error)`.  A relation is `(Schema, Name, Kind, Definition, Columns)`: `Kind` `TABLE_TYPE` as the server gives it (`BASE TABLE`, `VIEW`, `SYSTEM VIEW`, MariaDB's `SEQUENCE`); `Definition` `VIEW_DEFINITION` for a view, `""` when the user cannot read it (the findings, "View definitions": the row is listed with an empty definition), null for anything else; `Columns` in `ORDINAL_POSITION` order, each `(Name, ColumnType, DataType, IsNullable, Extra)`.  Names absent from the catalog are absent from the answer.  Members are added nullable, as the rule of the records says; 2-2 adds `JsonColumns`.
- **The SQL is constant text, and the names travel as one prepared value**: a JSON array of `[schema, name]` pairs, read on the server by `JSON_TABLE(?, '$[*]' COLUMNS (...))`, which both floors have (MySQL 8.0, MariaDB 10.6).  One text joins it to `information_schema.TABLES` and `VIEWS`, another to `COLUMNS`; a null schema is `DATABASE()` on the server.  No text is built from a name, and a name with a quote, a backslash or a backtick reaches the server only inside the value (2-9 holds it by a test).  How the JSON value is written is the plan's, through `System.Text.Json`, never by hand.
- **Rounds.**  The first round asks the candidate names of the statement's text; each readable definition the answer holds is read for its candidate names (below), and the next round asks those not asked yet, until a round adds none.  Views cannot be cyclic, so it ends; a round is one call and one record.  The views of the first round answer for the statement's own text; deeper rounds give the definitions "followed down".
- **Candidates** are every identifier of the text: a word that is not a keyword reserved by both engines, and every backticked identifier (a `"`-quoted one too under `ansi-quotes`); `a.b` gives `(a, b)` and a lone name `(null, name)`; a `a.b.c` column reference gives `(a, b)` too.  Over-asking costs a larger answer and nothing else; under-asking would drop an origin, never keep a wrong one.
- **A definition is read under the server's own quoting**, not the file's options: backticks, and backslash escapes in strings.  The server writes every name of a definition qualified by its database (the findings, "View definitions").
- **A relation the catalog does not answer is treated as an unreadable view** (my call).  `information_schema` lists only what the describing user holds a privilege on, so a view the user can read may name an inner view the catalog hides, and the statement's own text may name a relation the user reaches only through a grant the catalog does not show.  A named relation of a `FROM` item, in the text or in a readable definition, that is not a `WITH` name of its scope and that no round answers counts as a view whose definition cannot be read, and so does every stretch of a text or a readable definition that `TableReferences` marks unknown, since it may name a relation the catalog hides (the review of these specs: a `JSON_TABLE` joined to a hidden view in one printed group): rule 3 accounts for nothing inside it, and 2-7's gate fires for it.  The `origin` and `gate` events name it.  It is the safe reading of a hole the review of these specs found; a database test of 2-10b measures it.
- **While a statement reads an unreadable or unanswered relation, no column of it has a base-table origin** (my call, carrying out decision 21): an alias named like a real table inside a definition the describer cannot read reports a real table's column, and nothing it can read tells the two apart.  A column of the relation itself read directly keeps it as its origin, a view's origin and not a base table's.  The `origin` event names the relation as the rule (`unreadable`).

### Reading `WITH` and `FROM`

Two readers, under `Statements/`, both on a token reader shared by the folder.

- **`FamilyTokens`** is `ParameterUses`' private reader made a type of its own, with three changes: a backticked or `ansi-quotes` identifier is a `Name` token with its value (a doubled backtick as one); a string literal stays `Opaque`; and **a versioned comment whose body runs is read as SQL** (owner, 2026-12-12, decision 24).  The lexer emits a running `/*!...*/` or `/*M!...*/` whole, as one `Hint` lexeme, so without this every reader of the phase would be blind to a join, an alias or a parameter inside it.  `FamilyTokens` finds each `Hint` the request's rules run (`SqlDialectRules.RunsVersionedComment`, which gives the body's start; the body ends before the closing `*/`), lexes the body under the same rules, and puts its tokens in the hint's place; a hint that does not run, and an optimizer hint `/*+`, are skipped as today.  After 2-3's check the file's reading of each such comment is the server's, so the tokens are what the server runs.  `ParameterUses` reads it from here on.  This unit owns the extraction; 2-3, which may run beside it, reads lexemes directly and moves to `FamilyTokens` when it syncs after this merges.
- **`DUAL`**, unquoted, is no relation: `FROM DUAL` reads as no `FROM` item, as the servers read it, and is never asked of the catalog (the case `select-from-dual`, its columns not widened).
- **`TableReferences.Read(tokens)`** gives, for each query block of the text (a `SELECT`, each member of a set operation, each derived table and CTE body, each subquery), its `WITH` names and its `FROM` items: a named relation `(schema?, name, alias?)`, a derived table `(block, alias)`, a parenthesised group of items, and the join between neighbouring items as its words (`LEFT`, `OUTER`, `NATURAL`, `JOIN`, `,`, `STRAIGHT_JOIN`, `{ OJ`).  It reads both engines' syntax: `LATERAL`, MariaDB's `FOR SYSTEM_TIME ...` after a table, index hints (`USE INDEX (...)`), `PARTITION (...)`, the ODBC `{ OJ ... }`.
- **Anything it does not place is marked unknown, never guessed.**  For the rule of an origin, every identifier of an unknown stretch counts as declared.  2-10a widens this reader with each join's condition and its preserved sides; it reads the same structure and adds to it.

The declared names of a text are its `WITH` names and every alias of its `FROM` items, at every depth.  The named relations of a text are its `FROM` items that are named relations; together with the declared names they are what rule 3 and 4 read.

### The table match

When the statement has columns, `Columns/TableMatch.Of` hands `TableMatchChecks` its delegates, as PostgreSQL's matcher does: every column has an origin; the origins are one relation, a base table or a view; each column's name is its origin column's, compared ordinally; the origin columns are the relation's columns, in its order; each column's nullability is its catalog column's `IS_NULLABLE`.  `matched` gives `MatchesTable` with the schema by the rule above.  The decision is written as `DescriberEvents.TableMatch` through a new `MySqlFamilyEvents.TableMatch`, and `MySqlFamilyDescriber.DecisionEvents` gains it.

### Events

- `catalog`: the names asked in the first round, which are the statement's own; for a later round the number of names asked, since they are read from definitions (2-9, 2-10b); then each relation answered, its schema, name, kind, whether its definition was readable, and its columns; or the error.  A definition's text is not written: it is the server's, and 2-9 decides what of it may reach a log.
- `origin`, a decision event, for each column whose origin was dropped: the query, the column, the server's `schema.org_table.org_name`, and the rule that dropped it (`no-schema`, `not-found`, `unaccounted`, `declared-alias`, `type-differs`, `unreadable`), judged in that order: rules 1 to 5, then `unreadable` for a column that passed them while the statement reads an unreadable or unanswered relation.  The server's `org_table` is written only when it names a relation of the statement's text or one the catalog answered, and `in view <schema.name>` otherwise, since an alias inside a definition is text of the definition (2-9, 2-10b).  It is in `DecisionEvents`, so `replay` prints why a column has no origin.

### Order of a describe

1-5b's steps, with three after the parameters: `prepare`; one statement; the parameters; a parameter in a select list; the parameters' types; then, for a statement with columns, the rounds of `catalog`, the origins, the columns, the table match.  A `catalog` error is `SQLSRC225` at the step `catalog` (`DescribeStep.Catalog`), as PostgreSQL's are, through `MySqlFamilyErrors.Rejected`; 2-4's map keeps it there.

## Fixtures

`schema.sql` of both folders gains the probe schema's relations that the findings' origin cases need, under the names of `probes/schema.md`: `customers`, `orders`, `v_customers`, `v_c` (with its computed columns), `v_lj` (a `LEFT JOIN`), `v_v_lj`, `zz_rv1` (`CREATE VIEW zz_rv1 AS SELECT orders.id, orders.name FROM customers orders`) and `zz_rv2` (`CREATE VIEW zz_rv2 AS SELECT id, name FROM zz_rv1`), which the findings used ("Origins") and `probes/schema.md` does not define, and a second database `fixtures_other` with `items`.  The harness runs `schema.sql` as root, so `CREATE DATABASE` runs; the second database is dropped and made again with the first.

| Case | Holds |
|----|----|
| `origin-base` | Columns of `customers`, with `identity` and a generated column's `computed` |
| `origin-outer-join` | `orders o LEFT JOIN customers c`: origins kept |
| `origin-view`, `origin-view-alias` | `v_customers`: the view on both engines; `v_customers vc`: the view on MySQL, none on MariaDB (`not-found`, its `org_table` being `vc`) |
| `origin-derived`, `origin-derived-aliased` | Derived over `customers`, and over `customers c`: MySQL keeps the first and drops the second (`not-found`, `org_table` `c`); MariaDB drops both (`not-found`, `org_table` the derived table's alias) |
| `origin-cte` | A CTE over `customers` |
| `origin-named-like-table` | A CTE and a derived table named `customers` with computed columns, and a CTE `orders` over `customers`: every origin dropped |
| `origin-view-in-derived` | Derived over `zz_rv2`: dropped on both, by the alias inside the definition two views down |
| `origin-group-view-alias` | MariaDB's `v_c orders` inside a parenthesised group: dropped |
| `origin-union`, `origin-expression`, `origin-aggregate` | No origin |
| `origin-other-database` | `fixtures_other.items`: schema `fixtures_other`; a `customers` column of the same statement has schema null |
| `match-star`, `match-explicit-list`, `match-reordered`, `match-missing-column`, `match-two-tables`, `match-alias`, `match-view-star`, `match-left-join-nullability` | The table match, each check, as PostgreSQL's cases of those names |

## Tests

- **Unit**, over `MySqlFamilyScript`, which gains `Catalog(request, answer)`: each rule of an origin and its near misses (a quote and a backslash in an alias, a doubled backtick, case under each `lower_case_table_names`); the schema of the session's database, another's, and a session with none; the rounds, a definition that names a view, an unreadable definition, a round that adds nothing; `FamilyTokens` and `TableReferences` over every form above and each form they give up on; `identity` and `computed` from each `EXTRA`; the table match's six results.
- **Replay** of the cases, and `CallRecordTests` over the new records.
- **Database**, linked, on default and floor: every case live; a second user without `SHOW VIEW` describing a statement over `v_lj` inside a derived table, its origins dropped (`not-found` on both engines: MySQL reports the definition's alias `c`, MariaDB the derived table's alias); a name holding a quote, a backslash and a backtick looked up, the session still usable; `lower_case_table_names` read as 0.

## Documents

- `docs/architecture/mysql-describer.md`: "Origins and the catalog", with the rule of an origin, the rounds, the readers and the table match; its introduction no longer says the describer reads no catalog.
- `src/SqlSource.Tool/Describing/MySql/AGENTS.md`: an origin stands only by its rule, and the reason; names travel only as the catalog's JSON value; `TableReferences` marks what it cannot place.
- `docs/superpowers/specs/2026-12-03-mysql-mariadb-epic-design.md`: the limit of `lower_case_table_names` confirmed; "Names without a schema" points at this unit's rule.
- The templater's corpus, for the new `query.sql` files.  `tools/describe-end-to-end.sh` writes the family's end-to-end sidecars again: their columns gain origins and the table match.

## Out of scope

- Types from the catalog: 2-2.  Nullability from origins and the gates: 2-7.  The join structure's sides: 2-10a.  A view's definition read for proofs: 2-10b.
- MySQL's `VIEW_TABLE_USAGE`, which the rounds do not need.

## Left to the plan

- The names of the readers, the records' members beyond those given, and the tests.
- The two constant texts, the JSON shape, and the `COLLATE` either needs (below).
- The list of reserved words that are not candidates, which only shortens the request.

## Risks and checks first

- **`JSON_TABLE` against `information_schema`**: the columns `JSON_TABLE` gives are `utf8mb4`, the catalog's `utf8mb3` on MySQL and MariaDB, and the comparison of a table's name follows `lower_case_table_names`.  Measure the join on the four default and floor images first, with a mixed-case name, before writing the texts; a `COLLATE` that differs by engine is a flavour member.
- **A prepared own command and the reset**: each round is one or two prepared commands, each reset after; a statement reading many views costs a round trip per level.  Record what the deepest case costs in the pull request.
- **The rule of an origin drops more than the findings' gate needed** (an over-asked alias of an unknown stretch): the end-to-end sidecars show it, and a dropped origin of `app`'s queries that the findings would keep is a bug of the readers.
- **Read 1-6 as it merged**: the end-to-end sidecars and their check run on every pull request, and they gain origins here.

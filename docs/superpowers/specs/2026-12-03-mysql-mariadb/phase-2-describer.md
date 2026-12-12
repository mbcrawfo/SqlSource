# Phase 2 - the describer

Part of the [MySQL and MariaDB epic](../2026-12-03-mysql-mariadb-epic-design.md).  Read the outline first.  "The research" is `docs/research/additional-databases/mysql-and-mariadb.md`; "the findings" is `verified-findings.md`, which wins where the two differ.

This phase takes the describer of phase 1 from one plain `SELECT` to everything the research found a describer of the family can answer.  All of it is in `src/SqlSource.Tool/Describing/MySql/`, one describer for both engines, with each difference a member of `MySqlFlavour`.

**Each unit has a spec** (2026-12-12), linked from the outline's units table, which is the design a session plans from.  The briefs below are what each unit must make true; where a brief and its spec differ, the spec wins, and says why.  The owner's rulings of 2026-12-12 are the outline's decisions 17 to 25.

## Shared changes

The units share files.  Each shared piece has one owner, the unit that creates it; a later unit adds to it and does not reshape it.  Two units in flight that touch the same file keep both changes when the second syncs.

| Piece | Created by | Added to by |
|----|----|----|
| `Statements/FamilyTokens`, `Statements/TableReferences` | 2-1 | 2-3 (moves its shape check onto the tokens after 2-1 merges), 2-6 (the target tables of `INSERT`, `REPLACE`, `UPDATE` and `DELETE`), 2-7, 2-11 (a whitespace member) |
| `Statements/ParameterUses` | 1-5b | 2-1 (onto `FamilyTokens`), 2-3 (variables), 2-5 (casts), 2-8 (the `RETURNING` list) |
| `MySqlFamilyEvents.Decisions`, the list of decision events | 2-4 | 2-1, 2-6, 2-7, 2-8, 2-10a |
| The `catalog` call and its records | 2-1 | 2-2 (`JsonColumns`), 2-6 (asked before the parameters are typed, and for a statement without rows when an undeclared parameter needs a column) |
| `MySqlFamilyPrepareAnswer`'s `ParameterNames` and `Warnings`; `DescribeRequest.Variables` | 2-3 | |
| `Statements/ParameterCasts`, the merge of one name's uses, `typeSource` `context` | 2-5 | 2-6 (the column as a context) |
| `Nullability/OuterJoinGate`, the `gate` event, `NullabilityProbeTests` | 2-7 | 2-10a, 2-10b, 2-11, 2-12 move the probe test's expectations |
| `Proofs/QueryBlocks`, `Proofs/AGENTS.md`, the `proof` event | 2-10a | 2-10b, 2-11, 2-12 |
| `MySqlFlavour` | 1-4 | 2-2 `MarksJsonByCheck`, 2-5 `DataTypes`, 2-7 `GatesRollup`, 2-10a the syntax switches, and any unit whose spec names one |
| The fixtures' `schema.sql`, both folders | 1-5b | 2-1 (the probe schema's relations, a second database), 2-2 (a table of every type, which makes the two folders differ), 2-7 (the rest of the probe schema and its seed), 2-10b (its views), 2-11 (a column), 2-12 (a table and the stored function `upper`) |
| `schemas/sidecar-v1.schema.json` descriptions | 1-2 | 2-2, 2-5, 2-6, 2-7, 2-10a, 2-11; live at merge |
| Diagnostics | | 2-3 `SQLSRC302` to `304`; `SQLSRC305` is 2-8's if it needs one; a later id is the next free one, taken when the pull request opens |

**Rules of every sub-phase here.**

- A difference between the engines is a member of `MySqlFlavour` with a recorded fixture on each engine.  No code outside the flavour asks which engine it is.
- A sub-phase records its fixtures on both default images with `tools/record-fixtures.sh mysql` and `mariadb`, and its database tests run on default and floor.
- A call record's method name and JSON names never change once recorded; a new fact is a new field or a new call.
- **The describer revisions stay at 1 while the engines are dark** (1-1b).  A sub-phase that changes what an entry holds records every fixture and sidecar of the family again with the scripts, and raises nothing.  Two sub-phases in flight both record again; the second to merge syncs and records once more.
- The counts of columns quoted here are the findings' ("The counts" and "The gate" of part 2), on the probe sets `probes/nullability-1.md` and `probes/nullability-2.md`: set 1 has 160 columns on MySQL and 153 on MariaDB, set 2 has 195 on each, and the outer-join gate widens 21 of set 2's on MySQL and 23 on MariaDB.  The research's counts (153, 21, 23) were of its own sets, which were not kept.
- **The describer's own SQL never carries the user's text as text** (1-4, 1-5a).  A name looked up in the catalog may come from the user's SQL, so every command of the describer's that carries a value is prepared, and no command's SQL is built from a name.  2-9 holds it by a test.
- **What the review of 2026-12-04 measured** on MySQL 8.4 and 9.7 and MariaDB 10.11 and 12.3 is quoted in the briefs below as "measured by the review".  0-1c measured again on the six pinned images what this phase's types, origins, parameters and nullability rest on (part 2 of the findings), and each of those held, with the engines and versions the briefs now give.  `lower_case_table_names` (2-1) is part 1's, measured by 0-1a, and the typing of a result column computed from a parameter (2-5) is part 3's, measured by 0-1b.  Where the findings and a brief differ, the findings win.
- A diagnostic added for the family goes into `DarkEngines` (1-1a), which 1-1c's tests consult, and gets its section of `site/diagnostics.md` in phase 6.
- CI runs the default and the floor image.  A sub-phase that touches the flavour, or anything a server's version can change, also runs its database tests on MariaDB 11.4 and 11.8 locally before it asks to push, and says so in its pull request: those images run in CI only at night, after the merge.
- Each sub-phase adds its section to `docs/architecture/mysql-describer.md`, and its rules to `src/SqlSource.Tool/Describing/MySql/AGENTS.md`, which 2-9 creates and earlier sub-phases may start.
- The sub-phases share the session, the live SQL, the call records and the flavour.  Where two run side by side, the manager's "Shared changes" names who owns each file.

## 2-1 Origins and the catalog

**Goal.**  Each column knows the table and column it comes from, checked against the catalog, and the describer can look a base column up.

- Read `schema`, `org_table` and `org_name` of each column, and look `org_table` up in `information_schema.TABLES` before trusting it: MariaDB reports a derived table's or a CTE's alias as if it were a table, and a view under an alias as that alias.  A view's column keeps the view as its origin where the server gives it.  Through a derived table or a CTE, MySQL gives the inner query's table reference: the base table when the inner `FROM` names it bare, its alias when aliased (`customers c` gives `c`), and through a view read inside one, the name the view's definition uses (the findings, "Origins").
- **The catalog lookup alone does not tell an alias from a table.**  Measured by the review on MariaDB: a CTE or a derived table named `customers`, with computed columns named like the table's, reports the origin `customers.email` with an empty schema, and the lookup finds the real table.  0-1c found a second form, with the schema filled in: on MariaDB a CTE, or two nested derived tables, named `orders` over `customers` report `spike.orders.id`, a column the real `orders` has with the same type, and under an outer join the server's flag of that column is wrong (the findings, "Origins" and "The gate"; set 2's `derived-nested-named-like-table`).  MySQL has its own form: `FROM (SELECT orders.id FROM customers orders) x`, or a view whose definition aliases `customers orders`, or a view of such a view, read inside a derived table, reports `spike.orders.id`; and MariaDB a third, a view aliased `orders` inside a parenthesised group.  So: a column whose wire `schema` is empty never has a base origin; and on both engines an origin stands only if no alias of that name, of a CTE, a derived table, a table or a view, is declared in the statement's text or in the definition of any view it reads, followed down through the views those read, and the catalog type of the column agrees with its wire type.  An origin that fails either has none.  The unit's spec says how an origin is judged through a view whose definition the user cannot read.
- **An origin's schema is null for a table of the session's current database** (`DATABASE()` at open), and the database's name for a table of any other.  A MySQL schema is a database, and its name differs between a developer's machine, CI and production, so a name recorded for the current database would make a committed sidecar fail `describe --check` elsewhere.  A table of another database is named in the user's SQL already.  The same rule holds for the table match.
- **`lower_case_table_names`** is read at open.  Under 1 the server reports every origin in lower case (measured by the review), so a sidecar described on such a server differs from one described where names keep their case.  The unit decides whether origins are compared without case for these engines or the difference is a limit the manual states, and writes the decision into the outline's limits.
- One catalog call gives, for the base columns a statement reads, `COLUMN_TYPE`, `IS_NULLABLE`, `EXTRA` (generated, identity) and the table's kind (base table or view).  It is asked once per statement, not per column.  Its SQL is constant text and every name travels as a prepared value, as this phase's rule for the describer's own SQL asks; the unit's spec says how a constant text takes a list of names of any length.
- The table match (`matchesTable`) for a statement that returns exactly one table's columns, as the other describers give it.

**Done when.**  Fixtures on each engine cover a base table, an outer join, a view, a view under an alias, a derived table, a CTE, a CTE and a derived table named like a real table, a `UNION`, an expression and an aggregate, and show the difference in derived tables.

**Needs.**  1-6, 0-1c.

## 2-2 Types

**Goal.**  Every column and catalog type of the research's map becomes a `MySqlType` with its facets.

- The wire type, flags, length, decimals and charset give the type for expressions; the catalog's `COLUMN_TYPE` gives it for base columns, which is the only source of `ENUM` and `SET` labels and, on MariaDB, of `UUID`, `INET4`, `INET6` and `VECTOR`.  MariaDB's `JSON` is not in `COLUMN_TYPE`, which says `longtext` (measured by the review): its only mark is a row of `information_schema.CHECK_CONSTRAINTS` with `LEVEL` `Column`, the column's name as `CONSTRAINT_NAME`, and the clause exactly `` json_valid(`<column>`) ``, a backtick in the name doubled (the findings, "MariaDB's `JSON`").  A `LONGTEXT` declared with the same check has the same row, and differs only by its collation and the wire's `BINARY` flag; the unit says whether it reads as `JSON` too.  A `JSON` column declared with a column check of its own has no such row, MariaDB keeping the user's clause in place of its own: the unit says how that column reads (as `longtext`, under a limit the manual states, or otherwise).
- A column that has lost its origin (2-1), such as an `ENUM` or MariaDB `UUID` column read through a CTE or an aliased view, gets the type its wire metadata gives: `ENUM` without labels, `UUID` as a string.  That is the outline's limit for expressions, and it reaches every aliased view on MariaDB, and on MySQL every derived table or CTE whose inner `FROM` aliases its table (the findings, "Origins"); the unit says so there.
- The rows that differ by engine are in the flavour: MySQL's `JSON` and `VECTOR` wire types; MariaDB's `JSON` as `LONGTEXT`, its `UUID` and `INET` types, its `UNSIGNED` flag on `TIMESTAMP`.
- `TINYINT(1)` is recorded as it is; that it reads as `bool` is the generator's decision (3-8).
- Bind names for parameters, as the other describers give `bindName`.
- A wire type the map does not know is a describe failure that names the type, never a guess.

**Done when.**  A fixture table on each engine holds one column of every type the engine has; unit tests cover each row; the database tests read the same table live on default and floor.

**Needs.**  2-1.

## 2-3 Statement checks

**Goal.**  A text the describer must not prepare, or that the lexer and the driver read differently, is refused before or at prepare with the existing diagnostics.

- **One statement.**  The lexer's check refuses a second statement (`SQLSRC230`) before anything is sent.
- **Shape.**  Utility statements are refused before prepare, as PostgreSQL's `StatementShape` does: `SHOW`, `SET`, `USE`, DDL, `EXPLAIN`, `CALL` (D-0002 covers `CALL`; this sub-phase adds MySQL and MariaDB to it), `SELECT ... INTO @var`.
- **The check against the driver.**  The parameter names `MySqlConnector` parsed (`ParsedStatement.ParameterNames`, by the reflection of 1-5a) are compared with the lexer's; a difference is `SQLSRC231`.  This catches a parameter inside a versioned comment, which the driver does not see.  The driver prepares every `@name` as a `?`, whatever `AllowUserVariables` says (the findings, "User variables"), so a variable a `-- variable:` marker names reaches the prepare as a parameter: the check and the describe must allow for it.
- **Versioned comments.**  The server runs the body of `/*! ... */`, of `/*!NNNNN ... */` at or above that version, and on MariaDB of `/*M! ... */`, whatever the file says.  The findings measured the rule on the pinned images ("Versioned comments"): a version is five or six digits on both engines, and fewer than five digits are no version but the body's first token; MySQL reads six digits as a version only before white space, and otherwise reads five; MariaDB reads up to six whatever follows, and never runs a `/*!` version from 50700 to 99999; MySQL reads `/*M!` as a plain comment.  `SqlDialectRules.RunsVersionedComment` holds these rules, but its remark that the comment's end also ends a MySQL six-digit version does not hold on the servers.  The lexer reads a body as SQL only under the file's `version=` option.  Every reader of the text in this phase (the gates, the shape check, the `RETURNING` rewrite, the parameter's context, the proofs) trusts the lexer.  So for each such comment the describer works out, from the server's version read at open, whether the server runs its body; where the server runs a body the lexer did not read as SQL, or the reverse, the describe fails with a diagnostic that names the comment and the `version=` to set.  No reader ever sees SQL the server would run and the lexer hid.
- **Oracle mode.**  A MariaDB session whose `@@sql_mode` holds `ORACLE` is refused at describe, read from the global mode of `open`'s answer, which every prepare runs under after 1-5a's reset: it changes the grammar (`(+)` outer joins, among others) in ways no reader of this phase knows.  MariaDB 12.3 accepts `(+)` there, and its flag is then wrong even for base columns (the findings, "Other spellings of an outer join").
- **The SQL mode.**  The file's `ansi-quotes` and `no-backslash-escapes` options (which 0-4a brought to the describer) are compared with the global `sql_mode` of `open`'s answer, which every prepare runs under after 1-5a's reset; a difference is a describe failure that names the option and the mode.
- **The result kind**: rows, or none for DML.  A prepare's warning count is logged.

**Done when.**  Fixtures and unit tests cover each refusal and each of the research's six lexing rows; the versioned-comment cases differ by engine and each has its fixture.

## 2-4 Errors, events and driver logging

**Goal.**  Every failure a describe can meet is a `DescribeFailure` with the right diagnostic, and nothing the driver logs can leak.

- Map by `MySqlException.Number` and SQLSTATE: 1064 syntax, 1054 unknown column, 1146 unknown table, 1052 ambiguous, 1048, and the numbers one engine alone has, which are flavour members.  The server's message is passed on as server lines; no decision reads it.
- **A message that names the account or the client's host is not passed on.**  Privilege errors at prepare (1142, 1143, 1044, 1370) read "denied to user 'u'@'host'", as access denied at open does; each gets a fixed text, as 1-5a began.  The findings saw 1142 and 1143 name the client's address, 1370 and 1044 the account's host pattern, and 1044 only at open ("Privileges at prepare").
- The events of a run, with decision names that `replay` prints (0-4b, T14).
- `MySqlConnector`'s logging goes through an allowlist of categories and messages, as `NpgsqlRunLogger` does; redaction holds for a connection string with a password in each of its aliases.  TD-0034 gains what is found.  On 3.0.0 the logger factory goes in through `MySqlDataSourceBuilder.UseLoggerFactory` or `MySqlConnectorLogManager.Provider`, since `MySqlConnectorLoggingConfiguration` is internal; the findings list every event a describe-shaped session raised, and those that carry the SQL text (2204, 2205), the user, host and port (3001, 2122) and the server's messages (2006) ("Driver logging").
- A failure to connect is 1042 with no inner exception, for a refused port and an unknown host alike, and 1048 arrives at execution, never at prepare (the findings, "Errors").
- The map gives a failed TLS handshake at open, 1042 with an `AuthenticationException` inside, a text of its own, as SQL Server's `CertificateRefused` does (the findings, "Errors").

**Done when.**  Unit tests cover each mapped error on each engine by replay; a test of the allowlist fails for an unlisted category.

## 2-5 Parameter types from declarations and from the server

**Goal.**  A parameter has a type when the user declared it or MySQL inferred it.

- A `-- param:` declaration gives the type, checked against every type name of 2-2 (1-5b read the slice's few).  The server can check a declaration only through `SELECT CAST(? AS <type>)`, and `CAST` takes few names, a different set on each engine, refusing `TINYINT` to `BIGINT`, `TIMESTAMP`, `TEXT`, `VARBINARY`, `ENUM` and `SET` among others (the findings, "Declared types"): such a check needs a map from the declared type to a name `CAST` takes.
- On MySQL, the prepare's parameter definitions give a coarse type (`BIGINT` for any integer, `DECIMAL(65,30)`, the longest `VARCHAR`), recorded with a `typeSource` that says the server inferred it.  The server types each `?` alone, so a name the driver sends as several `?` has a type per use, and a use with no context gets `VARCHAR(65532)`, as a use beside a string column does (the findings, "Parameter types").  How the server's types of one name's uses combine is this unit's spec's to settle, with 2-6's merge.
- On MariaDB the server gives none.  Until 2-6, a parameter with no declaration is a describe failure that asks for a `-- param:` marker, with a new diagnostic or an existing one that fits.
- Where parameter types come from is a flavour member.
- **A result column computed from a parameter is an open design problem, and this unit's spec settles it.**  The describer prepares with `?`; generated code runs unprepared, with the driver's literal in the text; and the server types the two differently.  Measured by the review: on MariaDB `SELECT id * ?` is `DOUBLE` at prepare and `LONGLONG` or `NEWDECIMAL` when run with `2` or `1.5`; on MySQL it is `LONGLONG` at prepare and `NEWDECIMAL` with `1.5`.  A sidecar written from the prepare then makes every call throw, or reads a decimal as an integer with no error.  1-5b refuses such a column in the slice.  0-1b measured the prepare, the unprepared run with each literal the driver writes, and the prepared run (the findings' "A column computed from a parameter"): a prepare with the literal gives the unprepared run's column exactly, but the literal is the value's, so one literal per type matches every run only where the type does not move with the value; the prepared run's column is not the prepare's on either engine; a cast gives one type for every value, but for `CAST(@p AS SIGNED)` on MariaDB; and three of the ten texts without a cast keep one C# type throughout.  From that, this unit's spec chooses among: describing the column from a prepare of the text with each parameter replaced by a literal of its settled type; generated code that runs such a query prepared, if the prepared run agrees with the prepare; a cast the describer requires around the parameter; and keeping the refusal.  The choice is the owner's when the spec is written, since it decides what SQL a user may write.

**Done when.**  Fixtures on each engine cover the research's parameter table.

**Needs.**  2-2.

## 2-6 Parameter types from the parameter's context

**Goal.**  A parameter beside a column takes that column's type, on both engines.

- A reader over the lexer's tokens recognises `<column> <comparison> @p` and its mirror, `<column> IN (@p, ...)`, `BETWEEN`, `LIKE`, `INSERT INTO t (cols) VALUES (@p, ...)`, `UPDATE ... SET col = @p`, `ON DUPLICATE KEY UPDATE col = @p`, and `LIMIT` and `OFFSET @p`.
- The column is resolved through the statement's tables and aliases and the catalog of 2-1.  A column the reader cannot resolve to exactly one base column gives no answer; it never guesses.  A CTE's or a derived table's name shadows a table of that name.
- **The column must be the whole operand.**  In `total * customer_id > @p` the parameter stands beside `customer_id` and is compared with a product; the reader answers nothing.  `LIKE` gives a type only against a string column.  A name in `HAVING` may be a select-list alias, so `HAVING` gives no context.
- **On MySQL the server's category wins.**  The context may narrow within the category the server inferred (an integer to `int`, a decimal to its scale); a context of another category is dropped.  Measured by the review, and by 0-1c on all six images: the server is right in each of the cases above.
- **How the uses of one name merge.**  A use with no context does not vote: `@p IS NULL`, a bare `SELECT @p`.  On MySQL the server gives such a use a type of its own, `VARCHAR(65532)`, the same as a use beside a string column (the findings, "Parameter types"), so the server's types of the optional filter below are `VARCHAR` and `BIGINT`; the unit's spec says how that merge treats them.  The uses that have context must agree, or the parameter is `SQLSRC262`.  The optional filter `(@p IS NULL OR id = @p)` therefore takes `id`'s type, as the manual says of that diagnostic.
- Order of sources: the declaration, then the context, then the server's type (MySQL), then the failure of 2-5 (MariaDB).  The `typeSource` says which.

**Done when.**  Fixtures on each engine cover each form; a realistic-style test shows that the queries of the end-to-end `app` need no declaration on MariaDB; `site`-facing behaviour is noted for phase 6.

**Needs.**  2-5, 2-1.  **Size.**  The research estimates 1.5 to 2.5 thousand lines.  If the reader passes 1,500 lines of source before `INSERT` and `UPDATE` are done, stop and split it into 2-6a (comparisons, `IN`, `LIMIT`) and 2-6b (`INSERT`, `UPDATE`), and update the outline.

## 2-7 Nullability: the two gates

**Goal.**  No column is reported not null when a row can hold `NULL`.

- **The outer-join gate, both engines.**  A column is nullable, with `nullableSource` `heuristic`, when the statement's text or the definition of a view it reads holds an outer join, and the column has no base origin by the rules of 2-1.  A view whose definition cannot be read counts as holding an outer join: its row of `information_schema.VIEWS` is still listed, with an empty `VIEW_DEFINITION` (the findings, "View definitions").
- **An outer join is every spelling the server accepts**, as 0-1c lists them: `LEFT` or `RIGHT`, an optional `OUTER`, then `JOIN`; the same after `NATURAL`; and the ODBC escape `{ OJ ... }`.  The gate matches tokens, not two fixed words.  MariaDB's `(+)` needs Oracle mode, which 2-3 refuses.
- **The views a statement reads are found from its text, never from origins.**  Every identifier of the statement that names a view in the catalog is one (looked up by the rule of this phase for the describer's own SQL), and each view's definition is followed through the views it reads (`information_schema.VIEWS.VIEW_DEFINITION`).  Measured by the review, and by 0-1c on all six images: `SELECT x.lit FROM (SELECT lit FROM v_lj) x` keeps `NOT_NULL` while every row is `NULL`; the text holds no outer join and no origin names the view.
- **The `ROLLUP` gate, MariaDB.**  A statement whose tokens hold `ROLLUP` has every column nullable, `heuristic`.  It is a flavour member.  Inside a view, a derived table or a CTE, MariaDB flags a `ROLLUP` right (the findings, "`ROLLUP`").
- **MariaDB loses base columns too.**  Read through two nested derived tables, a derived table over a view, or a parenthesised group, a `NOT NULL` base column on the nullable side keeps `NOT_NULL` on MariaDB (the findings, "Nullability").  Each reports an alias or a view as its origin, so the gate widens it, except under an alias named like a real table, which only 2-1's rule on declared aliases catches.
- Everything else takes the server's flag, with a `nullableSource` that says so.
- The findings' second probe set (`probes/nullability-2.md`, 195 columns per server, the nullable side never matching) becomes a database test: with the gates, no column is not null where a `NULL` was seen.  The findings evaluated the gate on it: with 2-1's origins it leaves no wrong flag and widens 21 columns on MySQL and 23 on MariaDB; with the research's base origin alone it leaves 8 on MariaDB ("The gate").

**Done when.**  That test passes on all pinned images of both engines; fixtures cover the outer join in the text in each spelling, inside a view, inside a view of a view, a view read inside a derived table and inside a CTE, a view under an alias, a CTE named like a real table, a view aliased like a real table inside a parenthesised group, the unreadable view, and `ROLLUP` on each engine, in the statement and inside a view.

**Needs.**  2-1.

## 2-8 MariaDB's `RETURNING`

**Goal.**  `INSERT ... RETURNING`, `DELETE ... RETURNING` and `REPLACE ... RETURNING` on MariaDB describe their columns.

- The server prepares these with no columns.  The describer prepares a rewrite, `SELECT <list> FROM <target table>`, for the types, origins and flags, and the statement itself for its parameters.  The rewrite is built from the lexer's tokens, holds nothing but the user's list and the target's name, and goes through the checks of 2-3.
- A list the rewrite cannot carry (a subquery, `*` with a qualified name the target does not have) is a describe failure with a diagnostic, never a wrong answer.
- Whether `RETURNING` is rewritten is a flavour member; MySQL refuses the syntax itself.

**Done when.**  Fixtures on MariaDB cover each statement kind, `RETURNING *`, expressions, and a refused list; a database test compares the described columns with the metadata of a real execution in a transaction that is rolled back.

**Needs.**  2-2, 2-3.

## 2-9 Safety: nothing a `.sql` file holds runs

**Goal.**  The describer's case that no statement runs is written down and held by tests on every pinned image.

- `Describer/SafetyTests.cs` in each database project holds the research's 18 canaries (the versioned-comment pair differs by engine), each checking the state before and after: the rows of the canary tables, the side-effect log, the lock, the sequence.
- A unit test fails if any code under `Describing/MySql/` calls `ExecuteReader`, `ExecuteNonQuery` or `ExecuteScalar` with the user's text, uses `CommandBehavior.SchemaOnly`, or sends `EXPLAIN`.  The catalog and open calls are the describer's own fixed SQL and are named in the test, which also fails if one of them carries a value and is not prepared, or builds its text from a name.
- A canary for the describer's own SQL: a statement whose derived-table alias, CTE name and view-like identifier hold a quote and a backslash, described under each pairing of the connection string's `NoBackslashEscapes` and the server's mode that 1-4 lets open.  Nothing but the lookups runs.
- `docs/architecture/mysql-describer.md` gains "Why a query cannot run a statement", in the eight steps of the research, and `src/SqlSource.Tool/Describing/MySql/AGENTS.md` gets the rule with its reason.

**Done when.**  The canaries pass on default, floor and, by a manual run recorded in the pull request, the in-between MariaDB images.

**Needs.**  2-3, and 2-1, whose catalog lookups the canary of the describer's own SQL goes through.

## 2-10a Proofs: which side of which join, in the statement's own text

**Goal.**  A column the outer-join gate widened is narrowed back when the statement's text proves it is not on a nullable side.  A statement that reads a view keeps the gate's answer until 2-10b.

- A reader of the family's `SELECT`: its `FROM` tree with join kinds, derived tables and CTEs, down to the tables and views it names.  One reader for both engines; the syntax of one engine (`LATERAL`, MariaDB's `FOR SYSTEM_TIME`) is a flavour switch.
- For each result column, the reader says whether its source is on the preserved side of every outer join between it and the result.  If so, and the column's own expression is one the server flags correctly on a preserved side (the research's controls), the server's flag is used and `nullableSource` names the proof.
- Anything the reader does not understand leaves the gate's answer.  A proof never makes a column not null on its own: it only removes the gate's widening.

**Done when.**  The second probe set's widened columns that the server had right, in statements that read no view, are narrowed, and none of its wrong ones is; unit tests cover nested derived tables, a CTE, and each form the reader gives up on.

**Needs.**  2-7.

## 2-10b Proofs: following a view's definition

**Goal.**  The reader of 2-10a follows a view into its definition, so that a column of a view is narrowed like a column of a derived table.

- A view's definition is SQL the server wrote, read from the catalog: it is lexed and read by the same reader, under the server's own quoting, not the file's dialect options.  No existing describer reads a view's definition; this is new ground and is why it is a unit of its own.
- A view of a view is followed to the base tables.  A definition that cannot be read, or that the reader does not understand, leaves the gate's answer for every column of that view.

**Done when.**  The rest of the second probe set's widened columns that the server had right are narrowed, and none of its wrong ones is; unit tests cover a view, a view of a view, a view inside a derived table, and an unreadable view.

**Needs.**  2-10a.

## 2-11 Proofs: predicates that reject null, and aggregates

**Goal.**  Two classes the server answers nullable are proven not null.

- An outer join whose nullable side a predicate rejects `NULL` for (`IS NOT NULL`, a comparison with a value) is an inner join for the columns of that side.  The predicate is in `WHERE`, or in the `ON` of an inner join that encloses the outer join.  **The outer join's own `ON` rejects nothing**: `LEFT JOIN orders o ON ... AND o.total > 0` still returns `NULL` (measured by the review, and by 0-1c on all six images).
- An aggregate (`SUM`, `MIN`, `MAX`, `AVG`) over an argument proven not null is not null when **its own query block** has `GROUP BY` and no `ROLLUP`, and it is not a window function.  An aggregate with no `GROUP BY` in a derived table stays nullable though the outer query groups, and so does `SUM(...) OVER` a frame that can be empty (both measured by the review, and by 0-1c on all six images, with each near miss below).
- Each proof is recorded in the events, so `replay` shows why a column is not null.

**Done when.**  Unit tests and fixtures cover each rule and its near misses (`OR`, a predicate under `NOT`, `<=>`, `IS NOT TRUE`, `COALESCE(o.x, 0) > 0`, the outer join's own `ON`, `ROLLUP`, an aggregate over a nullable column, an ungrouped aggregate in a derived table, a windowed aggregate); the first probe set's rows of these classes are exact on every image.

**Needs.**  2-10b.

## 2-12 Proofs: total functions and subqueries

**Goal.**  The rest of the research's noise is narrowed.

- A function that is never `NULL` for arguments that are not, over proven arguments.  **No function is on the list by reasoning.**  Measured by the review on `NOT NULL` columns, and by 0-1c on all six images: `CAST(bin AS CHAR)` of a `VARBINARY` holding `0xFF` is `NULL` on MySQL; `CONCAT` of two strings whose result passes `max_allowed_packet` is `NULL` on every server; `CAST(dt AS DATE)` of a zero `DATETIME` is `NULL` on MySQL 9.7 and not on 8.4.  The server's "nullable" was right each time and the research's hand-written truth wrong.  So each entry carries the conditions on its arguments under which 0-1c could not make it return `NULL`, an entry with no such conditions is dropped, and an entry may differ by engine.  The findings' candidates ("Functions thought never null"): `UPPER` and `LOWER` over any argument; `CONCAT` when its result's greatest length in bytes, each argument's greatest length in characters times the longest character of the result's character set, is below the server's `max_allowed_packet`, which a server may set as low as 1 KiB; `CAST(... AS CHAR)` and `CONVERT(..., CHAR)` over a numeric, temporal or non-binary string argument on MySQL, and on MariaDB over an argument bounded as for `CONCAT`; `CAST(... AS DATE)` on neither engine, since a zero date is `NULL` under modes the describer cannot see.  The list is closed and each entry has a test on both engines; `/`, `DIV`, `%` and anything not listed stay nullable.
- `COUNT` in a scalar subquery; the anchor and recursive members of a recursive CTE when both are proven.
- A parity table in `docs/architecture/mysql-describer.md`: each row of the research's nullability table, with what the describer now answers and why.

**Done when.**  On both probe sets the describer has no wrong not-null on any image, and the remaining over-nullable columns are listed in the architecture page with their reason; what is left is recorded in `docs/tech-debt` as TD-0051 and TD-0071 record it for the other engines.

**Needs.**  2-11.

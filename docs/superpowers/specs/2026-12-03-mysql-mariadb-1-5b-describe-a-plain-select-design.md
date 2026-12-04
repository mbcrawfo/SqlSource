# 1-5b - Describer: describe a plain `SELECT`

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 1.  **Needs:** 1-5a, 1-2, 0-1c (the wire metadata of the slice's types).  **Closes:** nothing; it fills the `DescribeAsync` that 1-4 stubbed.

## Goal

A session of the family describes a `SELECT` of base-table columns with parameters, and a statement without rows: each column's name, type and nullability, each parameter's type, and the result kind, for the types of 1-2's map.  The first fixture cases are recorded on each engine, and the tool's tests replay them with no database.

The answer is the server's alone: no catalog, no origin and no gate yet.  That is enough for 1-6 to take one query through the generator, and every later unit of phase 2 widens it.

## Today

- After 1-5a, the session's `PrepareAsync` asks the call `prepare` and answers a `MySqlFamilyPrepareAnswer`: `Statements`, how many statements the driver made of the text, the `Columns` and `Parameters` of the one statement, each a `MySqlFamilyColumnDefinition` (`Schema`, `Table`, `OrgTable`, `Name`, `OrgName`, `CharacterSet`, `ColumnLength`, `Type`, `Flags`, `Decimals`), or an `Error`.  `MySqlFamilySession.DescribeAsync` still throws.
- A describe gets a `DescribeRequest`: `Name`, `Sql`, `Parameters`, and the file's dialect choice, which 0-4a adds.  It answers a `QueryDescription`: `ResultKind`, a `DescribedParameter(Name, Type, TypeSource)` for each parameter, `Columns` of `SidecarColumn`, `MatchesTable`, `Plan` and `TableMatch`.  A `SqlQueryParameter` holds the `Type` its `-- param:` marker declares, or null.  `DescriberSql.Lex` gives the lexemes, a parameter's use being a `SqlLexemeKind.Parameter`.
- `SampleSql.Build` writes a list's null test as `(SELECT NULL)` on PostgreSQL and `NULL` on SQL Server; 1-1b made the family's arm `NULL` too, as data, and listed no stub for it.
- `ToolDiagnostics` already has what the slice reports: `SQLSRC225`, `226`, `228`, `229`, `230`, `231` and `262`.
- 1-2's `MySqlType` holds a `name`, the type's one word, `unsigned`, and a `length` in characters for `char` and `varchar`; its map has rows for the five integer types, signed and unsigned, and for `char`, `varchar` and `text`.
- `DescriberFixtureTests` replays every case of every engine's folder, choosing the describer in `DescriberOf` by the folder's name, and lists each engine's cases.  PostgreSQL's and SQL Server's projects each have a `FixtureCasesTests`, which describes the cases live or records them under `SQLSOURCE_RECORD_FIXTURES`, and a `FixtureVersionTests`.  1-4 gave the family its folders, schemas, empty `revision.json` files and the rows of `tools/record-fixtures.sh`.

## Design

### One describe, step by step

`MySqlFamilySession.DescribeAsync`, with what it makes of the answer in `MySqlFamilySession.Builders.cs`:

1. **Declared types.**  `Statements/DeclaredType.Read(string text)` reads each parameter's declared type by the tool's own grammar, in any case: `tinyint`, `smallint`, `mediumint`, `int` or `integer`, `bigint`, each with an optional `unsigned`; `char(n)` and `varchar(n)`; `text`.  Anything else is `SQLSRC228` through `DescribeFailures.DeclaredType`, with the reason "it is not a type the describer reads".  A declaration is never sent to the server, so nothing validates it but this reader.
2. **`prepare`**, of the request's SQL and the names of its parameters.  An `Error` is `SQLSRC225` at `describe columns`, with the message's text and the line `Error <number> (<state>): <message>`.
3. **One statement.**  `Statements` above one is `SQLSRC230`, with the help "make the query one statement".  The driver split the text and prepared each piece, which ran nothing; the describer still answers for one statement alone.
4. **The parameters agree.**  The parameter uses that the lexer finds under the rules of the request's dialect choice, in order, are set beside the parameter definitions.  Another count is `SQLSRC231` at `check parameters`, naming `MySqlConnector` and both counts, since a `-- variable:` marker or a versioned comment can make the two read a text differently.  2-3 makes it a comparison of names.
5. **No column is computed from a parameter.**  In a statement with columns, a use in a select list is refused (below).  It comes before the types, so that a user is not told to declare a parameter and then refused for its column.
6. **Each parameter's type.**  A declared type wins, with `typeSource` `declared`.  Otherwise the definitions at its uses vote, but not at a use with no context (below).  The voting uses give `inferred` when they agree and `SQLSRC262` when two differ.  Two agree when their whole `MySqlType` records are equal, `unsigned` and `length` included, and not when their one word is: the entry holds one record, and choosing a length or a sign between two would be a guess.  `SQLSRC226`, with the help "declare the parameter's type with -- param:", is for a parameter no use votes for, and for a voting definition of wire type `NULL` or of a type outside the table below.
7. **The result.**  No column is `ResultKind.None`, with no columns, plan or table match.  Otherwise `Columns/MySqlFamilyColumns.Build` gives each column its name, its type, its nullability, and no origin, identity or computed; the plan is `skipped`, as SQL Server's is, and the table match `no-origin`.  A type outside the table is `SQLSRC229` with the wire type's name.

The describer still names none of the decision events of 0-4b: it decides nothing the server did not.

- **The uses.**  `Statements/ParameterUses.Read(string sql, SqlDialectRules rules)` gives each use in order as a `ParameterUse(string Name, bool HasNoContext, bool InSelectList)`, from the lexer's lexemes alone: a text lexeme is cut into words and punctuation, a quoted one and a comment are neither, and the depth of parentheses is counted.
  - **A select list** runs from a word `SELECT` to the first `FROM` at that `SELECT`'s depth, or to the end of the depth.  A use is `InSelectList` when the innermost `SELECT` around it is still in its list, so a use in a subquery's `WHERE` is not, and one in a derived table's or a CTE's list is.
  - **`HasNoContext`**: the words after the use are `IS NULL` or `IS NOT NULL`; or the use is a whole item of a select list, with `SELECT` or a comma before it and a comma, `AS`, `FROM`, a closing parenthesis or the end after it.  The server types such a use with a filler: `(? IS NULL OR id = ?)` gives `VAR_STRING` and `LONGLONG` on MySQL, as measured for this epic, and the manual says of `SQLSRC262` that the optional filter is not that error.
- **A column computed from a parameter is refused.**  A prepare of `SELECT id * ? AS scaled` types the column from the marker, `DOUBLE` on MariaDB and `LONGLONG` on MySQL, while generated code sends a literal, and `id * 1.5` is a `NEWDECIMAL`: the described type is not the type read (measured for this epic on both floors and defaults; to be confirmed by the findings, 0-1b).  So in a statement with columns, a use that is `InSelectList` is `SQLSRC226` at `describe columns`, naming the parameter, with the help "a parameter in a select list gives its column a type that the value sent may not have; keep the parameter out of the select list".  `SQLSRC226` and no new id, since 2-5 replaces the refusal.  It refuses more than it must, a use in the list of a subquery of a `WHERE` among them, which a reader of tokens cannot tell from a derived table; a use in a `WHERE`, a `LIMIT` or a `VALUES` is untouched, and so is a statement without rows.
- **No flavour member for parameters.**  MariaDB gives every parameter the wire type `NULL` and MySQL a coarse type (the research; to be confirmed by the findings, 0-1c), so the one rule of step 6 types a parameter on MySQL and asks for a declaration on MariaDB with no question of the engine.  2-5 adds the flavour's member when a rule needs one.
- **A list** is its element here: its sample is one value, and the binder's side is 3-2's.

### Nullability in the slice

A column's `nullable` is the complement of the `NOT_NULL` flag, 1, with `nullableSource` `server`.  The flag is wrong for a computed column of a view, derived table or CTE through an outer join, and under `ROLLUP` on MariaDB.  One comment, at the line of `MySqlFamilyColumns` that reads the flag, says that the answer is unsafe, why, and that the gates of 2-7 stand in front of it; the engines are dark, so no user sees it.

### From the wire to `MySqlType`

`Types/MySqlFamilyTypes.FromDefinition` is the one mapping, for columns and parameters.  The codes and flags are the protocol's (the research; 0-1c):

| Wire type | Condition | Type |
|----|----|----|
| `TINY` 1, `SHORT` 2, `INT24` 9, `LONG` 3, `LONGLONG` 8 | | `tinyint`, `smallint`, `mediumint`, `int`, `bigint`; unsigned by flag 32 |
| `STRING` 254 | character set not 63; neither flag 256 (`ENUM`) nor 2048 (`SET`) | `char`, of length ÷ 4 |
| `VAR_STRING` 253, `VARCHAR` 15 | character set not 63 | `varchar`, of length ÷ 4 |
| `BLOB` 252 | character set not 63; length 262140 | `text` |

- These are the rows of 1-2's map.  Anything else is refused by its wire type's name, the other three sizes of text included.  A `TINY` of length 1 is a `tinyint` here, as 1-2's map has it, until 2-2.
- A length is in bytes at four to a character, because the driver asks for `utf8mb4` on every connection (the research gives 400 for `VARCHAR(100)`; 0-1c).  A length that four does not divide is refused.
- Character set 63 is binary, which the slice does not map.
- The record is written as 1-2 reads it: the one word, `unsigned`, the `length`, and a `name` spelled from them with no display width, `int unsigned`, `varchar(100)`.

### `SampleSql`

1-1b gave the family's arm `NULL`, as SQL Server's has: no plan is read, so nothing can fold the test into a join's kind, and the server is asked nothing of the list.  This unit confirms the arm against what it describes and writes no code for it: the case `select-list-null-test`, replayed and live on each engine, shows that the sample prepares and types the list from its use after `IN`.  The arm changes only if a server refuses `NULL` where a null test may stand, and then to what that server takes.

### Fixtures

Cases on each engine, each a `query.sql` of one query, recorded with `tools/record-fixtures.sh mysql` and `mariadb`:

| Case | Holds |
|----|----|
| `select-columns` | Every type of the table above, from `accounts` and `integer_values`, with no parameter |
| `select-declared-parameters` | An `int` and a `varchar(100)` declared |
| `select-reused-parameter` | One declared parameter used twice |
| `select-list-null-test` | A declared list with its null test, whose sample holds `NULL` |
| `insert-values`, `update-set`, `delete-where` | Declared parameters, and `resultKind` `none` |
| `select-inferred-parameters`, MySQL only | No declaration: `bigint` and `varchar(16383)`, as the server gave them |
| `select-optional-filter`, MySQL only | `(@id IS NULL OR id = @id)` with no declaration: `bigint`, from the use that has a context |

The refusal of a column computed from a parameter has no recorded file.  A case is a described query with an `expected.json`, `FixtureReplay` throws for a refusal, and the recording script writes cases alone.  It is held twice instead.  A unit test for each engine answers `prepare` from `MySqlFamilyScript`, which is test code that builds an answer in C#, as `SqlServerScript` does for SQL Server's refusals: no capture, so the outline's rule for recorded files does not reach it.  What keeps that answer true to the server is the linked database test beside it, which describes `SELECT id * @factor AS scaled FROM integer_values` on each engine's default and floor and asserts both the refusal and the column's wire type that the script's entry holds.

`tests/DatabaseTests/MySqlFamily/Describer/FixtureCasesTests.cs` and `FixtureVersionTests.cs` are linked into both projects, as `SqlSource.DatabaseTests.MySqlFamily.Describer.FixtureCasesTests`, the name 1-4's rows of the script hold.  Each takes its engine's folder and its describer from the fixture's dialect member of 1-3b, and its version from the registry of 0-7a.

## Tests

- **Unit**, in `tests/SqlSource.Tool.Tests/Describing/MySql/`, over `MySqlFamilyScript`: each step's success and each of its failures, with the diagnostic's arguments and step; a declared type winning over the server's; `ParameterUses` for each form of both flags and its near misses (`FROM` inside a call, a `UNION`'s second list, a nested subquery); the optional filter typed and the two refusals of a computed column replayed; each row and each refusal of the type table; `DeclaredType` for every form and near miss; `SampleSql` for both dialects.
- **Replay**, with the switch on as 1-1a hands it to a test.  `DescriberFixtureTests` gains the two describers in `DescriberOf` and the lists of both engines' cases, and `DescriberRevisionGuardTests` holds both folders to what 1-1c asks of a dark engine: the fingerprints of `revision.json`, at revision 1.
- **Database**, linked, on default and floor: `FixtureCasesTests` and `FixtureVersionTests`; each type of the table read live from the two tables, with its nullability; a parameter with no declaration, typed on MySQL and `SQLSRC226` on MariaDB, the expectation taken from the fixture's dialect member; `SELECT id * @factor AS scaled`, refused, with the wire type of its column; the same parameter in a `WHERE`, described; a text of two statements, `SQLSRC230`, after which `victim` still holds no row.

No fixture, bundle, sidecar or golden file of PostgreSQL or SQL Server changes.  "Done when": the unit tests replay the cases; `CallRecordTests` holds the records since 1-5a; the database tests describe the slice's queries on default and floor.

**Before it asks to push**, the unit runs its database tests on MariaDB's two in-between images, 11.4 and 11.8, locally, by the commands of `tests/DatabaseTests/README.md`, and says so in its pull request: CI runs the default and the floor, and the nightly run comes after the merge.  That is part of "done when".

## Documents

- `src/SqlSource.Tool/Describing/MySql/AGENTS.md`: a declaration is never sent; the flag's answer is unsafe until the gates; a change to what the describer asks or answers records the fixtures again and, while dark, raises nothing.
- `docs/architecture/tool.md`: the family's null test in "Describing", and the paragraph of 1-4 gains the describe.
- `tests/DatabaseTests/MySql/README.md` and `MariaDb/README.md`: "The describer's fixtures", with the recording procedure.
- The templater's corpus, written again for the cases' `query.sql` files.
- The outline: the row of `MySqlFamilySession.DescribeAsync` leaves "Stubbed arms".
- `tools/test-scopes.txt`: this unit, the first that needs both 1-2 and 1-4, owns the lines of the generator's files of the family, one for each file, scoped `mysql,mariadb`: `src/SqlSource/Snapshot/MySqlType.cs`, `src/SqlSource/Generation/Types/Maps/MySqlTypeMap.cs`, `src/SqlSource/Generation/Types/Drivers/MySqlConnectorProbe.cs` and `src/SqlSource/Generation/Emitting/MySqlParameterBinder.cs`.  What it creates itself needs none: the cases are under 1-4's patterns of the fixtures' folders, `Types/`, `Columns/` and `Statements/` under its pattern of `Describing/MySql/`, and the linked tests under 1-3b's.

## Out of scope

- Origins, the catalog, identity and the table match: 2-1.  Every other type, `TINYINT(1)` and bind names: 2-2.
- The lexer's statement checks, the driver's parameter names and the SQL mode: 2-3.  The error map and decision events: 2-4.
- Other declared types and the flavour's member for parameter types: 2-5, which also replaces the refusal of a column computed from a parameter with the real answer, from 0-1b's measurement of it.  Types from context: 2-6.  The gates: 2-7.
- A sidecar in a project and a generated method: 1-6.

## Left to the plan

- The names of tests and constants, and the exact SQL of each case.
- Whether `MySqlFamilyColumns` and `MySqlFamilyTypes` return an `Outcome` or a null for a refused type.

## Risks and checks first

- **1-2's record** decides what `MySqlFamilyTypes` and `DeclaredType` write: read what merged, and write what its reader and map read.  MariaDB's catalog spells an integer with a display width, which 2-2 meets and the slice does not.
- **The findings of 0-1c** decide the table: the codes, the flags, the length of each text type and the parameter types of each engine.  A row that differs there changes the row here; a text length that is not the column's bytes at four to a character goes back to the owner, since the slice has no catalog to ask.
- **The two rules of a use** rest on what the server answers for a marker with no context (0-1c) and for a column over a marker (0-1b) on each image: read both first.  If a use the slice lets vote has a filler type there, it joins `HasNoContext`.
- **A floor image that answers otherwise** than its default shows in `FixtureCasesTests` on the floor leg; such a case gets a declaration, or leaves the slice.
- **Read what merged of 1-5a**: if its reset gave way to closing at the session's end, nothing here changes.

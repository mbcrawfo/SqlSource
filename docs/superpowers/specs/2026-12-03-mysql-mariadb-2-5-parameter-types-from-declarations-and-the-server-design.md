# 2-5 - Describer: parameter types from declarations, casts and the server

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 2.  **Needs:** 2-2.  **Closes:** the outline's open decision 1 (owner, 2026-12-12).

## Goal

A parameter has a type when the user declared it, when it is cast, or when MySQL inferred a type that can be trusted; a result column computed from a parameter is described when, and only when, its type cannot move with the value sent.  The rules of how one name's uses combine are settled here, so that 2-6 only adds a source.

## The owner's decisions

- **A result column computed from a parameter needs a cast** (2026-12-12).  A use of a parameter in a select list is accepted only as the whole operand of a `CAST(@p AS <type>)` or `CONVERT(@p, <type>)`.  Anything else in a select list stays refused, with the help "wrap it in CAST(@p AS <type>)": `id * @p`, `CONCAT(name, @p)`, `CASE WHEN @p THEN ...`, a bare `SELECT @p`.  0-1b measured why ("A column computed from a parameter"): the prepare's type of an uncast use and the type of an unprepared run differ on both engines, by value, and a prepare with literals or a prepared run does not repair it; a cast gives one C# type at the prepare and at every run, but for `SIGNED` and `UNSIGNED` on MariaDB.
- **A cast to `SIGNED` or `UNSIGNED` types its column `bigint` or `bigint unsigned`** on both engines, when the prepare types the column as an integer (2026-12-12).  MariaDB's prepare gives `LONG` for `CAST(@p AS SIGNED)`, `+ 1`, `GREATEST` and `COALESCE` over it, and a run gives `LONG` or `LONGLONG` by the value's digits; `bigint` reads every run.  MySQL gives `LONGLONG` already.
- **MySQL's string type for a `?` never votes** (2026-12-12).  The server types a use with no context `VARCHAR(65532)`, the same as a use beside a string column, and the two cannot be told apart; a use beside a `latin1` or `utf8mb3` column gets the longest `VARCHAR` of that character set, never the column's length.  So a server type of the string category is never a vote, and a parameter compared with a string column takes its type from context (2-6) or a declaration.

## Today

After 1-5b and 2-2:

- `MySqlFamilySession.DescribeAsync`: a use `InSelectList` in a statement with columns is `SQLSRC226` (`MySqlFamilyErrors.ParameterInSelectList`).  `DescribedOf` (`MySqlFamilySession.Builders.cs`) gives a declared type with `typeSource` `declared`, or the type the definitions at its uses vote for, a use with `HasNoContext` left out, with `inferred`; no voting use is `SQLSRC226`, two different records `SQLSRC262`.
- `Statements/DeclaredType.Read` reads the slice's grammar: the integer types, `char(n)`, `varchar(n)`, `text`.  2-2 gives `Types/ColumnTypeText.Read`, the catalog's spelling of every type.
- `Statements/ParameterUses` gives `ParameterUse(Name, HasNoContext, InSelectList)`; 2-1 made its token reader `FamilyTokens`.
- MariaDB answers every parameter `NULL(0)` with character set 63, flags 128; MySQL a coarse type: `LONGLONG(21)`, `NEWDECIMAL(67,30)`, `DOUBLE`, the temporal types, `VAR_STRING` of the character set's longest `VARCHAR` (the findings, "Parameter types").
- `typeSource` takes `inferred`, `inferred-from-copies` and `declared` (`schemas/sidecar-v1.schema.json`, `SidecarValues.TypeSource`).
- The fixture `select-inferred-parameters` (MySQL) records `bigint` and `varchar(16383)` with no declaration.

## Design

### Declarations

- `DeclaredType.Read(text, flavour)` reads by `ColumnTypeText`'s grammar, so a declaration is spelled as a column is, plus the aliases a `CREATE TABLE` takes for a type the map has: `integer` (`int`), `bool` and `boolean` (`tinyint(1)`), `dec`, `numeric` and `fixed` (`decimal`), `double precision` (`double`).  `real` is not read: it is `double` or `float` by the session's `REAL_AS_FLOAT`.  `signed` is read and means nothing.  A display width on an integer type is read and dropped, as `ColumnTypeText` drops the catalog's.
- **A type the engine does not have is refused**, `SQLSRC228` with the reason "it is not a type of {engine}": `uuid`, `inet4` and `inet6` on MySQL; `vector` below the engines' versions is not checked, since the describer does not know the version of every server the code runs on.  The engine's types are a flavour member, `MySqlFlavour.DataTypes`, the one difference here.
- **A declaration is never sent to the server** (my call).  `CAST` takes few names, a different set on each engine (the findings, "Declared types"), so a server check could test only a name mapped from the declaration and would prove nothing the grammar does not.  `AGENTS.md`'s rule that `DeclaredType` is all that checks a declaration stays.

### Casts

`Statements/ParameterCasts.Read(tokens)` finds each use that is the whole first operand of `CAST(<use> AS <type>)` or `CONVERT(<use>, <type>)` (a `CONVERT(<use> USING <charset>)` is not a cast to a type, and is refused in a select list), and reads `<type>` by `CAST`'s grammar on both engines: `SIGNED [INTEGER]`, `UNSIGNED [INTEGER]`, `DECIMAL[(p[,s])]`, `DEC`, `FLOAT`, `DOUBLE`, `DATE`, `TIME[(n)]`, `DATETIME[(n)]`, `CHAR[(n)] [CHARACTER SET ...]`, `NCHAR(n)`, `BINARY[(n)]`; MySQL's `FLOAT(n)`, `DOUBLE PRECISION`, `REAL`, `YEAR`, `JSON`; MariaDB's `INT`, `INTEGER`, `SIGNED INT`, `VARCHAR(n)`, `UUID`, `INET4`, `INET6` (the findings, "Declared types").  A target `CAST` does not take on the file's engine is left to the server, which rejects it at prepare (`SQLSRC225`).

- **The cast's target is the use's context**: it votes the target's type, with `typeSource` `context`.  `SIGNED` is `bigint`, `UNSIGNED` `bigint unsigned`, and so are MariaDB's `INT`, `INTEGER` and `SIGNED INT`, which are `SIGNED` there (`CAST(9000000000 AS INT)` gives 9000000000 on `mariadb:12.3.4`, checked by the review of these specs), `DECIMAL` without `(p,s)` `decimal(10,0)`, `CHAR` without a length `varchar(16383)`, `CHAR(n)` `char(n)`, `BINARY(n)` `binary(n)`, the rest as written.  The value is converted by the cast, so the parameter's C# type is the target's on either engine.
- **In a select list**, a cast use is accepted only in the select list of the statement's outermost query block, when that block is no set operation and its list holds no `*`, so that the item maps to its result column by position (my call: a cast in a derived table's, a CTE's or a `UNION` member's list reaches the result through an item that holds no cast, and on MariaDB its column would be `int` where a run gives `LONGLONG`).  Elsewhere a cast use in a select list is refused, with the help to move the cast to the outer select list.  Any other use is refused as today, with the help changed to "wrap it in CAST(@p AS <type>), which fixes its column's type".  The refusal still covers a use in a subquery's select list that a reader of tokens cannot tell from a derived table's.
- **The column of such an item** is typed from the prepare (2-2's wire table), but where its select-list item holds a cast of a parameter to `SIGNED` or `UNSIGNED`, or on MariaDB to `INT`, `INTEGER` or `SIGNED INT`, and the prepare gives an integer type, the column is `bigint` or `bigint unsigned`.  One rule for both engines; it changes MySQL's answer for no case 0-1b measured.
- **A cast to `CHAR` gives a column whose length moves with the value** (MySQL: `MEDIUM_BLOB` at the prepare and `VAR_STRING` unprepared; MariaDB `VAR_STRING(0)` for a bare cast); the column's type is the prepare's, and its C# type, a `string`, is what holds.  The architecture page says so, and the fixture records it.

### The server's types

On MySQL a use's definition is a vote of `typeSource` `inferred` when:

- the use is not `HasNoContext` and not a cast's operand; and
- its type is not of the string category (`VAR_STRING` of any character set, which the decision above takes out); and
- 2-2's wire table reads it.

On MariaDB every definition is `NULL`, which 2-2's table refuses, so no use votes: one rule for both engines, as 1-5b had it, and no flavour member for where types come from (my call; the brief asked for one, and a rule that needs no engine question is the folder's practice).

### How one name's uses combine

Each use gives at most one vote: its context (a cast here; a column from 2-6), else the server's type.  Then, for the parameter:

1. A declaration wins over every vote, `declared`.
2. **Context votes, if any, decide.**  They must be equal records, or the parameter is `SQLSRC262` naming two of them.  `typeSource` `context`.
3. **On MySQL a context vote must be of the server's category for that use**, where the server gave one that votes.  A context of another category is dropped for that use and the server's type votes in its place, `inferred`: the server is right in every case 0-1c measured where the neighbouring column is not the type, a product, `LIKE` on a number, a `HAVING` alias (the findings, "Parameter types").  The categories are: integer, decimal, floating, `date`, `time`, `datetime` and `timestamp` together (MySQL types a `?` beside a `TIMESTAMP` column as `DATETIME`, so two categories would drop every timestamp column's context), `year`, string, binary, bit, json, spatial.  Within a category the context narrows the server's coarse type, an `int` for its `bigint`, `decimal(10,2)` for its `decimal(65,30)`.
4. **Otherwise the server's votes decide**, which must be equal records, or `SQLSRC262`.  `inferred`.
5. **No vote** is `SQLSRC226`, with the help "declare the parameter's type with -- param:".  On MariaDB this is every parameter without a declaration or a cast until 2-6, and after 2-6 every parameter that stands beside no column.

The optional filter `(@p IS NULL OR id = @p)` takes `id`'s type from 2-6's context, or on MySQL today the server's `bigint` from its second use, the first use not voting.

### `typeSource` `context`

`SidecarValues.TypeSource.Context`, `"context"`, joins the schema's enum, described: "'context': the tool took the type from where the parameter stands in the query: the type it is cast to, or the column it is compared with or written to."  2-6 writes it for a column.  The schema is live at merge; the description names no engine and no release.

## Fixtures

Recorded on both engines, and the cases of 1-5b that change are recorded again:

| Case | Holds |
|----|----|
| `select-inferred-parameters` (MySQL) | `id = @id` alone: `bigint`, `inferred`.  The string use moves to a unit test of its refusal |
| `select-optional-filter` (MySQL) | As 1-5b's: `bigint` from the second use |
| `select-declared-every-type` | One declared parameter of every type of 2-2's map, and each alias |
| `select-cast-columns` | Each cast target of both engines in a select list, bare and inside `+ 1`, `GREATEST`, `COALESCE`, a product: each column's type, `SIGNED` as `bigint`, and on MariaDB `INT` and `INTEGER` as `bigint` too, read at 9000000000 by the database test |
| `select-cast-parameter` | `WHERE created < CAST(@d AS DATETIME(6))` on MariaDB with no declaration: `datetime(6)`, `context` |
| `select-cast-char` | `CONCAT(name, CAST(@p AS CHAR))` and a bare `CAST(@p AS CHAR)`: `string`-typed columns whose length is the prepare's |
| `select-context-category` (MySQL) | `total * customer_id > CAST(@p AS SIGNED)`, a cast inside a comparison: `bigint`, `context` |

## Tests

- **Unit**, over `MySqlFamilyScript`: `DeclaredType` for every type, alias, display width and engine refusal; `ParameterCasts` for each target on each engine, `CONVERT ... USING`, a cast that is not the whole operand (`CAST(@p + 1 AS SIGNED)`), nested casts; the select-list rule's acceptance and each refusal, with its help; the `bigint` widening on MariaDB's `LONG` and its absence for a non-integer prepare; the merge, each step and each failure; MySQL's string type not voting, at every character set's length.
- **Replay** of the cases.
- **Database**, linked, on default and floor: the `SIGNED`, `UNSIGNED` and `CHAR` casts through the end-to-end project, a query `CastScaled` in `Queries/` of each engine, its sidecar written by `tools/describe-end-to-end.sh`, its method called with `7`, `int.MaxValue`, `9000000000` and `null`: those are the targets whose C# types `MySqlTypeMap` has before 3-1a, and the ones decision 18 rests on.  Every other target is read by a describer database test: each `select-cast-columns` column described, then the same text run by the test's own connection at the values 0-1b ran (`7`, `int.MaxValue`, `9000000000`, `2.5`, `null`), each value read with `GetFieldValue` of the described type's C# type.  That is the evidence the decision rests on, kept as a test.

## Documents

- `docs/architecture/mysql-describer.md`: "Parameters" rewritten: declarations, casts, the server's types, the merge; "A column computed from a parameter", with 0-1b's measurement and the rule.
- `src/SqlSource.Tool/Describing/MySql/AGENTS.md`: a select-list use is accepted only as a cast's operand, and why; the server's string type never votes.
- `schemas/sidecar-v1.schema.json`: `typeSource` `context`.
- The outline: open decision 1 closed; decision 17 (the cast), 18 (`bigint` for `SIGNED`), 19 (the string type never votes); the limits gain "a parameter in a select list must be cast, `CAST(@p AS <type>)`" and "on MySQL, a parameter compared with a string column needs that column as its context or a declaration".  `phase-2-describer.md`'s brief of 2-5 points at this spec.

## Out of scope

- Context from a column: 2-6.  What C# type each parameter type binds as: 3-1a and 3-2.
- A cast inside a `RETURNING` list: 2-8, which reads the rewrite's columns by the same rule.

## Left to the plan

- The names of readers and members; the wording of each help.
- Whether `ParameterUses` gains an `IsCast` member or `ParameterCasts` is asked beside it.

## Risks and checks first

- **The `bigint` widening** rests on 0-1b's ten texts; the `select-cast-columns` case and its database test run more shapes (a `CASE` around a cast, `IF`, `SUM`).  A shape whose run type differs from the described one goes back to the owner, not into a wider rule.
- **MySQL's prepare of a cast's operand**: the definition of `?` inside `CAST(? AS SIGNED)` is not read for a vote; check that a parameter used only there has no other vote that could disagree.
- **Re-recording `select-inferred-parameters`** changes 1-5b's MySQL case; the end-to-end `GetAccountInferred` is `bigint` and does not change.

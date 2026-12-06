# 1-5b: Describe a plain SELECT - Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `MySqlFamilySession.DescribeAsync` describes a `SELECT` of base-table columns with parameters, and a statement without rows, from the server's prepare alone, for the types of 1-2's map; the first fixture cases are recorded on both engines and replayed with no database.

**Architecture:** The describe reads the declared types, asks the one call `prepare` (1-5a), then checks and types everything from its answer with pure functions: `ParameterUses` (lexer-based uses of each parameter), `MySqlFamilyTypes` (wire definition to `MySqlType`), `MySqlFamilyColumns` (columns of the sidecar) and the session's builders.  No new call, record or diagnostic.

**Tech Stack:** C# (.NET 8/10), xUnit v3, Shouldly, MySqlConnector 3.0.0, Testcontainers.

**Spec:** `docs/superpowers/specs/2026-12-03-mysql-mariadb-1-5b-describe-a-plain-select-design.md` (read it whole; this plan does not repeat its reasons).

## What the code says that the spec did not

- `DescribeRequest.DialectChoice` exists (0-4a); rules are `SqlDialectRules.For(request.DialectChoice)`.
- `SampleSql.Build` already has the family arm (`text` as built) and `SampleSqlTests.Build_QueryOfMySqlOrMariaDb_HasNullForAListsNullTest` already holds it for both dialects: the unit adds no code there, and the case `select-list-null-test` confirms the arm live.
- The registry holds MySQL's `@@version_with_update` (`9.7.4.1`); a session records `VERSION()` (`9.7.4`).  So `FixtureVersionTests` takes its version from the registry through a static member of each fixture, `SessionVersionOf(string registered)` (MySQL cuts the hotfix, MariaDB is the same), and a live test holds that member to the running server's `VERSION()` on every leg.
- Measured on 2026-12-05 on `mysql:9.7.4.1`, `mysql:8.4.13.1`, `mariadb:12.3.4`, `mariadb:10.11.20`: every type of the spec's table answers as the spec says; a MySQL string parameter is `VAR_STRING(65532)`, character set 255, so `varchar(16383)`; `LIMIT ?` is `LONGLONG` with flags 160 (unsigned); MariaDB gives every parameter `NULL` (6); `id * ?` is `LONGLONG(31)` on MySQL and `DOUBLE(17)` on MariaDB.  Task 7 adds this to the findings.

## Global Constraints

- Nothing under `site/`, `examples/`, `README.md` or `src/SqlSource.Tool/README.md`.
- No new diagnostic id; only `SQLSRC225`, `226`, `228`, `229`, `230`, `231`, `262`.
- The help texts the spec fixes, verbatim: `make the query one statement`; `declare the parameter's type with -- param:`; `a parameter in a select list gives its column a type that the value sent may not have; keep the parameter out of the select list`.  The `SQLSRC228` reason: `it is not a type the describer reads`.  The `SQLSRC225` server line is `MySqlFamilyErrors.ServerLines(error)` (`Error <number> (<state>): <message>`).
- No fixture, bundle, sidecar or golden file of PostgreSQL or SQL Server changes.
- Recorded files only through `tools/record-fixtures.sh mysql` / `mariadb` on the default images; `revision.json` fingerprints are written from the guard's failure message with the reason `recorded while dark`, revision stays 1.
- Every new test that can hold both engines is a theory over `MySqlFamilyScript.Engines` (unit) or is linked into both projects (database).
- Each commit passes `./pre-commit-validation.sh`; run `./format.sh` first.  Conventional prefixes; end each message with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Login shell for every command: `zsh -lc '…'`.

## Review Focus

1. A trailing `;` after a select-list item (`SELECT @p;`) - counts as "the end" for `HasNoContext` (Task 3 test).
2. A parameter used in a `CASE` or function call of a select list (`SELECT COALESCE(@p, id) FROM t`) - refused as computed from a parameter, though it is no whole item (Task 3 flags, Task 4 refusal test).
3. A declared type written with odd case and spacing (`VARCHAR ( 100 )`, `Int  Unsigned`) - read, written back canonical (`varchar(100)`, `int unsigned`) (Task 2 test).
4. A column whose length four does not divide (a non-utf8mb4 connection) - `SQLSRC229`, never a wrong length (Task 1 test).
5. A list parameter with its null test on MariaDB with no declaration - `SQLSRC226`, not a crash on the `NULL` definition (Task 4 test).

---

## File structure

Create, under `src/SqlSource.Tool/Describing/MySql/`:

- `Types/MySqlFamilyTypes.cs` - wire definition to `MySqlType`, and the wire type's name.
- `Statements/DeclaredType.cs` - a `-- param:` type to `MySqlType`.
- `Statements/ParameterUses.cs` - `ParameterUse` and `ParameterUses.Read`.
- `Columns/MySqlFamilyColumns.cs` - the sidecar's columns.
- `MySqlFamilySession.Builders.cs` - each parameter's described type.

Modify: `MySqlFamilySession.cs` (`DescribeAsync`), `MySqlFamilyErrors.cs` (the failures), `AGENTS.md` beside them.

Tests: `tests/SqlSource.Tool.Tests/Describing/MySql/{MySqlFamilyTypesTests,DeclaredTypeTests,ParameterUsesTests,MySqlFamilyDescribeTests}.cs`; `tests/DatabaseTests/MySqlFamily/Describer/{FixtureCasesTests,FixtureVersionTests,DescribeTests}.cs`; fixture cases under `tests/SqlSource.Tool.Tests/Fixtures/Describers/{mysql,mariadb}/`.

---

### Task 1: The wire type table

**Files:**
- Create: `src/SqlSource.Tool/Describing/MySql/Types/MySqlFamilyTypes.cs`
- Test: `tests/SqlSource.Tool.Tests/Describing/MySql/MySqlFamilyTypesTests.cs`

**Interfaces:**
- Produces: `internal static class MySqlFamilyTypes` with
  - `public static Outcome<MySqlType, string> FromDefinition(MySqlFamilyColumnDefinition definition)` - failure is the wire type's name.
  - `public static string WireName(int type)` - the protocol's name: 0 `DECIMAL`, 1 `TINY`, 2 `SHORT`, 3 `LONG`, 4 `FLOAT`, 5 `DOUBLE`, 6 `NULL`, 7 `TIMESTAMP`, 8 `LONGLONG`, 9 `INT24`, 10 `DATE`, 11 `TIME`, 12 `DATETIME`, 13 `YEAR`, 15 `VARCHAR`, 16 `BIT`, 242 `VECTOR`, 245 `JSON`, 246 `NEWDECIMAL`, 247 `ENUM`, 248 `SET`, 249 `TINY_BLOB`, 250 `MEDIUM_BLOB`, 251 `LONG_BLOB`, 252 `BLOB`, 253 `VAR_STRING`, 254 `STRING`, 255 `GEOMETRY`; any other number as its digits.
  - `public static MySqlType Of(string dataType, bool unsigned, int? length)` - the record as 1-2 reads it: `Name` is `dataType`, then ` unsigned`, or `(length)` for `char`/`varchar`; `Precision`, `Scale`, `FractionalSeconds`, `Labels` null.  Task 2 uses it too.

Rules (spec, "From the wire to `MySqlType`"): 1, 2, 9, 3, 8 are `tinyint`, `smallint`, `mediumint`, `int`, `bigint`, unsigned by flag 32, at any length (a `TINY` of length 1 is `tinyint`); 254 with character set not 63 and neither flag 256 nor 2048 is `char` of length ÷ 4; 253 and 15 with character set not 63 are `varchar` of length ÷ 4; 252 with character set not 63 and length 262140 is `text`.  A length four does not divide is refused.  Every refusal gives `WireName(definition.Type)`.

- [ ] **Step 1: Write the failing tests.**  A theory over every accepting row (definitions as measured: `INT` `(3, 11, cs 63, flags 0)` -> `int`; `INT UNSIGNED` `(3, 10, 63, 32)` -> `int unsigned`, `Unsigned` true; each of the five types signed and unsigned with the lengths of `integer_values`; `TINY` length 1 -> `tinyint`; `VARCHAR(100)` `(253, 400, 255, 4097)` -> `varchar(100)`, `Length` 100; `VARCHAR` code 15 the same; `CHAR(2)` `(254, 8, 224, 4097)` -> `char(2)`; `TEXT` `(252, 262140, 45, 16)` -> `text`, `Length` null; MySQL's parameter `(253, 65532, 255, 0)` -> `varchar(16383)`); assert the whole record with `ShouldBe(MySqlFamilyTypes.Of(...))` and its `Name`.  A theory over refusals with the expected failure: `NULL` `(6, 0, 63, 128)` -> `NULL`; `DOUBLE` -> `DOUBLE`; `VARBINARY` `(253, 64, 63, 128)` -> `VAR_STRING`; `BINARY(16)` `(254, 16, 63, 128)` -> `STRING`; an `ENUM` `(254, 24, 255, 256)` and a `SET` `(254, 20, 255, 2048)` -> `STRING`; `BLOB` `(252, 65535, 63, 144)` -> `BLOB`; `MEDIUMTEXT` `(252, 67108860, 255, 16)` -> `BLOB`; `VARCHAR` length 401 -> `VAR_STRING`; an unknown code 99 -> `99`.
- [ ] **Step 2: Run, see them fail** (`zsh -lc 'dotnet test --project tests/SqlSource.Tool.Tests -- --filter-class "SqlSource.Tool.Tests.Describing.MySql.MySqlFamilyTypesTests"'`; build error).
- [ ] **Step 3: Implement `MySqlFamilyTypes`**, the table as a `switch` on `Type`.  Its doc comment states the rows and why ÷ 4 (the driver asks for `utf8mb4` on every connection).
- [ ] **Step 4: Run, see them pass.**
- [ ] **Step 5: Commit** `feat: the family describer maps a wire definition to a type`.

### Task 2: Declared types

**Files:**
- Create: `src/SqlSource.Tool/Describing/MySql/Statements/DeclaredType.cs`
- Test: `tests/SqlSource.Tool.Tests/Describing/MySql/DeclaredTypeTests.cs`

**Interfaces:**
- Consumes: `MySqlFamilyTypes.Of`.
- Produces: `internal static class DeclaredType` with `public const string NotRead = "it is not a type the describer reads";` and `public static MySqlType? Read(string text)` - null for anything outside the grammar.

Grammar, in any case, words separated by any white space, white space allowed around the parentheses: `tinyint`, `smallint`, `mediumint`, `int`, `integer` (written `int`), `bigint`, each with an optional `unsigned`; `char(n)` with `n` from 1 to 255; `varchar(n)` with `n` from 1 to 16383; `text`.  `n` is ASCII digits only.  Nothing else: no `signed`, no display width, no bare `char`.

- [ ] **Step 1: Failing tests.**  Theory of accepted texts and the record they give: `int` -> `Of("int", false, null)`; `INTEGER` -> `int`; `Int  Unsigned` -> `Of("int", true, null)` (`Name` `int unsigned`); each of the five with `unsigned`; ` varchar ( 100 ) ` -> `Of("varchar", false, 100)`; `CHAR(255)`; `varchar(16383)`; `TEXT`.  Theory of near misses, each null: `""`, `char`, `char(0)`, `char(256)`, `varchar(16384)`, `varchar(-1)`, `varchar(1.5)`, `varchar(100`, `int(11)`, `int signed`, `unsigned`, `bigint unsigned zerofill`, `text unsigned`, `tinytext`, `decimal(10,2)`, `varchar(１００)` (full-width digits), `int; drop table victim`.
- [ ] **Step 2: Run, see them fail.**
- [ ] **Step 3: Implement `DeclaredType.Read`** with a small hand-written scanner (no regex timeout needed for this size, but a `[GeneratedRegex]` with `RegexOptions.CultureInvariant | IgnoreCase` and an explicit timeout is acceptable).  Doc comment: a declaration is never sent to the server, so this reader is all that checks it.
- [ ] **Step 4: Run, see them pass.**
- [ ] **Step 5: Commit** `feat: the family describer reads a declared type`.

### Task 3: The uses of each parameter

**Files:**
- Create: `src/SqlSource.Tool/Describing/MySql/Statements/ParameterUses.cs`
- Test: `tests/SqlSource.Tool.Tests/Describing/MySql/ParameterUsesTests.cs`

**Interfaces:**
- Produces: `internal readonly record struct ParameterUse(string Name, bool HasNoContext, bool InSelectList);` (`Name` without its prefix, as written) and `internal static class ParameterUses { public static IReadOnlyList<ParameterUse> Read(string sql, SqlDialectRules rules); }`, every `SqlLexemeKind.Parameter` lexeme in order (`SqlLexeme.ParameterName`).

Algorithm (spec, "The uses"), from `DescriberSql.Lex(sql, rules)`:

- Tokens: each `Text` lexeme is cut into words (runs of letters, digits, `_` and `$`) and single punctuation characters, white space dropped; a `Quoted` lexeme is one opaque token (neither word nor punctuation); comments and hints are skipped (`DescriberSql.IsCommentOrHint`); a `Parameter` lexeme is a use.  Words compare ignoring case.
- Depth: `(` raises it, `)` lowers it.
- Select frames: a word `SELECT` at depth d pushes a frame `(d, inList: true)`, replacing a frame already at d; a word `FROM` at the depth of the top frame ends its list; a `)` that takes the depth below a frame's depth pops it.  A use is `InSelectList` when the top frame is in its list.
- `HasNoContext`: the next two words after the use are `IS NULL`, or the next three `IS NOT NULL`; or the use is at the depth of the top frame, that frame is in its list, the token before it is the word `SELECT` or `,`, and the token after it is `,`, the word `AS`, the word `FROM`, `)`, `;` or none.

- [ ] **Step 1: Failing tests.**  One fact per form, asserting the whole list, with `SqlDialectRules.MySql`, as a theory over both dialects' rules where the text lexes alike:
  - `SELECT id FROM accounts WHERE id = @id` -> `[("id", false, false)]`.
  - `SELECT id FROM accounts WHERE (@id IS NULL OR id = @id)` -> `[("id", true, false), ("id", false, false)]`; `@id IS NOT NULL` -> no context.
  - `SELECT @p` , `SELECT @p;`, `SELECT @p AS x FROM t`, `SELECT a, @p, b FROM t`, `SELECT (@p) FROM t` -> `("p", true, true)`.
  - `SELECT id * @f AS scaled FROM t` and `SELECT COALESCE(@p, id) FROM t` -> `(…, false, true)`.
  - `SELECT a FROM t WHERE x IN (SELECT b FROM u WHERE c = @p)` -> not in list; `SELECT (SELECT @p) AS x FROM t` -> in list, no context; `SELECT a FROM (SELECT @p AS b FROM t) d` -> in list; `WITH c AS (SELECT @p AS b) SELECT b FROM c` -> in list.
  - `SELECT EXTRACT(YEAR FROM @d) AS y FROM t` -> in list (the inner `FROM` is at another depth), has context.
  - `SELECT a FROM t UNION SELECT @p` -> in list, no context; `SELECT a FROM t UNION SELECT b FROM u WHERE b = @p` -> not.
  - `SELECT a FROM t LIMIT @n`, `INSERT INTO t (a) VALUES (@a)`, `UPDATE t SET a = @a WHERE id = @id` -> not in list, with context.
  - `SELECT 'x FROM @y', a FROM t WHERE a = @p` -> one use, `p`; `SELECT a /* FROM */ , @p FROM t` -> in list, no context.
  - `SELECT a FROM t WHERE (NULL IS NULL OR a IN (@ids))` -> `("ids", false, false)`.
- [ ] **Step 2: Run, see them fail.**
- [ ] **Step 3: Implement `ParameterUses.Read`**; doc comment says why each flag exists (spec) and that a reader of tokens refuses a use in a subquery's select list in a `WHERE` too.
- [ ] **Step 4: Run, see them pass.**
- [ ] **Step 5: Commit** `feat: the family describer reads the uses of each parameter`.

### Task 4: The describe

**Files:**
- Create: `src/SqlSource.Tool/Describing/MySql/Columns/MySqlFamilyColumns.cs`, `src/SqlSource.Tool/Describing/MySql/MySqlFamilySession.Builders.cs`
- Modify: `src/SqlSource.Tool/Describing/MySql/MySqlFamilySession.cs` (`DescribeAsync`, class remarks), `src/SqlSource.Tool/Describing/MySql/MySqlFamilyErrors.cs`
- Test: `tests/SqlSource.Tool.Tests/Describing/MySql/MySqlFamilyDescribeTests.cs`; delete `DescribeAsync_OpenedSession_ThrowsUntilItIsFilled` from `MySqlFamilySessionTests.cs`
- Modify: the epic outline (`docs/superpowers/specs/2026-12-03-mysql-mariadb-epic-design.md`): remove the `MySqlFamilySession.DescribeAsync` row of "Stubbed arms".

**Interfaces:**
- Consumes: Tasks 1-3; `MySqlFamilySession.PrepareAsync(query, request, token)` (1-5a).
- Produces:
  - `internal sealed record RefusedColumn(string Name, string WireType);` and `internal static class MySqlFamilyColumns { public static Outcome<EquatableArray<SidecarColumn>, RefusedColumn> Build(IReadOnlyList<MySqlFamilyColumnDefinition> columns); }` - ordinal, `Name`, type, `Nullable = (Flags & 1) == 0`, `NullableSource` `server`, origin, identity and computed null.  The one comment the spec asks for sits at the line that reads the flag.
  - In `MySqlFamilyErrors` (each `DescribeFailure`, `Written` = the rules' prefix + name):
    - `Rejected(DescribeRequest query, MySqlFamilyServerError error)` - `SQLSRC225`, args `[query.Name, error.Message]`, step `DescribeColumns`, `ServerLines(error)`, no help.
    - `SeveralStatements(DescribeRequest query)` - `SQLSRC230`, `[query.Name]`, `DescribeColumns`, help `make the query one statement`.
    - `ParametersDiffer(DescribeRequest query, int uses, int definitions)` - `SQLSRC231`, `[MySqlFamilySession.DriverName, query.Name, $"SqlSource reads {uses} uses of parameters and MySqlConnector {definitions}"]`, `CheckParameters`, help `a -- variable: marker or a versioned comment can make the two read the text differently: write the text so that both read the same parameters`.
    - `ParameterInSelectList(DescribeRequest query, string written)` - `SQLSRC226`, `[written, query.Name]`, `DescribeColumns`, the spec's help.
    - `NoParameterType(DescribeRequest query, string written)` - `SQLSRC226`, `DescribeParameters`, help `declare the parameter's type with -- param:`.
    - `UsesDisagree(DescribeRequest query, string written, MySqlType first, MySqlType second)` - `SQLSRC262`, `[written, query.Name, first.Name, second.Name]`, `DescribeParameters`, help `declare the parameter's type with -- param:`.
    - `ColumnType(DescribeRequest query, RefusedColumn column)` - `SQLSRC229`, `[column.Name, query.Name, column.WireType]`, `DescribeColumns`, help `cast the column to a type the describer reads`.
    - `DeclaredTypeRefused(DescribeRequest query, SqlQueryParameter parameter, string written)` - through `DescribeFailures.DeclaredType(query, new DeclaredParameter(written, parameter.Type), DeclaredType.NotRead, DescribeStep.ResolveType, EquatableArray<string>.Empty, help)`, help `declare tinyint, smallint, mediumint, int or bigint, each with unsigned or not, char(n), varchar(n) or text`.
  - `MySqlFamilySession.DescribeAsync` in the spec's order: 1 declared types (refuse the first unread, in the list's order, before anything is sent); 2 `prepare` of `request.Sql` with `[.. request.Parameters.Select(p => p.Name)]`, an `Error` is `Rejected`; 3 `Statements > 1` is `SeveralStatements`; 4 `ParameterUses.Read(request.Sql, SqlDialectRules.For(request.DialectChoice))`, count against `answer.Parameters.Count`; 5 with columns, the first use `InSelectList` is `ParameterInSelectList`; 6 each parameter of `request.Parameters` in order (builder below); 7 no column is `ResultKind.None` with columns, table, plan and match null; otherwise `MySqlFamilyColumns.Build`, a refusal is `ColumnType`, and the result is `Rows`, no table, `SidecarValues.Plan.Skipped`, `SidecarValues.TableMatch.NoOrigin`.  A null member of the answer where the spec needs one throws `InvalidOperationException` naming the call, as SQL Server's builders do.
  - In `MySqlFamilySession.Builders.cs`: `private static Outcome<DescribedParameter, DescribeFailure> DescribedOf(DescribeRequest request, SqlQueryParameter parameter, MySqlType? declared, IReadOnlyList<ParameterUse> uses, IReadOnlyList<MySqlFamilyColumnDefinition> definitions, char prefix)`: declared wins (`declared`); else the voting uses are those of the same name (`SqlParameterName.Comparison`) without `HasNoContext`, each with the definition at its index; none, or a voting definition `FromDefinition` refuses, is `NoParameterType`; two whole records that differ (first and the first that differs from it) is `UsesDisagree`; else the first, `inferred`.

- [ ] **Step 1: Failing tests** in `MySqlFamilyDescribeTests`, theories over `MySqlFamilyScript.Engines`, each opening a session over `MySqlFamilyScript.Answering(Opened(flavour), Prepared(request, answer))` as `MySqlFamilyPrepareTests` does, and asserting the whole `QueryDescription` or the failure's id, arguments, step, server lines and help:
  - Columns of `accounts` and `integer_values` (measured definitions from Task 1) -> `Rows`, each column's name, type, nullability (`name` not null, `nickname` null), `server`, plan `skipped`, match `no-origin`, no table.
  - `INSERT ... VALUES (@n, @c)` with both declared, empty columns -> `ResultKind.None`, nulls, parameters `declared`.
  - A declared type wins over a server's `LONGLONG` definition.
  - MySQL's definitions `(VAR_STRING 65532)` for `@name` and `(LONGLONG 21, flags 128)` for `@id`, undeclared -> `varchar(16383)` and `bigint`, `inferred`.  The optional filter `(@id IS NULL OR id = @id)` with definitions `VAR_STRING` then `LONGLONG` -> `bigint`.  `LIMIT @n` with flags 160 -> `bigint unsigned`.
  - A reused parameter whose two voting uses are `LONGLONG` and `VAR_STRING` -> `SQLSRC262` with `bigint` and `varchar(16383)`.
  - MariaDB's `NULL` definition, undeclared -> `SQLSRC226` at `describe parameters`; the same for a list with its null test (`(NULL IS NULL OR id IN (@ids))`, one `NULL` definition); a parameter used only as `@p IS NULL` -> `SQLSRC226`.
  - `SELECT id * @factor AS scaled FROM integer_values` with each engine's measured column (`LONGLONG(31)` MySQL, `DOUBLE(17)` MariaDB) and parameter -> `SQLSRC226` at `describe columns` with the spec's help, also when `@factor` is declared; `SELECT COALESCE(@p, id) AS v FROM accounts` -> the same.  The same parameter in a `WHERE` -> described.  `INSERT ... SELECT @p FROM dual` (no columns) -> no refusal.
  - An unread declaration (`decimal(10,2)`) -> `SQLSRC228` with `DeclaredType.NotRead`, and no `prepare` in the capture (a capture without the call would throw a `CaptureMissException` if asked).
  - `prepare` error `1146` -> `SQLSRC225`, server line `Error 1146 (42S02): Table 'app.accounts' doesn't exist`.
  - `Statements` 2 -> `SQLSRC230` with the help.
  - Three uses read by the lexer against two definitions -> `SQLSRC231` naming `MySqlConnector`, `3` and `2`.
  - A column of `DOUBLE` -> `SQLSRC229` with `DOUBLE`.
- [ ] **Step 2: Run, see them fail** (`--filter-class "SqlSource.Tool.Tests.Describing.MySql.MySqlFamilyDescribeTests"`).
- [ ] **Step 3: Implement** the columns, the errors, the builder and `DescribeAsync`; update the class's remarks with the describe's order; remove the stub test and the outline's row.
- [ ] **Step 4: Run every test of `tests/SqlSource.Tool.Tests/Describing/MySql/`, see them pass**, and `CallRecordTests`.
- [ ] **Step 5: Commit** `feat: the family describer describes a plain SELECT`.

### Task 5: Fixture cases, recorded and replayed

**Files:**
- Create: `tests/DatabaseTests/MySqlFamily/Describer/FixtureCasesTests.cs`, `FixtureVersionTests.cs`
- Modify: `tests/DatabaseTests/MySql/MySqlDatabases.cs`, `tests/DatabaseTests/MariaDb/MariaDbDatabases.cs` (add `SessionVersionOf`, `Fixtures` and `Engine`), `tests/DatabaseTests/MySqlFamily/Describer/SessionTests.cs` (one fact), `tests/SqlSource.Tool.Tests/Fixtures/DescriberFixtureTests.cs`
- Create cases under `tests/SqlSource.Tool.Tests/Fixtures/Describers/mysql/` and `mariadb/`, and write both `revision.json`.

**Interfaces:**
- Each fixture gains `internal static DescriberFixture Fixtures => DescriberFixtures.MySql` (or `.MariaDb`), `internal static string Engine => SidecarValues.Engine.MySql` (or `.MariaDb`), and `internal static string SessionVersionOf(string registered)`: MySQL gives the first three dot-separated parts (`9.7.4.1` -> `9.7.4`), MariaDB the text unchanged.
- `FixtureCasesTests(FamilyDatabases server)`, in `[Collection(UsesFamily.Name)]`, as SQL Server's, with `FamilyDatabases.Fixtures.Folder`, `FamilyDatabases.Engine` and `static _ => new MySqlFamilyDescriber(FamilyDatabases.Dialect)`; its class name is `SqlSource.DatabaseTests.MySqlFamily.Describer.FixtureCasesTests`, which `record-fixtures.sh` runs.
- `FixtureVersionTests` as SQL Server's, no server: the version of every case's capture (key `"version"` of the open answer) and expected (`"serverVersion"`) is `FamilyDatabases.SessionVersionOf(FamilyDatabases.Images.VersionOf(FamilyDatabases.Images.Default))`.

Cases (spec, "Fixtures"), each `query.sql` one query with a `-- name:`; the same text in both folders but the two MySQL-only cases:

| Case | `query.sql` |
|----|----|
| `select-columns` | `SELECT a.id, a.name, a.nickname, a.country, a.notes, i.tinyint_value, i.tinyint_unsigned, i.smallint_value, i.smallint_unsigned, i.mediumint_value, i.mediumint_unsigned, i.int_value, i.int_unsigned, i.bigint_value, i.bigint_unsigned FROM accounts AS a INNER JOIN integer_values AS i ON i.id = a.id;` |
| `select-declared-parameters` | `-- param: @id int`, `-- param: @name varchar(100)`; `SELECT id, name FROM accounts WHERE id = @id AND name = @name;` |
| `select-reused-parameter` | `-- param: @name varchar(100)`; `SELECT id FROM accounts WHERE name = @name OR nickname = @name;` |
| `select-list-null-test` | `-- param: @ids int`; `SELECT id, name FROM accounts WHERE (@ids IS NULL OR id IN @ids);` |
| `insert-values` | `-- param: @name varchar(100)`, `-- param: @country char(2)`; `INSERT INTO accounts (name, country) VALUES (@name, @country);` |
| `update-set` | `-- param: @nickname varchar(50)`, `-- param: @id int`; `UPDATE accounts SET nickname = @nickname WHERE id = @id;` |
| `delete-where` | `-- param: @id int`; `DELETE FROM accounts WHERE id = @id;` |
| `select-inferred-parameters` (mysql) | `SELECT id, name FROM accounts WHERE id = @id AND name = @name;` |
| `select-optional-filter` (mysql) | `SELECT id, name FROM accounts WHERE (@id IS NULL OR id = @id);` |

- [ ] **Step 1: Add `SessionVersionOf`, and the live fact** in `SessionTests`: `OpenAsync_Container_GivesTheRegistrysVersionAsTheSessionReadsIt` - `FamilyDatabases.SessionVersionOf(FamilyDatabases.Images.VersionOf(FamilyDatabases.Images.Image))` equals the opened session's `Server.Version`.  Run it on both default images.
- [ ] **Step 2: Write the cases' `query.sql` files and the two test classes**; run `./format.sh` (sqlfluff formats the `.sql` files) before recording.
- [ ] **Step 3: Record**: `zsh -lc 'tools/record-fixtures.sh mysql && tools/record-fixtures.sh mariadb'`; read the diff: each `expected.json` has the types, nullability and sources the spec's table and Task 4 give (`select-inferred-parameters`: `bigint`, `varchar(16383)`, `inferred`).
- [ ] **Step 4: Replay**: add `"mysql"` and `"mariadb"` arms (`new MySqlFamilyDescriber(SqlDialect.MySql)` / `MariaDb`) to `DescriberFixtureTests.DescriberOf`, facts `Cases_OfMySql_AreTheListedCases` and `Cases_OfMariaDb_AreTheListedCases`, and a theory `Replay_FamilyCaptureWithACallRemoved_ThrowsACaptureMiss` over `open` and `prepare` for each engine.  Run `DescriberFixtureTests` and `DescriberRevisionGuardTests`; write each fingerprint the guard prints into `revision.json` with the reason `recorded while dark`, revision 1.
- [ ] **Step 5: Run `FixtureCasesTests` and `FixtureVersionTests` on all four default and floor images** (commands in `tests/DatabaseTests/README.md#running`).  A floor that answers otherwise is a case that gets a declaration or leaves the slice (spec, "Risks").
- [ ] **Step 6: Rewrite the templater's corpus**: `zsh -lc 'SQLSOURCE_UPDATE_TEMPLATER_CORPUS=1 dotnet test --project tests/SqlSource.Tests -- --filter-class "SqlSource.Tests.Parsing.Templating.TemplatingCorpusTests"'`, then run it again without the variable.
- [ ] **Step 7: Commit** `test: record the family describer's first fixture cases`.

### Task 6: The describe against both servers

**Files:**
- Create: `tests/DatabaseTests/MySqlFamily/Describer/DescribeTests.cs`
- Modify: `MySqlDatabases.cs`, `MariaDbDatabases.cs` - `internal static bool TypesUndeclaredParameters` (MySQL true, MariaDB false).

**Interfaces:**
- Consumes: `Sessions.OpenSessionAsync`, the fixture's members.

- [ ] **Step 1: Tests**, each describing through a session of `Sessions` with a `DescribeRequest` built by `SampleSql.RequestOf` of a parsed query or by hand with `FamilyDatabases.Dialect`:
  - `DescribeAsync_EveryTypeOfTheTable_ReadsItsTypeAndNullability`: `SELECT * FROM integer_values` and `SELECT * FROM accounts` -> each column's `MySqlType` name and nullability (`id` not null, every `integer_values` column but `id` nullable).
  - `DescribeAsync_UndeclaredParameter_IsTypedOrRefusedByTheEngine`: `SELECT id FROM accounts WHERE id = @id` -> `bigint` `inferred` when `TypesUndeclaredParameters`, else `SQLSRC226`.
  - `DescribeAsync_ColumnComputedFromAParameter_IsRefused`: `SELECT id * @factor AS scaled FROM integer_values` with `@factor` declared `int` -> `SQLSRC226` at `describe columns`; and `session.PrepareAsync` of the same text gives the column's wire type that the unit tests' script holds for the engine (`FamilyDatabases.ScaledWireType`: 8 on MySQL, 5 on MariaDB).
  - `DescribeAsync_ParameterInAWhere_IsDescribed`: `SELECT id FROM integer_values WHERE id = @factor`, declared `int` -> `Rows`.
  - `DescribeAsync_TwoStatements_IsRefusedAndRunsNothing`: `INSERT INTO victim (id) VALUES (1); SELECT id FROM victim` -> `SQLSRC230`, then `SELECT COUNT(*) FROM victim` is 0.
- [ ] **Step 2: Run on all four default and floor images, then MariaDB 11.4 and 11.8** (`SQLSOURCE_TESTS_MARIADB_IMAGE=mariadb:11.4.14` and `mariadb:11.8.10`), the whole `MariaDb` project on each.
- [ ] **Step 3: Commit** `test: the family describer against both servers`.

### Task 7: Documents and scopes

**Files:** `src/SqlSource.Tool/Describing/MySql/AGENTS.md`, `docs/architecture/tool.md` ("The host" family paragraph, "Describing"), `tests/DatabaseTests/MySql/README.md`, `tests/DatabaseTests/MariaDb/README.md`, `tools/test-scopes.txt`, the epic outline's units row, `verified-findings.md`, `tests/README.md` if it lists the family's test files, the shared notes folder's `1-5b-notes.md`.

- [ ] **Step 1:** `AGENTS.md`: three rules, one bullet each - a declaration is never sent, so `DeclaredType` is all that checks it; the `NOT_NULL` flag's answer is unsafe until 2-7's gates; a change to what the describer asks or answers records both engines' fixtures again and raises no revision while dark.  Keep under 8,192 bytes (`AgentsFileTests`).
- [ ] **Step 2:** `tool.md`: replace "The describer describes nothing yet…" with the describe's steps in one paragraph; in "Describing", the family's null test is `NULL` as SQL Server's, since no plan is read and the server is asked nothing of the list.
- [ ] **Step 3:** Each family README: "The describer's fixtures" section, as SQL Server's, with `tools/record-fixtures.sh mysql` (`mariadb`), `FixtureVersionTests` and `SessionVersionOf`, the dark revision rule, and the new database tests in the fixtures paragraph.
- [ ] **Step 4:** `tools/test-scopes.txt`, in the `mysql,mariadb` block: `src/SqlSource/Generation/Emitting/MySqlParameterBinder.cs`, `src/SqlSource/Generation/Types/Drivers/MySqlConnectorProbe.cs`, `src/SqlSource/Generation/Types/Maps/MySqlTypeMap.cs`, `src/SqlSource/Snapshot/MySqlType.cs`.  Run the scope tests (`tests/SqlSource.Repository.Tests`).
- [ ] **Step 5:** Findings: a short "Measured on 2026-12-05 by 1-5b" paragraph under "Parameter types" with the parameter definitions' character set and flags (above).  Outline: 1-5b's State `done; …` naming `SessionVersionOf`.
- [ ] **Step 6:** `./format.sh`, then `./pre-commit-validation.sh` (foreground, timeout 600000); fix what it reports.
- [ ] **Step 7: Commit** `docs: the family describer's describe, fixtures and scopes`.

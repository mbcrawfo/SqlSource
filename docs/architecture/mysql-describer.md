# The MySQL and MariaDB describer

How `src/SqlSource.Tool/Describing/MySql` opens a session with a server of MySQL or MariaDB through MySqlConnector, prepares a query on it, types the query's parameters from the definitions the server answered and describes its columns.  One describer serves both engines: [`MySqlFamilyDescriber`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilyDescriber.cs) has one instance for the `mysql` dialect and one for `mariadb`, which differ by [the flavour](#the-flavour) alone.  The contract every [describer](README.md#describer) implements, the exchange its calls go through and how a [capture](README.md#capture) is recorded and replayed are the [PostgreSQL describer's page](postgres-describer.md#the-describer-contract), and this page does not repeat them.  The terms are the [glossary's](README.md#glossary).

The describer gives a query's parameters, each declared or typed from the server's answer, and the columns of a statement with rows, each with its name, its type and the nullability the server gives it.  It asks the server one call for each query, a prepare, and answers from what the server answered alone: it reads no catalog, gives no column an origin, walks no plan and matches no table.  Its `DecisionEvents` are `MySqlFamilyEvents.Decisions` ([events](#events-and-the-drivers-log)).  `ToolHost.CreateDescribers` registers it twice, for `mysql` and for `mariadb`, whatever the switch of unreleased engines says ([the host](tool.md#the-host)).

## The files

| File | Holds |
|----|----|
| [`MySqlFamilyDescriber.cs`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilyDescriber.cs) | The `IQueryDescriber` of one dialect of the family.  Its `SecretsOf` is `MySqlFamilyConnection.SecretsOf`, which ignores the environment it is passed, its `RewriteOf` is `MySqlFamilyConnection.RewriteOf`, and its `OpenAsync` is `MySqlFamilySession.OpenAsync` with its flavour |
| [`MySqlFlavour.cs`](../../src/SqlSource.Tool/Describing/MySql/MySqlFlavour.cs) | What differs between the two engines, as data with one instance for each |
| [`MySqlFamilySession.cs`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilySession.cs) | The session, on the base of every engine's sessions, `DescriberSession`: the `SessionOpening` of `open` with its refusals, and `DescribeAsync`, with what is checked in which order |
| [`MySqlFamilySession.Builders.cs`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilySession.Builders.cs) | What is made of the answer without the session's state: each parameter with its type, declared or voted for |
| [`MySqlFamilySession.Calls.cs`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilySession.Calls.cs) | `prepare`, asked through the exchange by `DescriberSession.AskAsync`, timed by the run's clock and written to the log |
| [`MySqlFamilyConnection.cs`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilyConnection.cs) | The connection's value, the session's own `MySqlDataSource`, its one `MySqlConnection` and every `MySqlCommand` made on it: the prepare of a user's text, the describer's own commands, `MySqlFamilyOwnCommand`, and the reset |
| [`MySqlFamilyLive.cs`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilyLive.cs) | The `live` function of each call, the texts of `open`, and `AnswerAsync`, which makes an answer of what MySqlConnector threw |
| [`PreparedMetadata.cs`](../../src/SqlSource.Tool/Describing/MySql/PreparedMetadata.cs) | The one reflection on MySqlConnector: the definitions a prepare answered, and the emptying of the driver's map of prepared texts |
| [`MySqlFamilyCallNames.cs`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilyCallNames.cs), [`MySqlFamilyCalls.cs`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilyCalls.cs) | The names of the calls, and their request and answer records |
| [`MySqlFamilyErrors.cs`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilyErrors.cs), [`ConnectionErrors.cs`](../../src/SqlSource.Tool/Describing/MySql/ConnectionErrors.cs) | A failure of each cause, with its help, and what an answer keeps of a `MySqlException` |
| [`MySqlServerErrorRow.cs`](../../src/SqlSource.Tool/Describing/MySql/MySqlServerErrorRow.cs) | A row of the flavour's `ServerErrors`: a number of one engine alone, its text and its help |
| [`MySqlConnectorRunLogger.cs`](../../src/SqlSource.Tool/Describing/MySql/MySqlConnectorRunLogger.cs) | MySqlConnector's own log, forwarded as `driver` events through an allowlist |
| [`MySqlFamilyEvents.cs`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilyEvents.cs) | The event of `prepare`, and `Decisions`, the names of the decision events |

The folders [`Columns/`](../../src/SqlSource.Tool/Describing/MySql/Columns/), [`Statements/`](../../src/SqlSource.Tool/Describing/MySql/Statements/) and [`Types/`](../../src/SqlSource.Tool/Describing/MySql/Types/) hold what is made of a column, of a query's text and of a type, as the other describers' folders of the same names do.  None of their files asks the server anything.

| File | Holds |
|----|----|
| [`MySqlFamilyColumns.cs`](../../src/SqlSource.Tool/Describing/MySql/Columns/MySqlFamilyColumns.cs) | The sidecar's columns from the definitions of a prepare, and `RefusedColumn`, the first column whose type is not read |
| [`DeclaredType.cs`](../../src/SqlSource.Tool/Describing/MySql/Statements/DeclaredType.cs) | Reads the type of a `-- param:` marker against the describer's own grammar |
| [`ParameterUses.cs`](../../src/SqlSource.Tool/Describing/MySql/Statements/ParameterUses.cs) | Each use of a parameter in the text, from the lexer's lexemes: whether the server types it with a filler, and whether it is in a select list |
| [`MySqlFamilyTypes.cs`](../../src/SqlSource.Tool/Describing/MySql/Types/MySqlFamilyTypes.cs) | The sidecar's `MySqlType` of a column's or a parameter's definition, the protocol's name of a wire type, and the record of a data type |

## The flavour

[`MySqlFlavour`](../../src/SqlSource.Tool/Describing/MySql/MySqlFlavour.cs) is a record of what differs between the two engines, with two instances: `MySqlFlavour.MySql` and `MySqlFlavour.MariaDb`.  Its members are the `Dialect` of the engine's queries; the `EngineName`, `MySQL` or `MariaDB`, as a message gives it; the `Floor`, the oldest server the describer supports, `8.4` for MySQL and `10.11` for MariaDB; and the `VersionMark`, the text that names the engine in a server's version, `MariaDB` for MariaDB and null for MySQL, whose version holds none; and `ServerErrors`, the rows of the error numbers that the engine alone gives ([errors](#errors)).  `MySqlFlavour.Of` gives the flavour of a dialect and throws for a dialect outside the family, and `MySqlFlavour.OfServer` gives the flavour of a server's version ([opening a session](#opening-a-session)).

The describer holds the flavour of its dialect and hands it to `MySqlFamilySession.OpenAsync`, which uses it for the refusals of `open` and their messages.  Nothing else of the describer compares a dialect or an engine's name: a describe asks the same call on both engines and reads the answer by the same rules, so what differs in a description, such as MariaDB's `NULL` for every undeclared parameter, comes from what the server answered.  A difference that the describer must know is a new member of the flavour, whose value each engine's fixtures show.

## The connection

[`MySqlFamilyConnection`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilyConnection.cs) holds the connection's value, and is the one place that makes a `MySqlConnection` and a `MySqlCommand`.  It makes nothing until a `live` function asks for the connection, so a replayed session, whose `live` functions never run, touches no driver.  `ToString` leaves the value out, and `.editorconfig` turns `CA2100` off for this file alone, since every text it is given is a caller's constant.

`MySqlFamilyConnection.Read` reads the value with `MySqlConnectionStringBuilder` and sets `IgnorePrepare` to false, under which the driver's prepare would do nothing and the describer's prepare and its own commands rest on it.  Setting it writes `Ignore Prepare=False` into the builder's text even where it is the default.  A value the builder cannot read, whatever it throws but an `OutOfMemoryException`, is none.  So:

- `SecretsOf` gives the value's `Password` and `Certificate Password` that are not empty, or none for a value it cannot read.  It reads no environment and no file, since MySqlConnector reads no password from either.
- `RewriteOf` gives the builder's text, with `Ignore Prepare=False`, which is the only text the driver is handed and so the only one an error of the driver's can quote.
- `NoBackslashEscapes` gives the value's option of that name, false for a value it cannot read ([opening a session](#opening-a-session)).

The session has one connection, opened by the first call that needs it from a `MySqlDataSource` of the session's own, built from the builder's text, which `DisposeAsync` disposes after the connection.  The data source takes the session's [driver log](#events-and-the-drivers-log) when the run's log writes, and none otherwise, so a run with `--log` connects as one without.  A value the builder cannot read is then an `UnusableException` with `ConnectionErrors.UnreadableConnectionString`, the answer of that call.  A connection that is no longer open, which the server or the driver ended, is never opened again: every later call is refused with `ConnectionTexts.LostConnection`.

A command of the describer's own is a `MySqlFamilyOwnCommand`, made by `OwnCommandAsync` of a constant text and its values, which shows only `ExecuteReaderAsync`.  One that carries a value is prepared before it is handed out, so that the value travels in the binary protocol and is never written into a text, and executing one that holds a value and is not prepared throws before anything is sent.  Disposing a prepared one resets the session.

`ResetAsync` resets the session after every prepare, whatever its outcome, and when a prepared command of the describer's own is disposed, since MySqlConnector has no public call that closes one statement:

1. `ResetConnectionAsync` sends `COM_RESET_CONNECTION`, which closes every statement of the session, clears its user variables and puts back the global `sql_mode` and every other session variable.  It keeps `DATABASE()` and does not run `init_connect` again.
2. `PreparedMetadata.ClearPreparedStatements` empties the driver's map of the texts it prepared, which the reset leaves.  Left, a text prepared again would send nothing, answer the first prepare's definitions, and fail with `1243` if executed ([reflection into MySqlConnector](#reflection-into-mysqlconnector)).
3. `SET NAMES utf8mb4`: on MySQL the reset puts the character set back to the server's global one, which may be `latin1`, and MySqlConnector, which chose utf8mb4 at connect, does not follow it.
4. `SET SESSION lock_wait_timeout = 30` again, the bound of a statement that waits on a metadata lock, which nothing of MySqlConnector bounds, neither a command's timeout nor a cancelled token.  With it such a wait ends in error `1205` and the session stays usable.

## Opening a session

`MySqlFamilySession.OpenAsync` asks `open` by `DescriberSession.OpenAsync`, through the exchange of the `OpenRequest` and untimed.  Its `live` function, `MySqlFamilyLive.OpenAsync`, runs three of the describer's own commands, none of which carries a value, so none is prepared:

1. `SET SESSION lock_wait_timeout = 30`.
2. `SELECT VERSION(), @@SESSION.sql_mode, @@GLOBAL.sql_mode, @@SESSION.collation_connection, DATABASE()`, read as the session was set up at connect, since the refusal of `NoBackslashEscapes` below needs the mode that `init_connect` left.  `VERSION()` and not the handshake's version, which starts with `5.5.5-` on MariaDB before 11.0.
3. After a [reset](#the-connection), which puts the session on the global `sql_mode` that every prepare then runs under, `SELECT @@SESSION.collation_connection`, the collation every prepare runs under, which replaces the one read before.

The answer also holds the version of MySqlConnector and the value's `NoBackslashEscapes`, which is no secret and is recorded so that a replay refuses what the run refused.  The `ServerInfo` holds `VERSION()` as its `Version`, which the sidecar's `serverVersion` records, `MySqlConnector` as its driver, the driver's informational version without the commit after `+`, and the three settings, `sql_mode`, `GLOBAL.sql_mode` and `collation_connection`, which the run's `database.open` records.  The session keeps `DATABASE()` apart.

What `open` answers is refused in this order, and a server that passes every check opens:

1. An error of the call is `SQLSRC224` ([errors](#errors)).
2. A server of the family's other engine is `SQLSRC300`, and nothing of a query is sent.  `MySqlFlavour.OfServer` recognises MariaDB by `MariaDB` in its version, in any case, and takes every other server for MySQL, so a fork or a proxy with another version is MySQL.  MariaDB's version holds the mark both as `VERSION()` gives it and in the handshake.  The check comes before the floor, since MariaDB 10.11 is above MySQL's 8.4 and a floor checked first would let a MariaDB server describe a `mysql` file.
3. A value that sets `NoBackslashEscapes` on a server whose session or global `sql_mode` lacks `NO_BACKSLASH_ESCAPES`, the modes compared whole and exactly within their comma-separated lists, is `SQLSRC301`.  MySqlConnector's escaping of an unprepared value follows the option alone, for the connection's whole life, and never the session's mode, at open, after `SET SESSION` or after a reset.  With the option it writes a backslash raw, so on a session without the mode a string value ends its own literal.  Both modes are read because a connection of generated code can have either: a new one has the session's, which `init_connect` may have changed, and one a pool hands out again has been reset to the global mode.  Without the option no value can end its string, whatever the mode, and the option with both modes is consistent, so neither is refused.  The describer's own commands do not rest on this, since those that carry a value are prepared: it stops a sidecar from being described through a value that makes generated code injectable.
4. A server below its engine's floor is `SQLSRC235`, checked by `DescriberSession` with the flavour's `ServerFloor.Excludes`.  A version that starts with no digit is not refused, since the tool cannot tell what it is.

When `open` fails or the server is refused, `DescriberSession` disposes the connection at once.

## The calls and their records

The names of the calls are the constants of [`MySqlFamilyCallNames`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilyCallNames.cs), which every capture records, and their records are in [`MySqlFamilyCalls.cs`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilyCalls.cs), under the rules of [requests and answers](postgres-describer.md#requests-and-answers): a member is added, nullable, and none is renamed, which `CallRecordTests` holds.

| Call | Request | Answer | Asked |
|----|----|----|----|
| `open` | Nothing, written `{}` | `version`, `driverVersion`, `settings`, each a name and a value, `database` and `noBackslashEscapes`; or `error` | Once, to open the session |
| `prepare` | `sql`, the query's SQL as written; `parameters`, the names of the list's parameters without their prefix, in the list's order | `statements`, the number of statements the driver split the text into, and for one statement `columns` and `parameters`, the definition of each column and each parameter in order; or `error` | Once for each describe whose declared types are read |

`MySqlFamilyConnection.PrepareAsync` makes a command of the text with `CommandType.Text` and one parameter of no value for each name, so that the command states what the describer means: the driver makes every `@name` a `?` whether the command holds it or not.  It prepares the command on the server, copies what the server answered and returns that, never the command.  Of a text the driver split into more than one statement the answer holds the count alone, with no columns and no parameters; a statement without rows has no columns.

A definition, `MySqlFamilyColumnDefinition`, is one column definition packet of the protocol, as a prepare answers it for a column or a parameter, with every field the describer reads, named for the protocol's fields:

| Member | The protocol's field |
|----|----|
| `schema` | The database of the column's table; empty where the server gave none |
| `table` | The table as the query names it, an alias included |
| `orgTable` | The table's own name, or on MariaDB a derived table's alias |
| `name` | The column as the query names it |
| `orgName` | The column's own name |
| `characterSet` | The number of the column's collation, `63` for binary |
| `columnLength` | The column's length in bytes, as the server reports it |
| `type` | The protocol's type: `3` for `LONG`, `253` for `VAR_STRING` |
| `flags` | The protocol's flags: `1` not null, `32` unsigned, `128` binary |
| `decimals` | The digits after the point, or of a time's fraction |

An `error` is a `MySqlFamilyServerError`: the error's number, `0` for an error of the describer's own, its SQLSTATE or null where it has none, and a message that [errors](#errors) chooses.  A statement's id is the server's and is not recorded.

`MySqlFamilyEvents.Prepare` writes the event of `prepare`, which the session's log names `mysql.prepare` or `mariadb.prepare`: `query`, the `sql` and the `names` it sent, then `statements`, `columns` and `parameters`, each definition a map of every member, or `error`, and `durationMs`.  `open` has no event of its own: the run's `database.open` records the server.

## One describe, step by step

`MySqlFamilySession.DescribeAsync` runs these steps in order, and the first failure ends the describe:

```mermaid
flowchart TD
    declared["Each declared type read, nothing sent"] -->|"one not read"| sqlsrc228["SQLSRC228"]
    declared --> prepare
    prepare -->|"error"| sqlsrc225["SQLSRC225"]
    prepare -->|"more than one statement"| sqlsrc230["SQLSRC230"]
    prepare --> uses["The uses read and counted"]
    uses -->|"another count than the definitions"| sqlsrc231["SQLSRC231"]
    uses -->|"columns, and a use in a select list"| listed["SQLSRC226"]
    uses --> typed["Each parameter typed"]
    typed -->|"no vote, or two that differ"| votes["SQLSRC226 or SQLSRC262"]
    typed -->|"no columns"| none["A statement without rows"]
    typed -->|"columns"| columns["The columns built"]
    columns -->|"a type not read"| sqlsrc229["SQLSRC229"]
```

1. **The declarations read.**  A parameter is declared when its `-- param:` marker gives a type.  `DeclaredType.Read` reads each, in the list's order, before anything is sent, and the first it does not read is `SQLSRC228`.  A declaration is never sent to the server, so nothing else checks it ([parameters](#parameters)).
2. **`prepare`**, of the query's SQL as written and the names of its parameters.  Its `error` is `SQLSRC225`.
3. **One statement.**  More than one is `SQLSRC230`: the driver split the text and prepared each piece, which ran nothing.  An answer with no error that lacks the count, the columns or the parameters is an `InvalidOperationException`, a bug of the describer.
4. **The uses counted.**  `ParameterUses.Read` reads each use of a parameter from the lexer's lexemes, by `SqlDialectRules.For` of the file's `DialectChoice`.  The server answers one parameter definition for each `?` the driver sent, in order, so a count of uses other than the count of definitions is `SQLSRC231`: a `-- variable:` marker or a versioned comment can make the two read the text differently.  When they agree, the definition at an index is the one of the use at that index.
5. **No parameter in a select list.**  In a statement with columns, a use in a select list is `SQLSRC226`, whatever its declaration, since the server types its column from the marker and not from the value sent.  It comes before the types, so that a user is not told to declare a parameter and then refused for its column.
6. **The parameters typed.**  Each parameter of the list, in its order, has its declared type, with the `typeSource` `declared`, or the type its uses vote for, `inferred` ([parameters](#parameters)).
7. **The result.**  A statement without columns is `SidecarResultKind.None`, with the parameters and null for everything else.  Otherwise `MySqlFamilyColumns.Build` makes the columns ([columns](#columns)), and the description is `SidecarResultKind.Rows`, with the parameters, the columns, no table, the `plan` `skipped` and the `tableMatch` `no-origin`.

## Reflection into MySqlConnector

MySqlConnector keeps what a server answered to a prepare in internal types, and gives it through no public member.  [`PreparedMetadata`](../../src/SqlSource.Tool/Describing/MySql/PreparedMetadata.cs) reads it by reflection, and is the one file of the describer that reflects on the driver.  The route is:

- `MySqlConnection.Session`, an internal `ServerSession`;
- its `TryGetPreparedStatement(string)`, the prepared statements of a text, keyed by the command's text exactly as it was prepared;
- their `Statements`, a list of one `PreparedStatement` for each statement the driver split the text into;
- each one's `Columns` and `Parameters`, arrays of `ColumnDefinitionPayload` or null for none;
- each payload's `SchemaName`, `Table`, `PhysicalTable`, `Name`, `PhysicalName`, `ColumnLength`, a `uint`, and `Decimals`, a `byte`, and its `CharacterSet`, `ColumnType` and `ColumnFlags`, enums read as the numbers the protocol sent.

`PreparedMetadata.Read` copies every definition whole, since the driver reads a definition's names lazily from a buffer it owns and frees at a reset.  `PreparedMetadata.ClearPreparedStatements` calls the private `ServerSession.ClearPreparedStatements()`, which the pool's own reset calls and `ResetConnectionAsync` does not.  The members are found once for the process, on their first use, and a failure to find them is kept and thrown again.

`PreparedMetadata.WrittenFor` is the version of MySqlConnector whose members were read, a constant and not the loaded assembly's version.  [`PreparedMetadataTests`](../../tests/SqlSource.Tool.Tests/Describing/MySql/PreparedMetadataTests.cs) fails when the package moves until a person has read the members again, run the describer's tests of both database projects and moved the constant, since a member that kept its name and changed its meaning would not fail a lookup.  The same tests resolve every member against the pinned package with no server, and hold the message of a failure.  What the reflection reads from a real server is held by `PrepareTests` of `tests/DatabaseTests/MySqlFamily/Describer/` ([fixtures](#fixtures)).

A member that is not found, a null session and no prepared statement after a prepare that did not throw are a bug, never a query without columns.  Each is an `InvalidOperationException` whose message says what is wrong, the route, the loaded driver's version and `WrittenFor`, which the run reports as `SQLSRC200`.

## Types

[`MySqlFamilyTypes`](../../src/SqlSource.Tool/Describing/MySql/Types/MySqlFamilyTypes.cs) is the one mapping of the describer, from a definition of a column or a parameter to the sidecar's `MySqlType`.  It reads the protocol's type, the character set, the length in bytes and the flags:

| Wire type | Read as | When |
|----|----|----|
| `TINY` (1), `SHORT` (2), `INT24` (9), `LONG` (3), `LONGLONG` (8) | `tinyint`, `smallint`, `mediumint`, `int`, `bigint`, each `unsigned` when flag `32` is set | At any length |
| `STRING` (254) | `char(n)` | A character set other than `63`, and neither flag `256`, `ENUM`, nor `2048`, `SET` |
| `VAR_STRING` (253), `VARCHAR` (15) | `varchar(n)` | A character set other than `63` |
| `BLOB` (252) | `text` | A character set other than `63`, and a length of 262140 |

`n` is the length divided by four, since every connection asks for utf8mb4, and a length that four does not divide is not read.  Every other definition is not read, and `MySqlFamilyTypes.WireName` gives the protocol's name of its type, `DOUBLE`, or the number of one it has no name for.  `MySqlFamilyTypes.Of` makes the record as the catalog would spell the type: `Name` is the data type, then ` unsigned`, or `(n)` for a `char` or a `varchar`.  The C# type of each is the generator's [`MySqlTypeMap`](../../src/SqlSource/Generation/Types/Maps/MySqlTypeMap.cs).

## Parameters

A declared parameter's type is what [`DeclaredType`](../../src/SqlSource.Tool/Describing/MySql/Statements/DeclaredType.cs) reads of its marker, the describer's own grammar, in any case and with any white space between words and around the parentheses: `tinyint`, `smallint`, `mediumint`, `int` or `integer`, written `int`, and `bigint`, each with an optional `unsigned`; `char(n)` with `n` from 1 to 255; `varchar(n)` with `n` from 1 to 16383; and `text`.  `n` is ASCII digits only.  Nothing else is read: no `signed`, no display width and no bare `char`.  A declaration is never sent to the server, so this grammar is all that checks it, and a form it reads reaches the sidecar as the record `MySqlFamilyTypes.Of` makes of it.

An undeclared parameter's type is voted for by the definitions at its uses, which the server types from each use's context.  [`ParameterUses`](../../src/SqlSource.Tool/Describing/MySql/Statements/ParameterUses.cs) reads two things of each use from tokens of the lexer's lexemes, where comments and hints are skipped and a quoted lexeme is one opaque token:

- **`HasNoContext`**: the server types the use with a filler that says nothing of the parameter, so the use does not vote.  That is a null test, `IS [NOT] NULL`, `IS [NOT] UNKNOWN` or `ISNULL()` of the use; a comparison of the use with the word `NULL` on either side, by `=`, `<=>`, `<>`, `!=`, `<`, `>`, `<=` or `>=`; a whole item of a select list, after `SELECT` and its modifiers or a comma, and before a comma, a `)`, a `;`, the end, or a word or quoted name that is not an operator; or a whole item of a row of a table value constructor.  Each is looked for through parentheses around the use alone.  `IS [NOT] TRUE` and `IS [NOT] FALSE` vote, since the server types their use as a number.  A whole item of the outermost select of an `INSERT`, or of a row of its outermost constructor, which the server types by its target column, is held as one with no context too, since a reader of tokens does not tell it from a derived table's.
- **`InSelectList`**: the innermost `SELECT` around the use is still in its select list, or the innermost query around it is a table value constructor, `VALUES ROW(...)` on MySQL and `VALUES (...)` on MariaDB, whose rows are its select list.  `VALUES` opens a list where it starts a query: as the first token, after `(`, after a common table expression's `AS (...)`, or after `UNION`, `INTERSECT` or `EXCEPT` with an optional `ALL` or `DISTINCT`; the `VALUES` of an `INSERT` or a `REPLACE` opens nothing.  A list ends at a clause at its depth, `FROM`, `INTO`, `WHERE`, `GROUP`, `HAVING`, `ORDER`, `LIMIT`, `FOR` or `LOCK` but not after a `.`, where MySQL reads a reserved word as a name, or `WINDOW` when the word after its name is `AS`, since MariaDB takes `window` as an alias.  So the marker of `SELECT 1 LIMIT ?` is typed from its context, a `bigint unsigned`.  A reader of tokens cannot tell the select list of a subquery of a `WHERE` from a derived table's, so it refuses a use in the former too.

`MySqlFamilySession.DescribedOf` gives each undeclared parameter the type of the definitions at its uses that vote, its name compared as `SqlParameterName.Comparison` compares it.  No use that votes, or a voting definition that `MySqlFamilyTypes` does not read, as MariaDB's `NULL` for every parameter, is `SQLSRC226`.  Two votes whose records differ in any member, a length or a sign included, are `SQLSRC262`, naming the first type and the first that differs from it: choosing between them would be a guess.

## Columns

[`MySqlFamilyColumns.Build`](../../src/SqlSource.Tool/Describing/MySql/Columns/MySqlFamilyColumns.cs) makes a column of each definition, in order: its ordinal, its `name` as the query names it, its type by [types](#types), and its nullability, nullable unless the definition has the `NOT_NULL` flag, `1`, with the `nullableSource` `server`.  It gives no origin, no identity and no computed, which the server's answer alone cannot give.  The first column whose type `MySqlFamilyTypes` does not read is a `RefusedColumn`, with its name and its wire type's name, and the describe's `SQLSRC229`.

The nullability is the server's alone, and nothing corrects it.  The flag is wrong for a computed column of a view, a derived table or a CTE read through an outer join, and under `ROLLUP` on MariaDB, where the server says not null of a column that holds `NULL`.

## Errors

[`MySqlFamilyErrors`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilyErrors.cs) makes each `DescribeFailure` of the describer, with one id for each cause a user mends differently.  What each id means to a user, with its help, is in [diagnostics](../../site/diagnostics.md), but `SQLSRC300` and `SQLSRC301`, which only this describer reports and which `DarkEngines` of `tests/SqlSource.Repository` lists, so the manual does not list them.  This section is how the code chooses an id.  `SQLSRC224`, `SQLSRC235` and `SQLSRC228` are built by [`DescribeFailures`](../../src/SqlSource.Tool/Describing/Describers/DescribeFailures.cs), which every engine shares.

[`MySqlFamilyLive.AnswerAsync`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilyLive.cs) runs every call, and makes the call's `error` of what the server or MySqlConnector can cause: a `MySqlException`, through `ConnectionErrors.AtOpen` for `open` and `ConnectionErrors.Of` for `prepare`; the describer's own `UnusableException`, through `ConnectionErrors.Own`, with the number 0; and an `IOException`, MySqlConnector's `MySqlEndOfStreamException` for a session the server ended, or a `SocketException`, which MySqlConnector passes on when the socket's read is aborted, as on Windows against a session MariaDB 10.11 killed, as `ConnectionTexts.LostConnection`.  Any of them thrown once the token is cancelled is the cancellation, and leaves as an `OperationCanceledException`.  Anything else is a bug and `SQLSRC200`.

Every decision is the error's number, never its message.  Both engines give each shared number one SQLSTATE on every pinned image, so the SQLSTATE says nothing the number does not; it stays on the `server:` line.  An error of `open` keeps its number and SQLSTATE and gets a fixed text of the describer's own, chosen by the number and never by the text, since MySqlConnector's and the server's texts name the user, the client's address, the database or a keyword of the value, and they would reach the output, the log and a capture.  An error of `prepare` keeps the server's message but for the errors whose message names the account and its host or says nothing of the query.  Every number whose message, on a pinned image of either engine, names an account, a user or a host has a fixed text: a user and a host as `'%s'@'%s'`, `` `%s`@`%s` `` or `for user '%s' on host '%s'`, one of them alone, or an account written through one argument, as `failed for %s`; and it has one whether or not a describe was seen to meet it, since a server that sent it at a prepare would otherwise put the account into every capture.  A number both engines give the same `ER_` name is a shared row of `ConnectionErrors`; a number of one engine alone is a row of its flavour's `ServerErrors`, since the engines gave numbers past those to different errors, and on the other engine the same number is the server's message.  After `open` the server is the describer's engine, `SQLSRC300` having refused any other, so the session's flavour is the server's.  The texts that every describer gives, `SessionRefused`, `NoAnswerInTime` and `LostConnection`, and `CertificateRefused`, which SQL Server's describer gives too, are written once in [`ConnectionTexts`](../../src/SqlSource.Tool/Describing/Describers/ConnectionTexts.cs); the others are [`ConnectionErrors`](../../src/SqlSource.Tool/Describing/MySql/ConnectionErrors.cs)':

| Where | The text |
|----|----|
| `open`, `1045` | `LoginRefused` |
| `open`, `1049` | `UnknownDatabase` |
| `open`, `1044`, a database the account may not use | `DatabaseRefused` |
| `open`, `1042` with an `AuthenticationException` in its chain (`ExceptionChain.Find`): a certificate the `SslMode` refuses | `ConnectionTexts.CertificateRefused` |
| `open`, `1042` with none: a refused port, an unknown host, or a server that offers no TLS to a mode that requires it, as MariaDB 10.11's image | `UnreachablePrefix`, alone |
| `open`, any other number | `ConnectionTexts.SessionRefused` |
| Any call, a value the builder cannot read | `UnreadableConnectionString` |
| Any call, an `IOException` or a `SocketException` | `ConnectionTexts.LostConnection` |
| `prepare`, on a connection no longer open, whatever the number | `ConnectionTexts.LostConnection` |
| `prepare`, `1205`, the bound of a lock wait | `ConnectionTexts.NoAnswerInTime` |
| `prepare`, `1142`, `1143`, `1044` or `1370`, a privilege the account lacks on a table, a column, a database or a routine | `TableDenied`, `ColumnDenied`, `DatabaseDenied` or `RoutineDenied` |
| `prepare`, `1045`, an object refused to the account, such as a `SQL SECURITY DEFINER` view whose definer no longer exists, read by an account without `SET USER` | `ObjectRefused` |
| `prepare`, `1449`, such a view read by an account with `SET USER`, on MySQL and MariaDB to 11.8 | `DefinerMissing` |
| `prepare`, `1080`, `1129`, `1130`, `1141`, `1147`, `1152`, `1184`, `1203`, `1211`, `1226`, `1396`, `1403`, `1448`, `1698` or `1873`, the other shared numbers whose message names an account, a user or a host | `AccountNamed` |
| `prepare`, a number of the flavour's `ServerErrors` | The row's text |
| `prepare`, any other error | The server's message |

The rows of `ServerErrors`:

| Engine | Number | Text | Help |
|----|----|----|----|
| MySQL | `3024`, `max_execution_time` stopped a statement | `ConnectionTexts.NoAnswerInTime` | Names `max_execution_time` |
| MySQL | `3118`, `3162`, `3163`, `3211`, `3212`, `3232`, `3523`, `3524`, `3530`, `3531`, `3628`, `3638`, `3639`, `3878`, `3879`, `3880`, `3894`, `3895`, `3897`, `3914`, `3925`, `3926`, `3928`, `3946`, `3955`, `4005`, `4006`, `4027`, `4060`, `4064`, `4102`, `6126`, `6127` | `AccountNamed` | None |
| MariaDB | `1969`, `max_statement_time` stopped a statement | `ConnectionTexts.NoAnswerInTime` | Names `max_statement_time` |
| MariaDB | `1446`, a view's definer that does not exist on 12.3, a malformed one before | `DefinerRefused` | None |
| MariaDB | `1275`, `1700`, `1959`, `1961`, `1962`, `1973`, `1974`, `4227` | `AccountNamed` | None |

A statement time limit stops a statement that executes and not a prepare, so of the describer's calls it can stop only its own commands; the measurements found it too uneven to hold against a server, so the unit tests hold these rows alone.

The server checks privileges at prepare, and their messages read "denied to user 'u'@'host'".  The fixed text replaces the message and is not cut out of it, since the message's words differ by engine and by the server's language; the number still says which kind of object.  A failure's `server:` line is `Error <number> (<SQLSTATE>): <message>`, without the parentheses for an error with no SQLSTATE, or the text alone for an error of the describer's own.

| Where | Id | Step |
|----|----|----|
| An error of `open` | `SQLSRC224`, whatever its number | None |
| A server of the other engine | `SQLSRC300`, with no server line | None |
| `NoBackslashEscapes` on a server whose session or global mode lacks `NO_BACKSLASH_ESCAPES` | `SQLSRC301`, with no server line | None |
| A server below the floor | `SQLSRC235`, with no server line | None |
| A declared type that `DeclaredType` does not read | `SQLSRC228`, `it is not a type the describer reads`, with no server line | `resolve type` |
| The `error` of `prepare` | `SQLSRC225`, with the text, and the help of its number (`MySqlFamilyErrors.HelpOf`) | `describe columns` |
| More than one statement | `SQLSRC230`, with no server line | `describe columns` |
| A count of uses other than the count of definitions | `SQLSRC231`, with no server line | `check parameters` |
| A use in a select list of a statement with columns | `SQLSRC226`, with no server line | `describe columns` |
| An undeclared parameter with no use that votes, or a voting definition not read | `SQLSRC226`, with no server line | `describe parameters` |
| Two votes that differ | `SQLSRC262`, with no server line | `describe parameters` |
| A column whose type is not read | `SQLSRC229`, with its wire type, and no server line | `describe columns` |

`MySqlFamilyErrors.HelpOf` gives the help of an error of `prepare` by its number: `1052` says to name the column with its table or its alias; `1146` that a table is looked up in the connection's database, so a table of another is named `db.table`; `1142`, `1143`, `1370` and `1044` to grant the account what the query reads or describe with one that has it; `1205` that another session holds a lock, as an `ALTER TABLE` does; then the help of the flavour's row.  An error whose text is `LostConnection` has none, whatever its number, since a lost connection is mended by connecting again.  The other describers give `SQLSRC225` no help; these causes are mended in a way the message does not say.

The help of `SQLSRC301` never says to add `NoBackslashEscapes`, on any path: a value with it, used by generated code on a session without the mode, lets every string parameter end its literal.

## Events and the driver's log

The describer writes the event of each call after `open`, `prepare` ([`MySqlFamilyEvents`](../../src/SqlSource.Tool/Describing/MySql/MySqlFamilyEvents.cs)); MySqlConnector's own messages, as `driver`; and the run writes `database.open` and `diagnostic`.  The describer's log puts the engine's name before each, `mysql.prepare` or `mariadb.driver`.

`MySqlFamilyEvents.Decisions` holds the names of the describer's decision events, each from the constant its writer uses, and `MySqlFamilyDescriber.DecisionEvents` is that list, so that `replay` prints those events without `--verbose` and no other.  It is empty, since no decision is written yet: a failure is printed as its diagnostic already.  `driver` is never one, and no driver runs under a replay.  `MySqlFamilyDecisionsTests` replays every recorded case of both engines and holds that only names of the list are printed, and that each is printed by a case of each engine whose flavour can write it.

[`MySqlConnectorRunLogger`](../../src/SqlSource.Tool/Describing/MySql/MySqlConnectorRunLogger.cs) is an `ILoggerFactory` shaped as `NpgsqlRunLogger`: `For` gives none when the log keeps nothing, and each message it forwards is a `driver` event with its `category`, `level`, `eventId`, `message` and `exception`, the exception as its type's name alone.  It forwards an allowlist of event ids, read from MySqlConnector 3.0.0's message templates, whose messages hold numbers, a version, booleans or a fixed text:

| Category | Forwarded |
|----|----|
| `MySqlConnector.MySqlDataSource` | `1002`, `1003`: a data source made, with its id and its pool's |
| `MySqlConnector.ConnectionPool` | `3013` clearing, `3014` disposing, `3017` a session to clean up, `3018` a new session |
| `MySqlConnector.MySqlConnection` | `2002` resetting, `2018` reset, `2005` closing the socket, `2104` connected, with the server's version, the connection's id and its capabilities |

Never forwarded: `3001`, the connection string with the user, the host, the port and the database; `2122` and `2126`, the address and the host; `2006`, the server's error, which names the account and the client's address; `2204` and `2205`, the SQL text; every other id, so `MySqlConnector.MySqlCommand` whole; and every message at `Trace`.  A category with no listed id is never enabled, a scope keeps nothing, and an unlisted id is dropped before its message is formatted.  `DriverLogTests` of the database tests raises every message a session meets at every level and fails on a category or id that neither the list nor its own list of ids read and dropped holds, and a test of the tool's fails on any MySqlConnector but the version the list was read from.

The factory goes in through `MySqlDataSourceBuilder.UseLoggerFactory`, since `MySqlConnectorLoggingConfiguration` is internal in 3.0.0, and the session's connection is opened from a data source of its own ([the connection](#the-connection)).  `MySqlConnectorLogManager.Provider` is not used: it is the process's, set once before the driver's first use, so two describes in parallel, as the tool's tests run them, would write each other's events into their logs, and generated code run in the process would log through it too.  A data source's factory is its session's alone.  The cost is that the session's connection leaves the process-wide pool for the data source's, which ends with the session.

## What reaches the server

Nothing a `.sql` file holds can make the describer run a statement.  The describer's [`AGENTS.md`](../../src/SqlSource.Tool/Describing/MySql/AGENTS.md) holds the rules, and this section is the map of what it sends.

| Text | Sent by | As |
|----|----|----|
| The query's SQL as written, with one parameter of no value for each name of the list | `MySqlFamilyConnection.PrepareAsync`, asked as `prepare` | A server-side prepare of a `CommandType.Text` command, which executes nothing, and which nothing executes after it |
| `SET SESSION lock_wait_timeout = 30` | `MySqlFamilyLive.OpenAsync` and `MySqlFamilyConnection.ResetAsync` | A command of the describer's own, with no value |
| `SELECT VERSION(), @@SESSION.sql_mode, @@GLOBAL.sql_mode, @@SESSION.collation_connection, DATABASE()` | `MySqlFamilyLive.OpenAsync` | The same |
| `SELECT @@SESSION.collation_connection` | `MySqlFamilyLive.OpenAsync`, after the reset | The same |
| `SET NAMES utf8mb4` | `MySqlFamilyConnection.ResetAsync` | The same |
| `COM_RESET_CONNECTION` | `MySqlFamilyConnection.ResetAsync`, through `ResetConnectionAsync` | The protocol's command, with no text |

The rules the code holds:

- **Only `MySqlFamilyConnection` makes a command.**  [`MySqlFamilyCommandsTests`](../../tests/SqlSource.Tool.Tests/Describing/MySql/MySqlFamilyCommandsTests.cs) fails on any other file of the folder that names `MySqlCommand`, a batch, a bulk copy or loader, or a connection's factory of one.
- **A user's text reaches the server only through `MySqlFamilyConnection.PrepareAsync`**, which prepares it and returns what the server answered, never the command, so nothing can execute it.  A prepare executes nothing; `CommandBehavior.SchemaOnly` and `EXPLAIN` do, and are never used.  Of a text of several statements the driver prepares each, which runs none, and the describe is `SQLSRC230`.
- **Every command of the describer's own that carries a value is prepared.**  Unprepared, MySqlConnector writes each value into the text of a `COM_QUERY` itself, and `MySqlFamilyOwnCommand.ExecuteReaderAsync` refuses one that holds a value and is not prepared, before anything is sent.  The texts of `open` and of the reset carry none.
- **No text is built from a name.**  Each text is a constant of its caller, so a name out of the user's text, such as a derived table's alias that MariaDB answers as a table's name, could reach the server only as a value.
- **`NoBackslashEscapes` without the mode is refused at `open`**, `SQLSRC301`, since generated code that sends a value unprepared through such a connection is injectable ([opening a session](#opening-a-session)).

The canary tests of `tests/DatabaseTests/MySqlFamily/Describer/` hold it against a real server.  `PrepareTests` prepares an `INSERT` into the table `victim` and a `DROP TABLE` of it, and finds the table there with no row after each; prepares a derived table whose alias would end a string and drop the table, which arrives as the column's table and comes back unchanged as a prepared value; and finds the server's count of prepared statements unchanged after a prepare that answered and one that was refused.  `DescribeTests` describes a text of two statements, `SQLSRC230`, after which `victim` still holds no row, and `SessionTests` opens with `NoBackslashEscapes=true` on the image's mode, `SQLSRC301`, after which `victim` is still there.

## Fixtures

The describer's fixtures are in `tests/SqlSource.Tool.Tests/Fixtures/Describers/mysql/` and `mariadb/`, each beside the `schema.sql` that both folders hold the same text of: a folder for each case with its `query.sql`, the `capture.json` of describing it and the `expected.json` of its sidecar.  MySQL's cases are `delete-where`, `insert-null-into-not-null`, `insert-values`, `select-columns`, `select-declared-parameters`, `select-inferred-parameters`, `select-list-null-test`, `select-optional-filter`, `select-reused-parameter` and `update-set`; MariaDB's are the same but `select-inferred-parameters` and `select-optional-filter`, since MariaDB types every undeclared parameter `NULL`.  `insert-null-into-not-null` shows that `1048` comes only at execution: the `INSERT` of a `NULL` into a `NOT NULL` column is described, with no rows.  `DescriberFixtureTests` of `tests/SqlSource.Tool.Tests` replays each case from its capture with no database and holds its sidecar to `expected.json` byte for byte, and fails on a case that its list of the engine's cases does not name.

`tools/record-fixtures.sh mysql` and `tools/record-fixtures.sh mariadb` record the cases again on the engine's default image, through `FixtureCasesTests` of [`tests/DatabaseTests/MySqlFamily/Describer/`](../../tests/DatabaseTests/MySqlFamily/Describer/), which the `MySql` and `MariaDb` projects both compile.  Without the script it describes each case against the container and compares the entry with `expected.json`, on the default image and on the floor.  `FixtureVersionTests` there holds both files of each case, with no server, to the version a session reads of the default image.  A change to what the describer asks or answers records the fixtures of both engines again.  Each engine's `revision.json` holds the fingerprint of each case with the reason `recorded while dark`, and its `revision` stays at 1 while the engines are not released ([the describer revision](sidecar-format.md#describer-revision)).

The rest of that folder tests what only a server can show: `SessionTests`, the answer of `open`, the bound of a lock wait, each refusal of `open` and the fixed texts of its errors; `PrepareTests`, what the reflection reads, the reset and the canaries above; and `DescribeTests`, each column of the schema with its type and nullability, an undeclared parameter typed on MySQL and refused on MariaDB, and the refusals of a parameter in a select list and in a row of a constructor; `ErrorTests`, each error of the map against the server, with the fixed text of a privilege the account lacks and of a view whose definer is gone, and no account's name in a failure, a log or a capture; and `DescribeCommandTests`, the whole command over the fixture cases, with a log that holds no word of the connection and a failed open that holds no password under any of its keys.  What differs by engine reaches a test through a member of the project's fixture, never a branch on the engine.  How to run them and the images they run on are the readmes of [`tests/DatabaseTests/MySql`](../../tests/DatabaseTests/MySql/README.md) and [`tests/DatabaseTests/MariaDb`](../../tests/DatabaseTests/MariaDb/README.md).  The tool's unit tests in `tests/SqlSource.Tool.Tests/Describing/MySql/` answer a session from captures they write, with the definitions measured on both engines, so they hold what is made of an answer and each failure in the order a describe meets it.

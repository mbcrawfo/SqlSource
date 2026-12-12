# 2-2 - Describer: types

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 2.  **Needs:** 2-1 (the catalog call and the origins).  **Closes:** nothing.

## Goal

Every column type of the two engines becomes a `MySqlType` with its facets: from the catalog's `COLUMN_TYPE` for a column whose origin stands, and from the wire definition for everything else.  A wire type the map does not know is a describe failure that names it, never a guess.  The grammar of a type's text that this unit writes is the one 2-5 reads declarations with.

## Today

After 1-5b and 2-1:

- `Types/MySqlFamilyTypes.FromDefinition` is the one mapping, of eight rows: the five integer types, unsigned by flag 32; `char` (wire `STRING` 254, neither flag 256 nor 2048); `varchar` (253 or 15); `text` (252 of length 262140); each of a character set other than 63.  A length is bytes at four to a character, and a length four does not divide is refused.  Everything else is `SQLSRC229`, through `MySqlFamilyTypes.WireName`.
- `MySqlFamilyTypes.Of(dataType, isUnsigned, length)` spells a record's `Name` from its facets.  `MySqlType` (`src/SqlSource/Snapshot/MySqlType.cs`) holds `Name`, `DataType`, `Unsigned`, `Length`, `Precision`, `Scale`, `FractionalSeconds` and `Labels`; `schemas/sidecar-v1.schema.json`'s `mysqlType` describes them, and `bindName`, "read on a parameter's own type alone".
- 2-1's `catalog` answer gives, for each relation the statement reads, every column's `COLUMN_TYPE`, `DATA_TYPE`, `IS_NULLABLE` and `EXTRA`, and each result column an origin that stands or none.
- The generator's `MySqlTypeMap` keys a type by `DataType`, then ` unsigned`, and has rows for the slice's types alone; 3-1a fills it.  A sidecar type the map has no row for fails the generator's build with its own diagnostic, which no test of the family meets until 3-1a, since the end-to-end projects use the slice's types.
- `Statements/DeclaredType.Read` reads the slice's declarations by its own small grammar.

## Design

### Two sources, one rule

`MySqlFamilyColumns.Build` takes each column's type from:

1. **The catalog**, when 2-1 left the column an origin that stands, on a base table or a view: the origin column's `COLUMN_TYPE`, read by `Types/ColumnTypeText.Read` (below).  This is the only source of `ENUM` and `SET` labels, of a geometry's subtype, and on MariaDB of `uuid`, `inet4`, `inet6`, `vector(n)` and `json`.
2. **The wire definition** otherwise: an expression, an aggregate, a column whose origin 2-1 dropped.  `MySqlFamilyTypes.FromDefinition`, widened to the table below.

A column whose origin was dropped loses what only the catalog knows: an `ENUM` read through a CTE is `enum` without labels, a MariaDB `UUID` through an aliased view is `char(36)`.  That is the outline's limit for expressions, and it reaches every aliased view on MariaDB and, on MySQL, every derived table or CTE whose inner `FROM` aliases its table (the findings, "Origins").  This unit adds that sentence to the outline's limit and writes nothing else for it.

### The catalog's text

`ColumnTypeText.Read(string columnType)` reads `COLUMN_TYPE` as both engines spell it, in any case:

- `<word>`, optionally `(<n>)`, `(<p>,<s>)` or, for `enum` and `set`, a list of quoted labels; then optionally `unsigned`, then optionally `zerofill`.
- A label is `'...'` with `''` for a quote, as the catalog writes it; a backslash is itself.  The findings' `enum('new','active','closed')` is three labels.
- The record it gives is spelled one way on both engines, so a sidecar of one engine reads like one of the other:
  - **An integer's display width is dropped**, MariaDB's `int(11)` and `bigint(20) unsigned` becoming `int` and `bigint unsigned`, as MySQL spells them, but for `tinyint(1)`, which both engines keep and which is recorded as it is: `name` `tinyint(1)`, `dataType` `tinyint`, no `length`.  That it reads as `bool` is the generator's decision (3-8).
  - `year(4)` is `year`.  `zerofill` is read and not recorded: it changes how a client displays a value, not what it reads.
  - `char(n)`, `varchar(n)` give `length` in characters; `binary(n)`, `varbinary(n)` in bytes; `bit(n)` in bits.  `decimal(p,s)` gives `precision` and `scale`.  `time(n)`, `datetime(n)`, `timestamp(n)` give `fractionalSeconds` when `n` is above 0.  `vector(n)` gives `length` as its dimensions; the schema's description of `length` gains that clause.
  - `Name` is spelled again from the facets by `MySqlFamilyTypes.Of`, widened to every facet: `decimal(10,2) unsigned`, `datetime(6)`, `enum('a','b')`, `vector(3)`.
- **MariaDB's `JSON`.**  `COLUMN_TYPE` says `longtext`.  A column is `json` when 2-1's answer marks it: a row of `information_schema.CHECK_CONSTRAINTS` of its table with `LEVEL` `Column`, `CONSTRAINT_NAME` the column's name, and `CHECK_CLAUSE` exactly `` json_valid(`<column>`) ``, a backtick of the name doubled (the findings, "MariaDB's `JSON`").  So a `LONGTEXT` declared with `CHECK (json_valid(col))` is `json` too: it holds only valid JSON, and the generator treats it as `JSON` (owner, 2026-12-12).  A `JSON` column declared with a column check of its own has no mark and is `longtext`; the outline's limits gain it, with an override to the JSON type as the way out (owner, 2026-12-12).
  - This unit adds `JsonColumns`, the names of the marked columns, as a new nullable member of 2-1's relation record, and the flavour member that says whether the catalog asks for it: `MySqlFlavour.MarksJsonByCheck`, true for MariaDB.  MySQL's `CHECK_CONSTRAINTS` has no `TABLE_NAME` and no `LEVEL`, and its `JSON` is in `COLUMN_TYPE`, so it asks nothing.  The query is constant text with the relation's names as 2-1's prepared value; under the flavour member it is a second constant text, never a text built for an engine.
- A `COLUMN_TYPE` the reader cannot read is a describe failure, `SQLSRC229` with the text, never a guess.

### The wire table

`FromDefinition`, for every code the findings saw ("Column wire metadata", "Parameter types").  `cs` is the character set, 63 binary; `len` the column length; `dec` the decimals.  `unsigned` is read from flag 32 for the numeric codes alone (1, 2, 3, 4, 5, 8, 9, 16, 246), so MariaDB's flag on `TIMESTAMP`, `UUID` and `INET` is not read and no flavour member is needed for it.

| Wire | Condition | Type |
|----|----|----|
| `TINY` 1 | `len` 1 | `tinyint(1)` |
| `TINY` 1, `SHORT` 2, `INT24` 9, `LONG` 3, `LONGLONG` 8 | otherwise | `tinyint`, `smallint`, `mediumint`, `int`, `bigint` |
| `NEWDECIMAL` 246 | | `decimal(p,s)`: `s` = `dec`; `p` = `len` less one for the sign unless unsigned, less one for the point when `s` > 0 |
| `FLOAT` 4, `DOUBLE` 5 | | `float`, `double` |
| `DATE` 10, `YEAR` 13 | | `date`, `year` |
| `TIME` 11, `DATETIME` 12, `TIMESTAMP` 7 | | `time`, `datetime`, `timestamp`, `fractionalSeconds` = `dec` when 1 to 6 |
| `BIT` 16 | | `bit(len)` |
| `JSON` 245 | | `json` (MySQL sends it; MariaDB never does) |
| `VECTOR` 242 | | `vector(len ÷ 4)` (MySQL 9.x) |
| `GEOMETRY` 255 | | `geometry`: the subtype is the catalog's alone |
| `STRING` 254 | flag 256 or 2048 | `enum` or `set`, no labels |
| `STRING` 254 | `cs` 63 | `binary(len)` |
| `STRING` 254 | otherwise | `char(⌈len ÷ 4⌉)` |
| `VAR_STRING` 253, `VARCHAR` 15 | `cs` 63 | `varbinary(len)` |
| `VAR_STRING` 253, `VARCHAR` 15 | otherwise | `varchar(⌈len ÷ 4⌉)` |
| `TINY_BLOB` 249, `MEDIUM_BLOB` 250, `LONG_BLOB` 251, `BLOB` 252 | `cs` 63 | by `len`: up to 255 `tinyblob`, 65,535 `blob`, 16,777,215 `mediumblob`, else `longblob` |
| the same | otherwise | by `len`: up to 1,020 `tinytext`, 262,140 `text`, 67,108,860 `mediumtext`, else `longtext` |
| `NULL` 6, and any other | | refused, `SQLSRC229` with the wire name |

- **The size of a text or a blob is read from its length, not its code**: an expression's code and length do not agree (MySQL's `JSON_UNQUOTE` is `LONG_BLOB` of 4,294,967,295, MariaDB's `JSON_EXTRACT` `LONG_BLOB` of 67,108,864).
- **A text's characters are its length divided by four, rounded up** (my call).  1-5b refused a length four does not divide; a base column no longer reaches the wire table, and refusing an expression for a length the server rounded would refuse a valid query.  The cases that would show it are in the expression fixture.
- **`decimal`'s precision** is derived as the findings give it, `DECIMAL(10,2)` as `NewDecimal(12,2)` and `DECIMAL(65,30)` as `(67,30)`; an unsigned decimal's length lacks the sign.  A precision outside 1 to 65 or a scale above 30 is refused as a wire type the map does not read.
- A MariaDB `UUID` read from the wire, `STRING(144)` of a text character set, is `char(36)`, which the generator reads as `Guid` (decision 11), and `INET6`'s `STRING(156)` is `char(39)`.  MariaDB's `VECTOR` from the wire is `VAR_STRING` of character set 63, so `varbinary(n)`.
- `NULL` stays refused: a `SELECT NULL AS x` column has no type to read, and the user casts it.

### `bindName`

Not written for the family (my call).  The binder of 1-2 binds by value alone, and 0-1b found that `MySqlDbType` buys nothing and, prepared, breaks a `NULL` of `JSON` or `Bit` (the findings, "Binding").  The schema's `bindName` description gains "never written for MySQL or MariaDB".

### What the generator meets

Every record this unit writes reads in `SidecarTypeReader`; most have no row of `MySqlTypeMap` until 3-1a.  No end-to-end query of `app` changes type: its columns are of the slice's types, spelled the same from the catalog as from the wire (MariaDB's `int(11)` becomes `int`).  `tools/describe-end-to-end.sh` writes the end-to-end sidecars again and the diff is the origins of 2-1 alone; a type that changed there is a bug of this unit.

## Fixtures

Recorded with `tools/record-fixtures.sh mysql` and `mariadb`.  `schema.sql` of both folders gains a table `every_type` with one column of every type both engines have, nullable, and `engine_types` with each engine's own: MySQL's `json`, `geomcollection`; MariaDB's `json`, `uuid`, `inet4`, `inet6`, a `longtext` with `CHECK (json_valid(...))`, a `json` with a check of its own.  The two folders' schemas differ from here on; each file's header says so.  `vector` exists from MySQL 9.0 and MariaDB 11.7, above the floors, so its table is created inside a versioned comment of each engine (`/*!90000 ... */`, `/*M!110700 ... */`) and its case is recorded on the default image alone.

| Case | Holds |
|----|----|
| `select-every-type` | Every column of `every_type`, from the catalog |
| `select-engine-types` | Every column of `engine_types` |
| `select-every-expression` | The findings' expressions: literals, `NOW(3)`, `LENGTH`, `UUID()`, `X'01'`, the JSON functions, a decimal product, `CAST` to each type `CAST` takes on both engines |
| `select-lost-origin` | An `enum`, and on MariaDB a `uuid`, through a CTE whose inner `FROM` aliases its table (`FROM every_type t`), which loses the origin on both engines, and through an aliased view, which loses it on MariaDB: no labels, `char(36)` |
| `select-vector` | The `vector` column and `STRING_TO_VECTOR` or `VEC_FromText`, on the default image |

## Tests

- **Unit**, in `tests/SqlSource.Tool.Tests/Describing/MySql/`: `ColumnTypeText` for every spelling of the findings' catalog table on both engines, labels with quotes and backslashes, `zerofill`, each refusal; `FromDefinition` for each row and condition of the table, each bucket's edges, the rounding of a length, each refusal; the MariaDB `JSON` mark against a near miss of each kind (a table-level check, a longer clause, another column's name, a doubled backtick).
- **Replay**: the cases above, by `DescriberFixtureTests`.
- **Database**, linked, on default and floor: each column of `every_type` and of `engine_types` read live and compared with its fixture; `vector` on the default image, skipped below the version that has it.

## Documents

- `docs/architecture/mysql-describer.md`: "Types", with the two sources, the wire table and the `JSON` mark.
- `src/SqlSource.Tool/Describing/MySql/AGENTS.md`: a type is never guessed; the two sources and which wins.
- `schemas/sidecar-v1.schema.json`: `mysqlType.name` "without the display width of an integer type, but `tinyint(1)`", `length` "the dimensions of a vector", `bindName` "never written for MySQL or MariaDB".  Live at merge: the descriptions name no release.
- The outline: the two limits above (lost origins on MySQL; MariaDB's `JSON` with a check of its own).
- The templater's corpus, for the new `query.sql` files.

## Out of scope

- Declared types beyond the slice's grammar, and the parameter's sources: 2-5, which reads declarations with `ColumnTypeText`.
- What each type reads as in C#: 3-1a and 3-8.
- `SELECT NULL`: refused, as above.

## Left to the plan

- The names of the reader, its result and the tests.
- Whether `ColumnTypeText` gives an `Outcome` or null.

## Risks and checks first

- **The `decimal` precision rule** is derived from two lengths of the findings.  The every-type and expression cases show it on each default and floor; a length that gives another precision changes the rule, not the case.
- **The bucket edges** of text and blob are of the documented maxima at four bytes a character; an expression whose length lands between two buckets in a fixture is recorded as the table gives it, and the case says why.
- **`COLUMN_TYPE` of a MariaDB `vector` and of `geomcollection`** are read from the default images before the reader is written; a spelling the findings do not list goes into the reader's tests.
- **1-5b's refusal of a text length four does not divide** has tests; they change with the rounding.

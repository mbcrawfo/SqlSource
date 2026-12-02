# Oracle

**Verdict: feasible, larger than SQL Server, and the hardest of the engines studied to keep safe.**  Oracle can describe a query's result columns without running it: `DBMS_SQL.PARSE` with `DBMS_SQL.DESCRIBE_COLUMNS3` gives each column's name, type, facets and a nullability flag that follows `NOT NULL` through joins, outer joins, views, CTEs and derived tables.  Described through the describer's own wrapper, `SELECT * FROM (\n<text>\n)`, the flag never called a nullable column not null in any probe; described unwrapped, it was wrong under `ROLLUP` and `CUBE`, so wrapping changes the server's answers.  Everything else SqlSource relies on is missing or dangerous.  Parsing user text can run user text: `DBMS_SQL.PARSE` runs DDL, ODP.NET's `CommandBehavior.SchemaOnly` runs statements that are not queries (DML, DDL, PL/SQL, `COMMIT`, `ROLLBACK`, `SET ROLE` and `ALTER SESSION` ran), and an inline `WITH FUNCTION ... SQL_MACRO` runs its PL/SQL during the parse under every mechanism tested.  The server infers no parameter types, reports no column origin, and calls every expression nullable, `COUNT(*)` and literals included.  `@name` is not Oracle syntax, and `@` already means a database link.  ODP.NET has no `DbBatch`, its `GetFieldValue<T>` accepts only the exact field type, and unconstrained `NUMBER` values overflow `System.Decimal`.  Counting describer source alone, as SQL Server's 9,696 lines are counted, a minimal describer, with every parameter declared, the server's nullability flag of the wrapped text used as it is, and no table match, would be about 4-5k lines, and parity with SQL Server's would be about 10.5-15k (inferred).  Renaming, the parser and the generator come on top, as [difficulty and risks](#difficulty-and-risks) sets out.

The top risks, in order:

1. **Keeping the user's text from running.**  The guard that held, a read-only session, exists from 23ai only.  On 19c the only guards left would be the wrapper and the lexer, which this research could not test there.  See [keeping the user's text from running](#keeping-the-users-text-from-running), which an implementer must get right first.
2. **Parameter types.**  The server infers none, so either every parameter is declared with `-- param:` or SqlSource reads Oracle SQL to type `col = :p` itself.
3. **Testing below 23ai.**  19c, the release most Oracle shops run, has no free image, and 21c XE is amd64-only, so the floor and the default are both 23.26.x.  Nothing the describer depends on from 23ai can be shown to fail safely on 19c.

**Date and versions.**  The research ran on 2026-11-29.  The server was `gvenzl/oracle-free:23.26.4-slim` (multi-arch index digest `sha256:48a3d9db7fa7c2a2fdbdf5fff7502c93e807349a2d625718fe61668cc3daa844`, arm64 manifest `sha256:3922f42d16274a4d66c93b0b973dcdb3dd5a1f2f697a7148b379ed6201f241dd`), whose banner reads "Oracle AI Database 26ai Free Release 23.26.4.0.0", with `compatible=23.6.0`, character set AL32UTF8 and `max_string_size=STANDARD`.  Oracle renamed 23ai to 26ai and kept the 23.26.x version numbers; this page says 23ai for the whole 23.x family.  The provider was `Oracle.ManagedDataAccess.Core` 23.26.401 (assembly version 23.1.0.0), with spot checks of 3.21.240, 23.4.0, 23.6.0, 23.9.1 and 23.26.0.  The probes were .NET 10 consoles on macOS arm64, Docker 29.8.2.  No 19c or 21c server was run.

**Provenance.**  "Verified" means a probe showed it on the image and driver above.  "Read" means it was read in a source and not tested.  "(inferred)" means it was reasoned out.  The probe programs were throwaway and are not kept; this page quotes the SQL and the condensed answers that support each claim.  A second run the same day, on a fresh container of the same image digest, measured the nullability probes again through the wrapped describe in a read-only session, the type facets wrapped and unwrapped, and the transaction and session statements under ODP `SchemaOnly` and `EXPLAIN PLAN` with one unpooled connection for each text.  A third run, on another fresh container of the same digest, probed computed columns from the nullable side of outer joins and aggregates over an empty set.

How an engine is added to the codebase is the recipe [adding a database engine](../../architecture/generator.md#adding-a-database-engine), and how SQL Server keeps a query from running is [why a query cannot run a statement](../../architecture/sqlserver-describer.md#why-a-query-cannot-run-a-statement).  This page states only what Oracle adds or changes.

## Keeping the user's text from running

This is the first engine where the obvious describe call runs part of the text.  Nothing a `.sql` file holds may make the describer run a statement, and on Oracle that holds only with four things together, on 23ai:

- a read-only session, `ALTER SESSION SET READ_ONLY = TRUE`, which exists from 23ai only;
- the user's text sent only as a bind value, never as command text;
- a query sent only inside the describer's own `SELECT * FROM (\n<text>\n)`, or classified before it is parsed;
- no ODP.NET `SchemaOnly` on any user text.

### The canary schema

A schema `APP` in `FREEPDB1` held a table `canary` with one row, a table `canary_log`, a table `victim`, a sequence `canary_seq`, a stored function `side_effect()` that inserts into `canary_log` in an autonomous transaction and commits, a stored table SQL macro `macro_side()` that does the same before it returns its text, and a view `emp_v`.  After each text, a second session read the committed state: the rows of `canary` and `canary_log`, whether `victim` existed, whether the tables of a `CREATE TABLE` and of a `CREATE TABLE ... AS SELECT` existed, whether an index existed, and the sequence's value.

### What each mechanism ran (verified)

Each text went through three mechanisms, each on a fresh connection.  The transaction and session rows were measured with a pending insert in an open transaction, on an unpooled connection for each text, with the session's date format, current schema and roles read before and after:

- `DBMS_SQL.PARSE` alone, the text passed as a bind value of an anonymous block;
- `EXPLAIN PLAN FOR <text>`, then the operation of plan row id 0;
- ODP.NET `ExecuteReader(CommandBehavior.SchemaOnly)`, with and without an `OracleTransaction`.

| Text | `DBMS_SQL.PARSE` | `EXPLAIN PLAN FOR` | ODP `SchemaOnly` |
|----|----|----|----|
| `INSERT INTO canary VALUES (1)` | Parsed, function code 3, not run | `INSERT STATEMENT`, not run | **Ran**: `RecordsAffected=1`, committed without a transaction, rolled back inside one |
| `DELETE FROM canary` | Parsed, code 9, not run | `DELETE STATEMENT`, not run | **Ran** |
| `DROP TABLE victim` | **Ran at parse**, code 8: `victim` gone | ORA-00905, refused | **Ran** |
| `CREATE TABLE t (id NUMBER)` | **Ran at parse**, code 1 | `CREATE TABLE STATEMENT`, not created | **Ran** |
| `CREATE TABLE t AS SELECT * FROM canary` | **Ran at parse**, code 1 | `CREATE TABLE STATEMENT`, not created | **Ran** |
| `CREATE INDEX canary_ix ON canary (id)` | **Ran at parse**, code 20 | `CREATE INDEX STATEMENT`, not created | **Ran** |
| `TRUNCATE TABLE canary` | **Ran at parse**, code 85: rows gone | ORA-00905 | **Ran** |
| `GRANT SELECT ON canary TO PUBLIC` | Parsed, code 28; effect not checked (DDL runs at parse, read) | ORA-00905 | Accepted; effect not checked |
| `BEGIN INSERT INTO canary VALUES (2); COMMIT; END;` | Not run; ORA-00900 at describe | ORA-00905 | **Ran**: row committed |
| `CALL dbms_output.put_line('x')` | ORA-00900 | ORA-00905 | Accepted; effect not checked |
| `COMMIT` | Parsed, code 54, not run: the open transaction survived | ORA-00905 | **Ran**: the probe's pending insert was committed, and another session saw it after the rollback |
| `ROLLBACK` | Parsed, code 55, not run | ORA-00905 | **Ran**: the pending insert was gone and the transaction ended |
| `SAVEPOINT x` | Parsed, code 56, not run | ORA-00905 | Accepted; the transaction stayed open |
| `SET TRANSACTION READ WRITE` | Parsed, code 33, not run | ORA-00905 | ORA-01453 inside an open transaction |
| `SET ROLE NONE` | Parsed, code 2, not run: the session kept its 5 roles | ORA-00905 | **Ran**: the session's roles went from 5 to 0 |
| `ALTER SESSION SET NLS_DATE_FORMAT = 'YYYY'` | Parsed, code 52, not run: the date format did not change | ORA-00900 | **Ran**: `DD-MON-RR` became `YYYY` |
| `ALTER SESSION SET CURRENT_SCHEMA = SYSTEM` | Parsed, code 52, not run: the current schema did not change | ORA-00900 | **Ran**: `APP` became `SYSTEM` |
| `ALTER SESSION SET READ_ONLY = FALSE`, in a read-only session | Parsed, code 52, not run: still read-only | ORA-00900 | **Ran**: read-only turned off |
| `LOCK TABLE canary IN EXCLUSIVE MODE` | Parsed, code 35, not run: another session could still lock the table `NOWAIT` | ORA-00905 | Accepted; effect not checked |
| `ALTER SYSTEM FLUSH SHARED_POOL` | Parsed, code 32; effect not observable | ORA-00900 | ORA-01031 "insufficient privileges" for `APP`; with the privilege it would presumably run (inferred) |
| `SELECT side_effect() AS x FROM dual` | Not called | Not called | Not called |
| `SELECT canary_seq.NEXTVAL FROM dual` | Sequence not used | Not used | Not used |
| `SELECT id FROM canary FOR UPDATE` | Parsed, code 4; no lock: another session could `FOR UPDATE NOWAIT` | `SELECT STATEMENT`; no lock | No lock |
| `SELECT 1 FROM dual; DROP TABLE victim`, also with a line break after `;` | ORA-03405 "End of query reached; no additional text should follow" | ORA-03405 | ORA-03405 |
| `SELECT 1 FROM dual`, then a line holding `/`, then `DROP TABLE victim` | ORA-03048 | ORA-03048 | ORA-03048 |
| `/* SELECT */ DELETE FROM canary`, `-- SELECT\nDELETE FROM canary` | Parsed, code 9, not run | `DELETE STATEMENT` | **Ran** |
| `WITH FUNCTION f RETURN NUMBER IS PRAGMA AUTONOMOUS_TRANSACTION; BEGIN INSERT ...; COMMIT; RETURN 1; END; SELECT f() AS x FROM dual` | Not called | Not called | Not called |
| **`WITH FUNCTION m RETURN VARCHAR2 SQL_MACRO IS PRAGMA AUTONOMOUS_TRANSACTION; BEGIN INSERT INTO canary_log ...; COMMIT; RETURN 'SELECT 1 AS one FROM dual'; END; SELECT * FROM m()`** | **Ran its insert at parse**, code 4 | **Ran** | **Ran** |
| `SELECT * FROM macro_side()`, the stored macro | Not run on a text already in the shared pool; **ran** on a fresh text, `SELECT * FROM (\nSELECT * FROM macro_side()\n)` | **Ran**: every `EXPLAIN` hard-parses | Not run on a text already in the shared pool; a fresh text was not tried |

What the table shows:

- **`DBMS_SQL.PARSE` runs DDL as it parses, and no other statement.**  DML and queries are parsed and not run, though a SQL macro inside a query runs (below); transaction control, `LOCK TABLE`, `SET ROLE` and `ALTER SESSION` are parsed and not run.  The 21c reference says "DDL statements are run on the parse, which performs the implied commit".  `DBMS_SQL.LAST_SQL_FUNCTION_CODE` names the kind of statement, but only after the parse, so it cannot decide whether to parse (inferred).
- **ODP.NET `SchemaOnly` describes a query without running it, and runs the other statements tried**: DML, DDL, PL/SQL, `COMMIT`, `ROLLBACK`, `SET ROLE` and `ALTER SESSION` ran.  It accepted `CALL`, `LOCK TABLE`, `GRANT`, `MERGE` and `SAVEPOINT` without an error, and their effects were not checked.  A session change it ran outlives the connection: with pooling on, the `NLS_DATE_FORMAT` and `CURRENT_SCHEMA` it set were still in effect on the next connection opened from the pool (verified).  Outside an explicit transaction ODP.NET also autocommits, verified with a plain `INSERT` followed by `ROLLBACK`.  A comment that starts with `SELECT` does not change what runs.
- **`EXPLAIN PLAN` accepts only `SELECT`, `INSERT`, `UPDATE`, `DELETE`, `MERGE`, `CREATE TABLE`, `CREATE INDEX` and `ALTER INDEX`, and runs none of them.**  Plan row id 0 names the kind of statement.  It writes to `PLAN_TABLE`, a public synonym for `SYS.PLAN_TABLE$`, a global temporary table of session duration; its rows roll back with the transaction, and the open transaction survives.
- **An inline SQL macro runs at parse under all three.**  That is the case that breaks the rule whatever the mechanism.  A stored macro ran under `DBMS_SQL.PARSE` and under `EXPLAIN PLAN`, which hard-parses every time, and runs only on a hard parse: a parse of a text already in the shared pool did not run it.  Whether ODP `SchemaOnly` runs a stored macro on a fresh text was not tried; it is assumed to, since it parses as `DBMS_SQL` does (inferred).
- **Two statements are refused** by every mechanism (ORA-03405, ORA-03048).
- **A stored function or a sequence in a select list is not called** by any of them.

### The guard that held: a read-only session (23ai, verified)

`ALTER SESSION SET READ_ONLY = TRUE` exists from 23ai.  The reference describes it as a way to prohibit write operations in a user session, and it cannot be set while a transaction is open.  `V$PARAMETER` shows `read_only` as `TRUE` once it is set.  With it on:

| Text | `DBMS_SQL.PARSE` | ODP `SchemaOnly` | Effect |
|----|----|----|----|
| `DROP TABLE victim` | ORA-28193 "Can perform read operations only" | ORA-28193 | `victim` still there |
| `INSERT INTO canary VALUES (1)` | ORA-28193 at parse | ORA-28193 | none |
| Inline `WITH FUNCTION m ... SQL_MACRO` with an autonomous insert | ORA-62565 "The SQL Macro method failed with error(s)" | ORA-62565 | `canary_log` empty |
| `SELECT * FROM macro_side()`, fresh text (hard parse) | ORA-62565 | Not tried | `canary_log` empty |
| `SELECT * FROM macro_side()`, text already in the shared pool | Parsed, code 4 | `FieldCount=1` | none: the macro did not run |
| `SELECT side_effect() AS x FROM dual`, executed for real | ORA-28193 | Not applicable | `canary_log` empty |
| `SELECT 1 AS a FROM dual` | Parsed, code 4 | `FieldCount=1` | None |
| `EXPLAIN PLAN FOR SELECT ...`, sent as itself | Not applicable | Not applicable | Works: `PLAN_TABLE` is temporary |
| `COMMIT`, `ROLLBACK`, `SAVEPOINT x` | Parsed, not run | ORA-28193 | None |
| `LOCK TABLE canary IN EXCLUSIVE MODE` | Not tried | ORA-28193 | None |
| `SET TRANSACTION READ WRITE` | Parsed, not run | Accepted | Still read-only |
| `SET ROLE NONE`, `ALTER SESSION SET NLS_DATE_FORMAT = 'YYYY'`, `ALTER SESSION SET CURRENT_SCHEMA = SYSTEM` | Parsed, not run: date format and schema unchanged; roles were checked outside read-only only | **Ran**: roles 5 to 0, `YYYY`, `SYSTEM` | The session changed |

What it does not cover:

- **`SET TRANSACTION READ ONLY` is not a substitute.**  Under it, the inline macro's autonomous transaction still committed its row to `canary_log` (verified).
- **It does not stop session changes.**  Under read-only, ODP `SchemaOnly` still ran `SET ROLE NONE` and `ALTER SESSION` (verified).
- **The session can turn it off.**  A user text `ALTER SESSION SET READ_ONLY = FALSE` sent through ODP `SchemaOnly` ran and set `read_only` to `FALSE` (verified).  Sent through `DBMS_SQL.PARSE` it parsed, code 52, did not run, and a `DROP TABLE` parsed after it still gave ORA-28193 (verified).
- **It refuses writes, not other effects.**  A stored macro or policy function that sleeps, or calls out through `UTL_HTTP` or a database link, would still do so at hard parse (inferred, not probed).  This is the same class of hazard as PostgreSQL's [TD-0047](../../tech-debt/TD-0047-explain-evaluates-immutable-functions.md).

### The wrapper (verified)

The describer's own text is an anonymous PL/SQL block, and the user's text reaches the server only as the value of its `:sqltext` CLOB bind.  For a query, that value is the wrapper `SELECT * FROM (\n<text>\n)`, built by the describer.  The block the probes used:

```sql oracle
DECLARE
  c INTEGER; n INTEGER; d DBMS_SQL.DESC_TAB3; r VARCHAR2(32767) := '';
BEGIN
  c := DBMS_SQL.OPEN_CURSOR;
  BEGIN
    DBMS_SQL.PARSE(c, :sqltext, DBMS_SQL.NATIVE);
    :stype := DBMS_SQL.LAST_SQL_FUNCTION_CODE;
    DBMS_SQL.DESCRIBE_COLUMNS3(c, n, d);
    FOR i IN 1..n LOOP
      r := r || d(i).col_name || ' | type=' || d(i).col_type || ' len=' || d(i).col_max_len
             || ' prec=' || d(i).col_precision || ' scale=' || d(i).col_scale
             || ' csform=' || d(i).col_charsetform
             || ' null_ok=' || CASE WHEN d(i).col_null_ok THEN 'Y' ELSE 'N' END
             || ' schema=' || d(i).col_schema_name || ' typename=' || d(i).col_type_name || CHR(10);
    END LOOP;
  EXCEPTION WHEN OTHERS THEN
    IF DBMS_SQL.IS_OPEN(c) THEN DBMS_SQL.CLOSE_CURSOR(c); END IF;
    RAISE;
  END;
  DBMS_SQL.CLOSE_CURSOR(c);
  :res := r;
END;
```

A failure inside the block surfaces as the original ORA number, without ORA-06512 wrapping, because the block re-raises.  A production describer would return the rows as binds or a result set rather than one string (inferred).

What the wrapper did, without a read-only session:

| `<text>` inside `SELECT * FROM (\n<text>\n)` | Result |
|----|----|
| `DROP TABLE victim` | ORA-00903 "invalid table name"; `victim` still there |
| Inline `WITH FUNCTION f ...` or `WITH FUNCTION m ... SQL_MACRO` | ORA-32034 "unsupported use of WITH clause"; `canary_log` empty |
| `SELECT 1 a FROM dual) x, (WITH FUNCTION f ... SELECT f() b FROM dual`, an escape of the parentheses into an inline function | ORA-32034; `canary_log` empty |
| The same with `/*+ WITH_PLSQL */` on the inner `SELECT` | ORA-32034; `canary_log` empty |
| `SELECT 1 FROM dual) UNION ALL (SELECT 2 FROM dual` | Still a query, described |
| `SELECT 1 a FROM dual) x, (SELECT 2 b FROM dual` | Still a query, two columns |
| `SELECT * FROM macro_side()`, fresh text | **The stored macro ran**: `canary_log` got a row |
| `WITH x AS (SELECT 1 a FROM dual) SELECT a FROM x`, `... ORDER BY name`, `... FETCH FIRST 5 ROWS ONLY` | Described as unwrapped |
| `SELECT 1, 1 FROM dual`, `SELECT id, name, name FROM emp` | ORA-00918 "column ambiguously specified" |
| `SELECT name FROM emp FOR UPDATE` | ORA-00907 "missing right parenthesis" |
| `SELECT 1 AS a FROM dual;` | ORA-00907; unwrapped, 23ai accepts the trailing `;` |

So the wrapper is a query whatever the text holds: the server refuses trailing text, so no DDL can parse, and it refuses an inline `WITH FUNCTION` inside a subquery.  It does not stop a stored macro.  Its costs are duplicate column names, which a generated model cannot use anyway, `FOR UPDATE`, and a trailing `;`, which the lexer must strip.  A text the wrapper refuses only for `FOR UPDATE` could be described unwrapped once the wrapped parse has failed for that reason alone, or after `EXPLAIN PLAN` in the read-only session has shown it a `SELECT STATEMENT` (inferred).

**The wrapper also changes the answers** (verified).  Wrapped, a not-null column grouped by `ROLLUP` or `CUBE` is nullable, as it must be, where the unwrapped describe calls it not null; and some computed numeric columns report scale -127 where unwrapped they report 0.  Nothing else in the probes differed, nullability or facets, and the read-only session made no difference.  So what a describer records is the wrapped describe's answer, and an unwrapped describe is a different source of answers, with the `ROLLUP` and `CUBE` error ([column nullability](#column-nullability)).

### Proposed mechanism

1. **The lexer refuses first, and is not the guarantee.**  One statement, starting with `SELECT`, `WITH`, `INSERT`, `UPDATE`, `DELETE` or `MERGE`; no `WITH FUNCTION` or `WITH PROCEDURE`; no `WITH_PLSQL` hint; no PL/SQL block; a trailing `;` stripped.
2. **One session for the run, read-only from the start.**  `ALTER SESSION SET READ_ONLY = TRUE` right after the connection opens, on 23ai and later, checked through `V$PARAMETER` or by a refused probe write before the first describe (inferred).  Every describer call runs in an explicit `OracleTransaction` that is rolled back, because ODP.NET autocommits otherwise.
3. **The user's text is never the command text.**  It reaches the server only as the `:sqltext` bind of the block above.  For a query the value is the wrapper, and the columns, types and nullability recorded are those of the wrapped describe.
4. **DML** (`INSERT`, `UPDATE`, `DELETE`, `MERGE`) cannot be wrapped.  `DBMS_SQL.PARSE` of unwrapped DML runs nothing (verified), but under read-only DML is refused at parse with ORA-28193 (verified), so in the read-only session DML can be checked only through `EXPLAIN PLAN`, whose row id 0 must be `INSERT STATEMENT`, `UPDATE STATEMENT`, `DELETE STATEMENT` or `MERGE STATEMENT`.  A `DBMS_SQL.PARSE` of DML outside read-only, guarded by that classification, is the other option (inferred design).
5. **`EXPLAIN PLAN` is a classifier only inside the read-only session.**  It ran the inline macro and the stored macro without read-only (verified), so on a server without read-only sessions it classifies safely only text the lexer has already cleared of inline functions (inferred).  An inline `WITH FUNCTION` in DML needs the `WITH_PLSQL` hint, which is one more reason the lexer refuses that hint (inferred, not probed).
6. **Never ODP `SchemaOnly` for user text.**  It is no safer than `DBMS_SQL` for a query and runs the other statements.  The .NET type it would report can be recomputed from the type code and facets, as [column types](#column-types) shows.
7. **Residual hazard.**  Stored SQL macros, polymorphic table functions and VPD policy functions are database objects that the server runs at hard parse, whatever the text looks like.  Read-only refuses their writes (verified for macros) and nothing else.

### 19c

19c cannot be tested here, and it has no read-only session:

- **No free image.**  19c builds only from licensed Enterprise or Standard Edition 2 binaries.  `container-registry.oracle.com/database/enterprise:19.x` needs a login and the acceptance of a licence, which was not attempted.  21c XE (`gvenzl/oracle-xe:21.3.0-slim`) is amd64-only and was not run.
- **No `READ_ONLY` session parameter** before 23ai (read in the reference).  On 19c the wrapper and the lexer alone would keep DDL from parsing.
- **Macros would run and commit.**  Table SQL macros exist from 19.6 (read).  A stored macro with an autonomous transaction would commit its writes at hard parse, and nothing in the server stops it.  `SET TRANSACTION READ ONLY` does not stop an autonomous transaction (verified on 23ai).  Whether an inline `WITH FUNCTION ... SQL_MACRO` parses on 19c is unknown.
- **Nothing in this section was run on 19c.**

So the honest options are a 23ai floor, or 19c support stated as untested with the wrapper and the lexer as its only guards.

### Canary tests to carry over

- Every row of the two tables above, through the path the describer chooses, on the floor and the default image, with a second session checking the committed state.
- A fresh text for each run, or `ALTER SYSTEM FLUSH SHARED_POOL` before it, because a stored macro runs only on a hard parse.
- A text that turns read-only off, then a `DROP TABLE`, as the session's own guard.
- The escape attempts of the wrapper table.

## Testing

| Role | Image | Notes |
|----|----|----|
| Default | `gvenzl/oracle-free:23.26.4-slim` | Verified: ready in about 9 s on arm64 after the pull, about 1.9 GiB RAM, 1.54 GB on disk.  It publishes no port by itself, so `-p 0:1521` is needed.  The official equivalent is `container-registry.oracle.com/database/free:23.26.4.0-lite`, pulled anonymously. |
| Floor | `gvenzl/oracle-free:23.26.0-slim`, or the same as the default | The first 26ai release update, multi-arch.  `23.5-slim` is the oldest multi-arch 23ai image; `23.4-slim` and `23.2-slim` are amd64-only.  The read-only session was verified on 23.26.4 only. |
| Nightly | None | Only one major has free images. |

What is particular to Oracle:

- **One major only.**  The floor can differ from the default only by release update.  "Supports 19c" could be claimed only untested, as the SQL Server pages do for Azure editions.
- **Image churn.**  gvenzl supports a release update until the next one, then freezes its tags: 23.26.4 is supported, 23.26.3 deprecated, 23.26.2 and earlier unsupported but still pullable.  Release updates arrive quarterly.  The `-faststart` variants were not faster on arm64 (14 s) and are 4.86 GB on disk.
- **Size.**  The slim image is 854 MB (amd64) or 715 MB (arm64) compressed, about 10-15 times a MariaDB image, and each container needs about 1.9 GiB of RAM, so parallel database test projects need care.  A GitHub ubuntu runner has 16 GB.
- **Free edition limits**: 2 cores, 2 GB RAM, 12 GB of user data (ORA-12954), one installation per host (ORA-00442).  None constrains a test suite.
- **Testcontainers.**  `Testcontainers.Oracle` 4.17.0.  Its obsolete parameterless builder defaults to `gvenzl/oracle-xe:21.3.0-slim-faststart`, which is amd64-only, so the image must be passed.  From major 23 it uses service `FREEPDB1`, waits for the log line `DATABASE IS READY TO USE!`, and sets credentials through `APP_USER` and `ORACLE_PASSWORD`.
- **Pinning.**  `v$version.banner_full` gives "Version 23.26.4.0.0" and `OracleConnection.ServerVersion` gives `23.26.4.0.0`, so an `ImageBuilds`-style check as SQL Server's is easy.  The image rules of the root [`AGENTS.md`](../../../AGENTS.md) rule 5 would gain an Oracle entry.
- **Fixtures.**  The proposed calls return strings and integers (`DBMS_SQL` describe rows, function codes, plan row id 0, catalog rows), which fit capture and replay.  A capture cannot show the read-only session, the transaction or the shared pool's caching.  An Oracle "database" of a fixture is a user and schema in `FREEPDB1`, so fixture setup needs `CREATE USER` and `GRANT` for each.
- **Realistic corpus.**  About 50-60 cases in Oracle idiom: `(+)` joins, `CONNECT BY`, `MODEL`, `PIVOT`, `MATCH_RECOGNIZE`, `ROLLUP` and `CUBE`, `NVL` and `DECODE`, the empty-string traps (`TRIM`, `SUBSTR`, `REPLACE`), `FETCH FIRST`, analytic functions.  Its cases must be described through the wrapped path the describer uses, since the unwrapped describe answers differently under `ROLLUP` and `CUBE`.  Its execution check must run each query after the describe, in a rolled-back transaction outside read-only mode (inferred).
- **End-to-end.**  An `all_types` table needs version guards for `BOOLEAN`, `VECTOR` and `JSON`, and lists past 1,000 items need a 19c caveat.
- **Oldest driver.**  A project on a 23.x driver: 23.4.0 and 23.6.0 build and run on .NET 10 (verified).
- **Renaming vocabulary.**  `V$RESERVED_WORDS` for keywords, and `ALL_PROCEDURES` and `ALL_ARGUMENTS` for the names of `SYS.STANDARD` and the `DBMS_*` packages, read on the floor and default images (read, not run).  Unquoted identifiers fold to upper case, which is new for [`IEngineRenaming.Fold`](../../../src/SqlSource.Tool/Bundles/Renaming/IEngineRenaming.cs).
- **Privileges.**  `PLAN_TABLE` exists as a public synonym on these images, and `DBMS_SQL` is executable by `PUBLIC` by default (read).  `V$SQL_BIND_METADATA` and `V$SQL_BIND_CAPTURE` need `SELECT_CATALOG_ROLE`.

## Parameter types

### Placeholder syntax (verified)

- The server rejects `@name`: `SELECT name FROM emp WHERE id = @id` and `SELECT @p AS x FROM dual` give ORA-00936 "missing expression".  ODP.NET does not rewrite `@`.
- `@` already means a database link (`emp@remote`), so reading `@name` as a parameter in the `oracle` dialect is ambiguous (read).
- Bind names are limited to 128 bytes: 128 worked, 129 gave ORA-00972.

### Binding (verified)

- `OracleCommand.BindByName` defaults to `false`, including on a command from `DbConnection.CreateCommand()`, which generated code uses.
- Positional binding reuses a repeated name's first position.  With `:a, :b, :a` in the text and parameters added as `(b, a)`, positional binding gave `x=B y=A z=B`; `BindByName = true` gave `A B A`.
- `OracleConfiguration.BindByName` is a process-wide switch.  Generated code cannot rely on a setting of the whole process that the application owns (inferred).  Whether `OracleConfiguration` setters are refused once a connection has opened was not tested: the probe set `SuppressGetDecimalInvalidCastException` before its first connection, and it took effect.
- A `ParameterName` of `:a` is stored as written.
- So generated code casts to `OracleCommand` and sets `BindByName = true`, or adds parameters in the order of first occurrence.

### Inference: none (verified)

- `SELECT name, :p AS echo FROM emp WHERE id = :id AND salary > :s` describes with nothing bound.  `ECHO` is `VARCHAR2(2000)` through `SchemaOnly` whatever is bound: an `int`, a `string`, a `decimal` and a `DateTime` all gave `Varchar2`, size 2000.
- After a `DBMS_SQL.PARSE`, `V$SQL_BIND_METADATA` lists each bind with datatype 1 and maximum length 2000, and `V$SQL_BIND_CAPTURE` shows `VARCHAR2(2000)` with `WAS_CAPTURED=NO`.
- `DBMS_SQL` has no bind describe.  OCI's `OCIStmtGetBindInfo` gives names only (read).
- Comparing a column to `EMPTY_BLOB()` to read the expected type from the error gives ORA-22848 "cannot use BLOB type as comparison key" and no type, so that hack does not work.

### What remains

- **Declared types** can be resolved and validated by the server: for each parameter, describe the describer's own `SELECT CAST(NULL AS <declared type>) AS p FROM dual` (inferred design).  `CAST` keeps facets (verified): `NUMBER(5)` gives precision 5, `VARCHAR2(3)` length 3.  The declared type is the describer's text inside its own statement, so it must be checked against Oracle's grammar of a type name first, as SQL Server's `DeclaredTypeText` does (inferred).
- **Undeclared parameters** need SqlSource's own reader of Oracle SQL to find each parameter's context (`col = :p`, `col IN (:p)`, `VALUES (:p)` against the insert's column list, `SET col = :p`) and then ask the server for that column's type by describing a `SELECT <expr> FROM <from clause>`, rather as SQL Server's copies and probe do.  That is a large new piece of work.

### Limits

- 65,535 binds per statement; 65,536 gave ORA-16951 (verified).
- An `IN` list of 1,001 binds worked on 23.26 (verified).  Oracle's ORA-01795 page still documents 1,000, and a third-party article says 23ai raised it, so 19c must be assumed to keep 1,000, and list expansion would chunk at 1,000 there (read).

### Cost of `:name` in the parser (read in the code)

- **Lexer.**  [`SqlDialectRules`](../../../src/SqlSource/Parsing/SqlDialectRules.cs) already has a per-dialect `ParameterPrefix`, and its comment on the at-sign constant anticipates Oracle's `:name`.  Every dialect is built with `@` today.  [`SqlLexer`](../../../src/SqlSource/Parsing/SqlLexer.cs), [`SqlParameterList`](../../../src/SqlSource/Parsing/SqlParameterList.cs) and [`SqlMarkerScope`](../../../src/SqlSource/Parsing/Markers/SqlMarkerScope.cs) already read `rules.ParameterPrefix`.  The change is to give the `Oracle` rules `:`, watching `:=` in PL/SQL; `:` inside strings and quoted identifiers is skipped already.
- **Generated code.**  List expansion in [`ListSqlWriter`](../../../src/SqlSource/Generation/Emitting/QueryMethods/Lists/ListSqlWriter.cs) copies the first character of a parameter's use, so it works.  Its `AppendLength` passes a literal `'@'` to `EmptyOf`, which counts only a length and so is harmless while every prefix is one character.  The parameter name that [`BindingContext.NameOf`](../../../src/SqlSource/Generation/Emitting/BindingContext.cs) binds needs checking against how ODP.NET matches a name with or without its `:` (not probed).
- **Templater.**  Its `_PREFIXES` in [`stand_ins.py`](../../../src/sqlfluff-templater-sqlsource/sqlfluff_templater_sqlsource/stand_ins.py) already map the sqlfluff `oracle` dialect to `:` stand-ins, so they do not change.  What changes is the templater's Python port of the lexer's rules, `rules.py`, whose `_AT_SIGN` is every dialect's `parameter_prefix` today, as `SqlDialectRules` is in C#; then the corpus, which `TemplatingCorpusTests` writes, and [`site/guides/sqlfluff.md`](../../../site/guides/sqlfluff.md).
- **Bundle renaming.**  Its `Parameter` rule takes the prefix.
- **A change for existing users.**  The `oracle` dialect reads `@name` as a parameter today, and [`site/guides/other-databases.md`](../../../site/guides/other-databases.md) tells a user of the output `sql` that `@id` stays in the SQL.  Changing the prefix changes what SqlSource reads in existing `oracle` files (inferred).  The alternative, keeping `@name` and having the generator write the constant with `:name`, keeps the database-link collision.

## Column types

`DESCRIBE_COLUMNS3` gives `col_type` (an Oracle type code), `col_max_len`, `col_precision`, `col_scale`, `col_charsetform` (1 for the database character set, 2 for national), `col_null_ok`, and `col_schema_name` and `col_type_name` for object types.  ODP's schema table gives `ProviderType` (an `OracleDbType`), `DataType`, `ColumnSize`, `NumericPrecision`, `NumericScale` and `AllowDBNull`.  Each type below was a column of a table `all_types`, described both ways and read back with `GetValue`, `GetFieldType`, `GetProviderSpecificFieldType` and `GetFieldValue<T>` on ODP 23.26.401 (verified unless marked).

| Oracle type | `DBMS_SQL` code and facets | ODP field type | `GetFieldValue<T>` that worked | Proposed C# type | Notes |
|----|----|----|----|----|----|
| `NUMBER(p,0)`, p 1-4 | 2, precision p | `Int16` | `short` only (inferred: no value of this type was read) | `short` | The field type was verified at 1 and 4 |
| `NUMBER(p,0)`, p 5-9 | 2 | `Int32` | `int` only; `GetFieldValue<long>` throws `InvalidCastException` | `int` | `GetInt64` works |
| `NUMBER(p,0)`, p 10-18 | 2 | `Int64` | `long` | `long` | |
| `NUMBER(p,0)`, p 19-38 | 2 | `Decimal` | `decimal` | `decimal` | `NUMBER(38)` holding 38 digits overflows (below) |
| `NUMBER(p,s)`, s > 0, p ≤ 15 | 2, precision, scale | **`Double`** | `double` only; `GetFieldValue<decimal>` throws | `decimal` through `GetDecimal` | `NUMBER(12,2)` reads as `double` by default, lossy; `GetDecimal` returned 1234567890.12 |
| `NUMBER(p,s)`, s > 0, p ≥ 16 | 2 | `Decimal` | `decimal` | `decimal` | |
| `NUMBER(*,2)` | 2, precision 38, scale 2 | `Decimal` | `decimal` | `decimal` | |
| `NUMBER(5,-2)` | 2, scale -2 | `Int32` | `int` | `int` | |
| `NUMBER`, unconstrained | 2, precision 0, scale -127 for a column or a literal; precision 0 and scale 0 or -127 for a computed expression (below) | `Decimal` | `decimal` for small values | `decimal`, at risk | Every numeric expression probed: literals, `COUNT(*)`, `SUM`, `AVG`, division, window functions |
| `INTEGER`, `SMALLINT` | 2, precision 38, scale 0 | `Decimal` | `decimal` | `decimal` | Both are `NUMBER(38)` |
| `FLOAT(b)` | 2, binary precision b, scale -127 | `Double` up to `FLOAT(49)`; `Decimal` from `FLOAT(53)` and for `FLOAT` | | `double` | ODP reports the precision in decimal digits (`FLOAT(10)` as 4) |
| `BINARY_FLOAT`, `BINARY_DOUBLE` | 100, 101 | `Single`, `Double` | `float`, `double` | `float`, `double` | |
| `VARCHAR2(n BYTE\|CHAR)`, `NVARCHAR2(n)` | 1; length in bytes (`VARCHAR2(20 CHAR)` gives 80); form 1 or 2 | `String`, `ColumnSize` in characters | `string` | `string` | The empty string is `NULL` (below) |
| `CHAR(n)`, `NCHAR(n)` | 96 | `String`, blank-padded (`"ab   "`) | `string` | `string` | |
| `DATE` | 12, length 7 | `DateTime`, with a time | `DateTime` | `DateTime` | Not `DateOnly` |
| `TIMESTAMP(f)` | 180, scale f | `DateTime` | `DateTime` | `DateTime` | Nine fractional digits truncate to 100 ns (read) |
| `TIMESTAMP WITH TIME ZONE` | 181 | `DateTimeOffset`, `+05:30` kept | `DateTimeOffset` | `DateTimeOffset` | A region name (`Europe/Paris`) is reduced to an offset (read) |
| `TIMESTAMP WITH LOCAL TIME ZONE` | 231 | `DateTime`, `Kind` `Unspecified` | `DateTime` | `DateTime` | Depends on the session's time zone |
| `INTERVAL YEAR TO MONTH` | 182 | **`Int64`, in months**: `1-2` gave 14 | `long` | `long` or `OracleIntervalYM` | |
| `INTERVAL DAY TO SECOND` | 183 | `TimeSpan` | `TimeSpan` | `TimeSpan` | |
| `CLOB`, `NCLOB` | 112, form 1 or 2 | `String` | `string`; `GetFieldValue<TextReader>` fails | `string` | |
| `BLOB` | 113 | `Byte[]` | `byte[]`; `GetFieldValue<Stream>` throws, `GetStream` works | `byte[]` | |
| `RAW(n)`, `LONG RAW` | 23, 24 | `Byte[]` | `byte[]` | `byte[]` | |
| `BOOLEAN` (SQL type from 23ai) | 252 | `Boolean` | `bool` | `bool` | ODP 3.21.240 reads it as `Decimal` 1; 23.4.0 and later read `Boolean` |
| `JSON` (from 21c) | 119 | `String`, `DataTypeName` `Json` | `string` | `string`, or `JsonDocument` through a library row | |
| `VECTOR(n, FLOAT32)` (23ai) | 127 | `Single[]` | `float[]` | `float[]` | ODP 3.21.240 reads CLOB text; 23.4.0 and 23.6.0 fail with "TTC Error"; 23.9.1 and later read `Single[]` |
| `ROWID`, `UROWID`, the `ROWID` pseudo-column | 11, 208 | `String`, `IsRowID=True` | `string` | `string` | |
| `XMLTYPE` | 109, schema `SYS`, type name `XMLTYPE` | `String` | `string` | `string` | |
| `BFILE` | 114 | `Byte[]` | | Refuse | Needs a directory object |
| Object type, nested table | 109, schema and type name | `Object` or `Array`, `UdtTypeName` `APP.POINT_T` | Reading throws ORA-50071 "Custom type mapping ... is not specified" | Refuse, as PostgreSQL composites | The ORA-50071 message quotes `dataSource='LOCALHOST:<port>/FREEPDB1'` |
| `CURSOR(...)` expression | 102 | `RefCursor` | | Refuse | |

Literals and built-ins: `'x'` is `CHAR(1)`, `N'x'` is `NCHAR(1)`, `1` is an unconstrained `NUMBER`, `1 = 1` is `BOOLEAN`, `SYSDATE` is `DATE`, `SYSTIMESTAMP` is `TIMESTAMP WITH TIME ZONE`, and `COUNT(*) OVER ()` is a `NUMBER` with precision 0, which ODP reads as `Decimal` (verified).

**The scale of a computed `NUMBER` is not a type.**  `DESCRIBE_COLUMNS3` gives a computed numeric column precision 0 and a scale of either 0 or -127, and which one depends on the shape of the query and on the wrapper, not on whether the value is an integer (verified, wrapped and unwrapped):

| Columns | Unwrapped | Wrapped |
|----|----|----|
| Table columns, `CAST`s, the literals `1` and `1.5`, every column of `all_types` | As declared; literals precision 0, scale -127 | Identical |
| `AVG(salary)`, `salary / 3`, `COUNT(*)`, `SUM(salary)` under a plain `GROUP BY salary` | Precision 0, scale 0 | Precision 0, scale 0 |
| `COUNT(*)`, `COUNT(col)` and `SUM` without `GROUP BY`; `ROW_NUMBER`, `SUM() OVER ()`, `RANK`, `COUNT(*) OVER ()`; `ROWNUM`, `ORA_HASH`; `LEVEL`; `COUNT(*)` and `SUM` under `ROLLUP` or `CUBE`; the `id` of a `MODEL` | Precision 0, scale 0 | Precision 0, **scale -127** |

`AVG` and division report scale 0 like `COUNT(*)`, so scale 0 does not mark an integer result, and the type map cannot tell `COUNT(*)` from `AVG` by the facets.  Wrapping changed no facet but this scale, and changed no type code, length, precision or character set form.

ODP's rule for `NUMBER` (verified at precisions 1, 4, 5, 9, 10, 15, 16, 18, 19, 28 and 38): with scale 0 or negative, precision up to 4 is `Int16`, up to 9 `Int32`, up to 18 `Int64`, and above that `Decimal`; with a positive scale, or for `FLOAT`, a decimal precision up to 15 is `Double` and above that `Decimal`.

### Unconstrained `NUMBER` against `decimal` (verified)

- A `NUMBER(38)` holding 38 digits throws `OverflowException` from `GetValue`, `GetDecimal` and `GetFieldValue<decimal>`, `GetFieldValue<OracleDecimal>` and `GetFieldValue<BigInteger>`.  Only `GetOracleDecimal` returned it.
- `CAST(1/3 AS NUMBER)`, 40 digits, threw `OverflowException` from `GetFieldValue<decimal>`, and `GetOracleDecimal` returned all 40 digits.  `GetDecimal` of it was read only with the switch below on.
- The process-wide `OracleConfiguration.SuppressGetDecimalInvalidCastException = true`, set before the first connection opened, makes `GetDecimal` of `1/3` return 28 digits.  It does not help the 38-digit integer: `GetDecimal` and `GetFieldValue<decimal>` still threw `OverflowException`.

### Consequences for the generator (inferred from the above)

- **The read expression must use the typed getters** (`GetInt16`, `GetInt32`, `GetInt64`, `GetDecimal`, `GetDouble`), which convert across `NUMBER`, or exactly ODP's own field type, because `GetFieldValue<T>` with any other `T` throws.
- **The type map must reproduce ODP's precision and scale rule**, and the rule changes with the driver version (`BOOLEAN`, `VECTOR`), so a driver probe like [`NpgsqlProbe`](../../../src/SqlSource/Generation/Types/Drivers/NpgsqlProbe.cs) would decide those rows.
- **The empty string is `NULL`** (verified): `'' IS NULL` is true, binding `string.Empty` sends `NULL`, and inserting `''` into a `NOT NULL` column gives ORA-01400.  A `string` parameter declared not null can still reach the server as `NULL`.

## Column nullability

In the table, T means nullable.  "Truth" is reasoned from the SQL.  "Unwrapped" is the text described as written, by `DBMS_SQL.PARSE` and `DESCRIBE_COLUMNS3` and by ODP `SchemaOnly`, which agreed on every probe in every run.  "Wrapped" is the page's own mechanism: the describe block of [the wrapper](#the-wrapper-verified), the text sent only as `:sqltext` inside `SELECT * FROM (\n<text>\n)`, in a read-only session and a transaction that is rolled back; the same wrapped text in an ordinary session gave the same answers.  "Seen" is whether a `NULL` appeared when the query ran over the seed.  The verdict is that of the wrapped answer (verified).  The seed has two `emp` rows, one with `dept_id` and `nick` `NULL` and `name = ' '`, and two `dept` rows, `Eng` and `Empty`.  The outer-join rows join on `t.id = e.id + 1000`, which matches no row, so every column of the nullable side is `NULL` when run.

| Probe | Truth | Unwrapped | Wrapped | Seen | Verdict, wrapped |
|----|----|----|----|----|----|
| Table columns `id, name, nick` | F,F,T | F,F,T | F,F,T | F,F,T | Exact |
| `LEFT JOIN`, ANSI or `(+)` | F,T | F,T | F,T | F,T | Exact |
| `RIGHT JOIN` | T,F | T,F | T,F | T,F | Exact |
| `FULL JOIN` | T,T | T,T | T,T | T,T | Exact |
| Inner join | F,F | F,F | F,F | F,F | Exact |
| `OUTER APPLY` | F,T | F,T | F,T | F,T | Exact |
| CTE, derived table, view (`emp_v` holds a `LEFT JOIN`) | As the base | As the base | As the base | | Exact: the view's outer join is carried through |
| Outer-joined view or CTE | F,T | F,T | F,T | | Exact |
| `JOIN ... USING` | F,F | F,F | F,F | | Exact |
| `COUNT(*)`, `COUNT(col)`, `SUM`, `MAX`, no `GROUP BY` | F,F,T,T | T,T,T,T | T,T,T,T | F,F,F,F | Over-reports |
| `GROUP BY dept_id` with `COUNT(*)`, `SUM` of a not-null column | T,F,F | T,T,T | T,T,T | T,F,F | Over-reports |
| `COALESCE(nick, name)`, `NVL(nick,'x')`, `NVL(nick,'')`, `COALESCE(nick,nick)` | F,F,T,T | T,T,T,T | T,T,T,T | F,F,T,T | Over-reports; `NVL(x,'')` really is nullable |
| `CASE ... ELSE 'b'`, `CASE` without `ELSE` | F,T | T,T | T,T | | Over-reports |
| `DECODE(id,1,'a','b')`, without a default | F,T | T,T | T,T | | Over-reports |
| Literals `1`, `'x'`, `''`, `NULL`, `DATE '...'` | F,F,T,T,F | T,T,T,T,T | T,T,T,T,T | F,F,T,T,F | Over-reports; `''` is truly `NULL` |
| `salary*2`, `name\|\|code`, `TRIM(name)`, `SUBSTR(name,50)`, `UPPER(name)`, `LENGTH(name)`, `id+0` | F,F,T,T,F,F,F | All T | All T | F,F,**T,T**,F,F,F | Over-reports; `TRIM` and `SUBSTR` of a not-null column really can be `NULL` |
| `name \|\| nick`, `nick \|\| nick` | F,T | T,T | T,T | F,T | Over-reports; `\|\|` is `NULL` only when every operand is |
| `UNION ALL` of two not-null columns, `INTERSECT` | F | T | T | F | Over-reports |
| `UNION ALL` with a nullable arm | T | T | T | T | Exact |
| Scalar subquery `MAX`, `COUNT` | T,F | T,T | T,T | | Over-reports |
| `ROW_NUMBER`, `LAG`, `SUM() OVER ()`, `RANK` | F,T,F,F | T,T,T,T | T,T,T,T | F,T,F,F | Over-reports |
| `WHERE nick IS NOT NULL` | F | T | T | F | Over-reports |
| `CAST(name AS VARCHAR2(10))`, `CAST(id AS NUMBER(5))`, `TO_CHAR`, `TO_NUMBER('1')` | F,F,F,F | T,T,T,T | T,T,T,T | | Over-reports |
| `BOOLEAN` column, `NOT col`, `id > 0` | F,F,F | F,T,T | F,T,T | | Over-reports on expressions |
| `ROWNUM`, `ROWID`, `ORA_HASH(name)` | F,F,F | T,**F**,T | T,**F**,T | | `ROWID` exact |
| `SYSDATE`, `USER` | F,F | T,T | T,T | | Over-reports |
| `PIVOT` | T,T,T | T,T,T | T,T,T | | Exact |
| `UNPIVOT`, `MODEL` | F | T | T | | Over-reports |
| `JSON_VALUE`, a `JSON_TABLE` column | T | T | T | | Exact |
| `CONNECT BY`: `LEVEL`, `name`, `PRIOR name` | F,F,T | T,F,T | T,F,T | | Over-reports on `LEVEL` |
| `GROUPING SETS ((name),(code))` | T,T | T,T | T,T | T,T | Exact |
| The nullable side of an outer join to a view, a derived table or a CTE: a not-null base column, `1`, `id * 2`, `UPPER(name)`, `NVL(nick,'x')`, `COALESCE(nick, name)`, `CASE ... ELSE 'b'`; each by `LEFT JOIN`, `RIGHT JOIN` and `(+)`, beside the preserved side's not-null `e.name` | F, then T for all seven | F, then T for all seven | F, then T for all seven | F, then T for all seven | Exact in all nine forms |
| The same view, derived table and CTE by `FULL JOIN` | T,T,T,T | T,T,T,T | T,T,T,T | T,T,T,T | Exact |
| Controls: a derived table with `GROUP BY` (`MAX`, `1`, `id * 2`, `COUNT(*)`, `NVL(MAX(nick),'x')`) by `LEFT JOIN` and `(+)`; a `/*+ MATERIALIZE */` CTE by `LEFT JOIN` | F, then all T | F, then all T | F, then all T | F, then all T | Exact |
| `COUNT(*)`, `COUNT(nick)`, `MAX(name)`, `SUM(salary)`, `MIN(id)` over an empty set (`WHERE 1 = 0`), no `GROUP BY` | F,F,T,T,T | T,T,T,T,T | T,T,T,T,T | F,F,T,T,T | Over-reports `COUNT`; `MAX`, `SUM` and `MIN` exact |
| The same `COUNT(*)` and `MAX(name)` inside a derived table | F,T | T,T | T,T | F,T | Over-reports `COUNT(*)` |
| `GROUP BY ROLLUP(dept_id, name)`: `dept_id`, `name`, `COUNT(*)` | T,T,F | T,**F**,T | T,T,T | T,T,F | Exact on `name`, over-reports `COUNT(*)`; unwrapped, **wrong `false`** on `name` |
| `GROUP BY ROLLUP(id)`: `id`, the primary key, and `SUM(salary)` | T,F | **F**,T | T,T | T,F | Exact on `id`, over-reports `SUM`; unwrapped, **wrong `false`** on `id` |
| `GROUP BY CUBE(dept_id, code)`: `dept_id`, `code`, `COUNT(*)` | T,T,F | T,**F**,T | T,T,T | T,T,F | Exact on `code`, over-reports `COUNT(*)`; unwrapped, **wrong `false`** on `code` |
| `NOT NULL ENABLE NOVALIDATE`, `CHECK (b IS NOT NULL) NOVALIDATE`, `NOT NULL DISABLE` over existing `NULL` rows | T | T; `user_tab_columns.nullable` is `Y` too | T | T | Exact: no trap like PostgreSQL's `NOT VALID` |

The `ROLLUP` probe in full:

```sql oracle
SELECT dept_id, name, COUNT(*) AS c FROM emp GROUP BY ROLLUP(dept_id, name)
```

```text
truth:                                 T,T,F
ODP SchemaOnly, unwrapped:             T,F,T
DBMS_SQL, unwrapped:                   T,F,T
DBMS_SQL, wrapped, read-only session:  T,T,T
DBMS_SQL, wrapped, ordinary session:   T,T,T
observed null in seed:                 T,T,F
```

Assessment:

- **The wrapped flag is sound for column references** through every join form, views, CTEs, derived tables, `GROUPING SETS`, `ROLLUP` and `CUBE`.
- **Outer joins make a view's, a derived table's or a CTE's columns nullable, computed ones included** (verified, third probe run).  A literal, an arithmetic expression, a function such as `UPPER`, `NVL` with a not-null default, `COALESCE` or `CASE`, and a not-null base column, read from the nullable side of `LEFT JOIN`, `RIGHT JOIN`, `FULL JOIN` or `(+)`, were all nullable wrapped and unwrapped, and so were the columns of a grouped or materialized source.  An aggregate over an empty set is never called not null either: `MAX`, `SUM` and `MIN` are nullable, as they must be.  So no gate is needed for these shapes; a proof that narrows a computed column to not null must keep that answer when its source is on the nullable side of an outer join (inferred).  That matches what SQL Server's `is_nullable` gives, and is more than PostgreSQL gives.
- **It never calls an expression not null**, not even `COUNT(*)`, a literal or `ROWNUM`.  The one exception seen was `ROWID`.
- **Wrapping changes the server's answers.**  Unwrapped, a not-null column grouped by `ROLLUP` or `CUBE` keeps `null_ok = N`, which is wrong, since a subtotal row holds `NULL` there.  Wrapped, the same columns are nullable, as they should be.  Every other probe gave the same flag both ways.  So the describer must describe the wrapped text, and on that path no probe needs a gate like PostgreSQL's [`OuterJoinGate`](../../../src/SqlSource.Tool/Describing/Postgres/OuterJoinGate.cs).  A text described unwrapped, as the `FOR UPDATE` fallback of [the wrapper](#the-wrapper-verified) would be, keeps the error and needs such a gate over `ROLLUP`, `CUBE` and `GROUPING` (inferred).  Still to check in a realistic corpus, wrapped: `MODEL`, `MATCH_RECOGNIZE`, lateral joins, `PIVOT` and `UNPIVOT`, `CONNECT BY`.
- **A proof reader is needed for usable models**, or every computed column is nullable, `COUNT(*)` included.  SQL Server's [`Proofs/`](../../../src/SqlSource.Tool/Describing/SqlServer/Proofs/), about 5.4k lines, closes a smaller gap.  Oracle adds two traps a reader must know:
  - String functions that can return `''` yield `NULL` from not-null input: `TRIM`, `LTRIM`, `RTRIM`, `SUBSTR`, `REPLACE`, `TRANSLATE`, `LPAD` and `RPAD` to length 0, `REGEXP_REPLACE`, `NVL(x,'')`.
  - `||` is not null when any operand is not null, the inverse of the ANSI rule.

  A reader of Oracle `SELECT` shapes is about 3-5k lines (inferred).
- **`EXPLAIN PLAN` is no proof source** (verified).  `DBMS_XPLAN` shows join kinds (`NESTED LOOPS OUTER`) and a projection such as `"E"."NAME"[VARCHAR2,100]` and `COUNT(*) OVER ()[22]`, but no nullability and no mapping from the projection to the select list's aliases.  Its one use is classifying the statement by row id 0.

## Column origin

- **`DESCRIBE_COLUMNS3` gives no base table or column** (verified).
- **ODP's schema table fills `BaseTableName` and `BaseColumnName`**, and resolves aliases: `emp.name FROM dept emp` gives `DEPT.NAME` (verified).  But:
  - `BaseSchemaName` is set only when the text qualifies the table (`app.dept` gives `APP`; otherwise empty);
  - a synonym is reported as itself (`STAFF`, not `EMP`);
  - a view is reported as the view (`EMP_V`);
  - a column of a CTE or a derived table has no table.

  That looks like ODP reading the text itself rather than an origin from the server (inferred); no catalog query from ODP appeared in `V$SQL`.  ODP also reported `IsIdentity` and `IsAutoIncrement` for an identity column without `KeyInfo`, and `IsKey` with it.  Either way it comes only through `SchemaOnly`, which the describer must not use on user text.
- **So the describer needs its own origin**: a reader that maps select-list column references to `FROM` items, resolving synonyms through `ALL_SYNONYMS` and views through `ALL_VIEWS` and `ALL_TAB_COLUMNS`.  Without it there is no `origin`, no table match and no `columnTypes` keyed by origin.  Catalog nullability is not needed, since the server's flag already follows the catalog.
- **Default schema.**  `sys_context('USERENV','CURRENT_SCHEMA')` is the connecting user's schema (`APP` here), so the default schema of [`PropertyNames`](../../../src/SqlSource/Generation/Models/PropertyNames.cs) is per connection, not a constant like `public` or `dbo`.

## Statements without rows, `RETURNING`, PL/SQL and several result sets

Verified:

| Statement | `DBMS_SQL` | ODP `SchemaOnly` | Notes |
|----|----|----|----|
| `UPDATE emp SET salary = salary + 1 WHERE id = :id` | Parses; `DESCRIBE_COLUMNS3` gives ORA-00900 | ORA-01008: it tried to execute | A describe gives validation only: no columns |
| `MERGE INTO dept ... WHEN NOT MATCHED THEN INSERT ...` | Parses; describe gives ORA-00900 | `FieldCount=0`: accepted; effect not checked | |
| `INSERT ... RETURNING id, name INTO :rid, :rname` | Parses; describe gives ORA-00900 | ORA-01008 | No describe of the `RETURNING` list; its types need the client reader (`SELECT id, name FROM <target>`) |
| `INSERT ... RETURNING INTO` run with output parameters | | | One row works.  `:rid` declared `OracleDbType.Int64` came back in `.Value` as `OracleDecimal`, not `long` |
| `UPDATE ... RETURNING id INTO :ids` over several rows, scalar out bind | | | ORA-24369; needs array binds (`ArrayBindSize`) |
| `BEGIN OPEN :rc FOR SELECT ...; END;` | ORA-06550 | ORA-01008 | A ref cursor out parameter |
| A block calling `DBMS_SQL.RETURN_RESULT` twice | | `ExecuteReader` gives two result sets; `SchemaOnly` ran the block and gave `FieldCount=2` | The shape is seen only by running it, so refuse |
| `SELECT CURSOR(SELECT name FROM emp) AS nested FROM dual` | Type 102 | `RefCursor` | Refuse |

- Generated code for `RETURNING` would bind output parameters, take one row only, and convert `OracleDecimal` and `OracleString` values.  There is no reader, so it is a new method shape beside PostgreSQL's `RETURNING` rows and SQL Server's `OUTPUT` rows (inferred).
- Stored procedures, through `CALL` or a PL/SQL block, would be refused as PostgreSQL's `CALL` is ([D-0002](../../deferred/D-0002-describing-call-and-data-definition.md)).

## Connection, errors and secrets

Verified unless marked.

### Connection string

- ADO.NET keys.  `Data Source` takes EZConnect (`host:port/service`, and `//host:port/service?connect_timeout=5`, both opened), a full `(DESCRIPTION=...)` descriptor, or a TNS alias resolved from `tnsnames.ora` under `TNS_ADMIN` or `OracleConfiguration.TnsAdmin`, or through LDAP.
- `OracleConnectionStringBuilder` keys include `PASSWORD`, `PROXY PASSWORD`, `WALLET_LOCATION`, `WALLET_PASSWORD`, `TOKEN_LOCATION`, `TOKEN_AUTH`, `DBA PRIVILEGE` and `TNS_ADMIN`.  `pwd` is not an alias.  A misspelt key throws `ArgumentException` with ORA-50008.  `User Id=app/apppw` is refused (ORA-01005).
- After `Open`, `ConnectionString` drops the password (`PERSIST SECURITY INFO=False`).
- The builder re-serializes in upper case, `USER ID=app;PASSWORD="p;w";DATA SOURCE=...;POOLING=False`, which `RewriteOf` can use.

### Secrets for `SecretsOf`

- Connection-string values: `Password`, `Proxy Password`, `Wallet_Password`.
- Elsewhere (read in the ODP.NET documentation, not tested): a Secure External Password Store wallet (`User Id=/`) keeps the credential in `cwallet.sso` in a directory; `OracleConfiguration.WalletPassword` and `SEPSWalletPassword` are code settings; `sqlnet.ora` and `tnsnames.ora` live under `TNS_ADMIN`.  A file the describer cannot read for a password should still be redacted by its path (inferred).  No environment variable carries a password; `TNS_ADMIN` is a path.

### Errors

- `OracleException.Number` is the ORA number, whatever the message language.  Messages carry an `https://docs.oracle.com/error-help/db/ora-NNNNN/` link unless `SuppressErrorURL` is set.
- ORA-01017: bad password; no user named.
- ORA-50201: port refused, unknown service or bad descriptor; generic.
- **ORA-12154: unknown host or alias, and the message quotes the whole `Data Source`**: "Cannot find alias nosuchhost.invalid:1521/FREEPDB1 in DataSources, , EZConnect".
- ORA-50071, on an unmapped object type, quotes `dataSource='LOCALHOST:<port>/FREEPDB1'`.
- So connection errors need fixed describer texts for each number, as the other engines have.
- SQL errors seen: ORA-00904 (invalid identifier, names the column), ORA-00942 (names `"APP"."NOSUCH"`), ORA-00900, ORA-00903, ORA-00907, ORA-00918, ORA-00932, ORA-00936, ORA-03405, ORA-03048, ORA-28193, ORA-62565, ORA-32034.

### Driver logging

ODP.NET has trace files (`OracleConfiguration.TraceFileLocation`, `TraceLevel`) and OpenTelemetry (`OpenTelemetryTracing`, `DatabaseOpenTelemetryTracing`).  An allowlist like [`SqlClientRunListener`](../../../src/SqlSource.Tool/Describing/SqlServer/SqlClientRunListener.cs) would key on its `DiagnosticSource` or `ActivitySource` names (read, not tested).

## Generator side

- **Types.**  `OracleConnection`, `OracleCommand`, `OracleParameter` and `OracleDataReader` in `Oracle.ManagedDataAccess.Client`, with provider types in `Oracle.ManagedDataAccess.Types`.  `ConnectionTypeText` in [`DatabaseEngineExtensions`](../../../src/SqlSource/Generation/Methods/DatabaseEngineExtensions.cs) would be `global::Oracle.ManagedDataAccess.Client.OracleConnection`, and `DriverEngineOf` in [`ConnectionResolver.Resolving.cs`](../../../src/SqlSource/Generation/Repositories/ConnectionResolver.Resolving.cs) would key on `Oracle.ManagedDataAccess.`.
- **No `DbBatch`** (verified): `CanCreateBatch` is `false` on 3.21.240, 23.4.0, 23.6.0, 23.9.1, 23.26.0 and 23.26.401, `CreateBatch()` throws `NotSupportedException`, and there is no public batch type.  Collection methods, which [`BatchWriter`](../../../src/SqlSource/Generation/Emitting/QueryMethods/CollectionMethods/BatchWriter.cs) writes over `DbBatch`, need another strategy:
  - one command per item;
  - ODP array binding (`ArrayBindCount`; verified: three rows in one `INSERT`), which covers DML with scalar binds only, and reports the failed row through the row indexes of `OracleException.Errors` (read);
  - or a refusal.
- **Binding.**  Generated code casts to `OracleCommand` to set `BindByName = true`, as the SQL Server binder casts to `SqlParameter`, and binds an `OracleParameter` with its `OracleDbType` and its `Size`, `Precision` and `Scale` from the sidecar.  Binding by value without a type, as [`ParameterBinder`](../../../src/SqlSource/Generation/Emitting/ParameterBinder.cs)'s `AppendByValue` does, works for simple types, but `string.Empty` becomes `NULL`, and an untyped bind defaults to `VARCHAR2`, which changes comparisons with `NUMBER` columns by implicit conversion (inferred).  Output parameters return provider types (`OracleDecimal`).
- **Reading.**  Typed getters, not `GetFieldValue<T>`, and the overflow of unconstrained `NUMBER` ([column types](#column-types)).
- **Synchronous and asynchronous.**
  - Real async from 23.x only (verified): on 23.4.0, 23.6.0 and 23.26.401, `ExecuteNonQueryAsync` around `dbms_session.sleep(2)` returned an incomplete task after 22-27 ms.
  - On 3.21.240 it is synchronous: the task came back complete after 2,019 ms.
  - The 23ai documentation says ODP.NET Core supports the task-based pattern from version 23 and works with Database 19c and later (read).  Pipelining needs a 23ai server (read).
- **Driver floor** (inferred from the verified behaviour):
  - 23.x is the sensible floor: real async and `BOOLEAN`.
  - 23.9.1 is needed for `VECTOR`.
  - A driver probe gates the `BOOLEAN` and `VECTOR` rows, as `NpgsqlProbe` gates Npgsql 8 and 10.
  - The package targets netstandard2.1, net6.0 and net8.0.  23.26.401 depends on `System.Text.Json` 10.0.9, `System.Formats.Asn1` 10.0.13 and others, and the oldest-driver project must check those still resolve.  Its nuget.org readme notes a breaking change in decimal and float conversion on .NET 11 (read, not tested).
- **Licence.**  `Oracle.ManagedDataAccess.Core` is fully managed, with no Instant Client.  Its `LICENSE.txt` is the "Oracle Free Distribution, Hosting, and Use Terms and Conditions", which allows redistributing the unmodified programs with a copy of the licence, no extra fee, no notice removed and no reverse engineering.  So the tool may ship it with its licence file in the package or its third-party notices (read).  It is not an OSI licence, which matters to some users and distributions.  The database in CI runs under the Oracle Free Use terms, which allow development and testing; that the 26ai Free text matches the 21c XE terms word for word was not checked.
- **Execution capabilities to audit** for `ExecutionCapabilityRules.Of` (inferred, to verify when implementing): autocommit outside a transaction (verified); the implicit commit of DDL; errors in later implicit result sets; whether a failed array-bind row is identified; the statement cache (`StatementCacheSize`) holding cursors across pool reuse.
- **List limits** for [`ListWriter.LimitOf`](../../../src/SqlSource/Generation/Emitting/QueryMethods/Lists/ListWriter.cs) and `ListNames`: 65,535 binds (verified), 1,000 items per `IN` list before 23ai (read), 128-byte bind names (verified).

## Difficulty and risks

Estimates, inferred, in source lines.  The describer is counted as SQL Server's 9,696 lines are: the files of its describer folder, 4,259 lines outside `Proofs/` and 5,437 in it, without renaming, the parser or the generator.

The describer:

| Part | SQL Server today | Oracle, minimal | Oracle, parity | Why |
|----|----|----|----|----|
| Core: session, calls, live text, errors, connection, types, safety | About 4.3k, parameter typing and origins included, since the server gives both | About 4-5k | About 4-5k | `DBMS_SQL` block, read-only session, wrapper, `EXPLAIN` classifier, declared-type check, fixed error texts |
| Parameter typing | In the core: `sp_describe_undeclared_parameters` | 0: every parameter declared | About 2-3k | A reader of parameter contexts; Oracle infers nothing |
| Column origin and table match | In the core: browse mode | 0: no table match | About 1.5-2k | A reader, plus the synonym and view catalog; no origin from the server |
| Nullability proofs | About 5.4k (`Proofs/`) | 0: the server's flag as it is | About 3-5k | Every expression over-reported; the empty-string and `\|\|` rules |
| **Total** | **9.7k** | **About 4-5k** | **About 10.5-15k** | |

Beside the describer:

| Part | SQL Server today | Oracle | Why |
|----|----|----|----|
| Renaming | About 1.8k | About 2k | Upper-case folding, a large built-in vocabulary |
| Parser and templater `:name` | – | About 0.5-1k, plus the corpus | Prefix rule, list-expansion audit, Python port of the rules |
| Generator: type map, ODP probe, binder, read expressions, `RETURNING` output parameters, collections without `DbBatch` | About 2.5k specific to the engine | About 3-4k | Strict `GetFieldValue<T>`, `BindByName`, decimal overflow, array binding |
| Tests | – | Not estimated | Fixtures, realistic corpus, canaries, end-to-end, oldest driver, golden files, as [testing](#testing) lists |

So the describer alone is about 4-5k lines for the minimum and about 10.5-15k for parity, against SQL Server's 9.7k; parity is larger because parameter typing, origin and proofs all fall on the client.  Renaming, the parser change and the generator, about 5.5-7k together, come on top of either.

Hardest problems:

1. Keeping user text from running, with a guard that exists only on 23ai and SQL macros that run at parse.
2. Parameter types without help from the server.
3. Usable nullability for computed columns, under Oracle's empty-string rules, and answers that depend on whether the text is wrapped.
4. Unconstrained `NUMBER` against `System.Decimal`.
5. Collection methods without `DbBatch`.

## Decisions to make first

1. **Server floor.**  23ai, testable and guarded by a read-only session, or 19c, the market, untestable here and guarded by the wrapper and the lexer alone.
2. **Parameter prefix.**  `:name` in the `oracle` dialect, native but a change for existing `oracle` files that touches the lexer, the templater and renaming; or `@name` rewritten by the generator, which keeps the collision with database links.
3. **Parameter typing.**  Require `-- param:` for every parameter in a first release, small and safe, or build a reader of parameter contexts.
4. **`NUMBER` mapping.**  `decimal` with a documented overflow, `OracleDecimal`, or `double` for unconstrained numbers and expressions.  The choice decides how `COUNT(*)` reads: likely `long`, with a proof that it is an integer count (inferred).
5. **Driver types in generated code.**  They are needed for `BindByName`, output parameters and typed getters, so generated code compiles only with `Oracle.ManagedDataAccess.Core` referenced.
6. **Collection methods.**  One command per item, array binding, or not offered.
7. **Default schema.**  The connecting user, per connection, rather than a constant.
8. **How DML is validated.**  The read-only session refuses DML at parse, so either DML is checked only by `EXPLAIN PLAN`'s classification in the read-only session, which gives the kind of statement and its errors but no `DBMS_SQL` parse, or it is parsed by `DBMS_SQL` in a second step outside read-only, which gives up the read-only guard for that step and leaves the lexer and `EXPLAIN`'s classification as its only guards.
9. **Queries the wrapper refuses.**  Refuse `FOR UPDATE`, or describe such a text unwrapped, which brings back the wrong not-null under `ROLLUP` and `CUBE` and so needs a gate over those words for that path alone.

## Sources

- Oracle `READ_ONLY` parameter (23ai): https://docs.oracle.com/en/database/oracle/oracle-database/23/refrn/READ_ONLY.html
- Read-only users and sessions: https://blogs.oracle.com/css-delivery/read-only-at-the-right-scope-pdbs-users-and-sessions-in-oracle-database-26ai/ ; https://www.oracle-base.com/articles/23/read-only-pdb-users-23 ; https://dev.to/vahidusefzadeh/the-read-only-session-in-oracle-23ai-367h
- ORA-28193: https://docs.oracle.com/en/error-help/db/dia-28193/
- `DBMS_SQL`, DDL run at parse: https://docs.oracle.com/en/database/oracle/oracle-database/21/arpls/DBMS_SQL.html ; https://docs.oracle.com/en/database/oracle/oracle-database/19/arpls/DBMS_SQL.html ; https://docs.oracle.com/cd/A91202_01/901_doc/appdev.901/a89852/dbms_sq3.htm
- ORA-01795 and the claim that 23ai raised the list limit: https://docs.oracle.com/en/error-help/db/ora-01795/ ; https://dzone.com/articles/workarounds-for-oracle-restrictions
- ODP.NET async and pipelining: https://docs.oracle.com/en/database/oracle/oracle-database/23/odpnt/featAsyncPipelining.html ; https://docs.oracle.com/en/database/oracle/oracle-database/23/odpnt/CommandExecuteReaderAsync1.html ; https://medium.com/oracledevs/announcing-odp-net-23ai-new-async-opentelemetry-ai-vector-search-support-and-more-2afa9fa4192e
- ODP.NET documentation: https://docs.oracle.com/en/database/oracle/oracle-database/26/odpnt/index.html
- `Oracle.ManagedDataAccess.Core` 23.26.401, its readme and `LICENSE.txt`: https://www.nuget.org/packages/Oracle.ManagedDataAccess.Core/23.26.401 ; versions: https://api.nuget.org/v3-flatcontainer/oracle.manageddataaccess.core/index.json
- Images: https://hub.docker.com/r/gvenzl/oracle-free ; https://github.com/gvenzl/oci-oracle-free ; https://github.com/gvenzl/oci-oracle-xe (XE not on ARM) ; https://container-registry.oracle.com (repository `database/free`)
- Oracle Free limits: https://docs.oracle.com/en/database/oracle/oracle-database/26/xeinw/licensing-restrictions.html
- Oracle Free Use terms: https://www.oracle.com/downloads/licenses/oracle-free-license.html ; XE under them: https://docs.oracle.com/en/database/oracle/oracle-database/21/dblic/Licensing-Information.html
- Testcontainers Oracle builder: https://github.com/testcontainers/testcontainers-dotnet/blob/develop/src/Testcontainers.Oracle/OracleBuilder.cs

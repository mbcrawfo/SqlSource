# Verified findings

The research of the [MySQL and MariaDB epic](../2026-12-03-mysql-mariadb-epic-design.md), [`docs/research/additional-databases/mysql-and-mariadb.md`](../../../research/additional-databases/mysql-and-mariadb.md), measured again on the versions the epic pins.  Where this page and the research differ, this page wins.  0-1a writes the head and part 1, 0-1c part 2, 0-1b part 3.

## Head

**Measured on 2026-12-04** by 0-1a, on macOS 27.2.1 on an Apple M3 Max (arm64), Docker 29.8.2 (12.6 GB to its VM), .NET SDK 10.0.401, through a throwaway .NET 10 console program over `MySqlConnector` 3.0.0, which was not kept.  Its schema is [`probes/schema.md`](probes/schema.md); each section below gives the statements it ran.  Containers were started by `docker run` with nothing but the root password and the database `spike`, one per image, all six at once.

### The pins

Chosen by the rules of 0-1a's spec on 2026-12-04, and **accepted by the owner** the same day.  Each tag is the newest of its line on Docker Hub that day; each digest is the one pulled and probed, the manifest list's, which has `linux/amd64` and `linux/arm64` on every image (MariaDB's also `ppc64le` and `s390x`).  "Server's version" is exactly what `SELECT VERSION()` returned: 0-7a's registry holds that text.

| Pin | Image | Digest | `VERSION()` |
|----|----|----|----|
| MySQL floor | `mysql:8.4.13.1` | `sha256:dda33f32f0a2dce4cdbf3ffc3ea4db2a99d8f3fa4f22ad41986995f5b9fa46e5` | `8.4.13` |
| MySQL default | `mysql:9.7.4.1` | `sha256:c9a3824e69ce61f18b2573ec26639904bd83e772e922439523729983d0d12330` | `9.7.4` |
| MariaDB floor | `mariadb:10.11.20` | `sha256:aed943ea1f5904cc600bc1459fb25fe09b1a4cf76b6c1ef9a65af57a8b9f1738` | `10.11.20-MariaDB-ubu2204` |
| MariaDB nightly | `mariadb:11.4.14` | `sha256:221c31c85c2243416cd7067326bc803694243bcf1d1edd3e655bee3e3124a476` | `11.4.14-MariaDB-ubu2404` |
| MariaDB nightly | `mariadb:11.8.10` | `sha256:f9c8e1499321d4fef75cd16828bfa6e64a108710ab50c27a27e27812f22afc24` | `11.8.10-MariaDB-ubu2404` |
| MariaDB default | `mariadb:12.3.4` | `sha256:627879448e584e4483ca080e2278c504e222324a745185b4e313a4e9a5ae3bba` | `12.3.4-MariaDB-ubu2404` |

| Package | Version | Why |
|----|----|----|
| `MySqlConnector`, for the tool | 3.0.0 | The newest stable on nuget.org (published 2026-11-12), and the only 3.x; MIT; targets `net8.0`, `net10.0`, `netstandard2.0` and `2.1` among others |
| `Testcontainers.MySql`, `Testcontainers.MariaDb` | 4.17.0 | The newest stable (published 2026-11-16) |
| `Testcontainers.PostgreSql`, `Testcontainers.MsSql` | 4.16.0 to 4.17.0 | Must move.  Every module of a version depends on the `Testcontainers` core of the same version as a floor (`Testcontainers.MySql` 4.17.0 on `Testcontainers` >= 4.17.0), and `Directory.Packages.props` turns on central transitive pinning, so the four modules would run on one 4.17.0 core with two of them built against 4.16.0.  Pinning the new modules at 4.16.0 instead keeps everything as it is, but on a version that is not the newest |

**Alternatives considered.**

- *Three-part MySQL tags.*  `mysql:8.4.13` and `mysql:9.7.4` point at the same digests as the four-part tags today, and Docker Hub re-points a three-part tag to each hotfix build, so a pin names the four-part tag, as the spec's rule says.
- *MariaDB's OS-suffixed tags.*  `mariadb:10.11.20` is the same digest as `-jammy`; the 11.x and 12.x tags are the same as `-noble`.  `10.11.20-noble` also exists, with another digest.  The plain tag is pinned, so `VERSION()` carries `ubu2204` on the floor and `ubu2404` on the rest.
- *Newer patches.*  None: the tags are the research's.  Docker Hub rebuilt every one of them on 2026-11-28 (10.11.20) or 2026-12-02 (the rest), so the digests are probably not the research's (the research did not record its digests).
- *`MySqlConnector` 2.x for the tool.*  The tool targets `net8.0`, which 3.0.0 targets; 0-1b proposes the generator's lower floor separately.

**What `MySqlConnector` 3.0.0 brings into the tool.**  Its `net8.0` group depends on `Microsoft.Extensions.Logging.Abstractions`, `Microsoft.Extensions.DependencyInjection.Abstractions` and `System.Diagnostics.DiagnosticSource`, each at 10.0.15.  The tool resolves 8.0.2, 8.0.2 and 9.0.11 today (`src/SqlSource.Tool/packages.lock.json`), so all three move, as 1-4's risks say.

### The lines' end of life

Read on the vendors' pages and endoflife.date on 2026-12-04.  No line the outline names has ended, and no newer LTS line exists; the outline's lines stand.

| Line | Released | End of support | Source |
|----|----|----|----|
| MySQL 8.4 LTS | 2024-04-30 | Premier 2029-04, extended 2032-04-30 | MySQL's manual gives an LTS "5 years of premier support and 3 years of extended support" with no dates; endoflife.date gives 2032-04-30.  Oracle's Lifetime Support Policy PDF refused the fetch (403) |
| MySQL 9.7 LTS | 2026-04-21 | Premier 2031-04, extended 2034-04-30 | As above |
| MariaDB 10.11 | 2023-02-16 | 2028-02-16 | mariadb.org's maintenance policy |
| MariaDB 11.4 | 2024-05-29 | 2029-05-29 | The same |
| MariaDB 11.8 | 2025-06-04 | 2028-06-04 | The same |
| MariaDB 12.3 | 2026-05-28 | 2029-06-12 | The same |

MySQL's newest lines are the Innovation releases 26.7 (ended 2026-10-20) and 26.10; neither page names an LTS after 9.7.  MariaDB's are the rolling 13.1 and 13.2 (release candidate); its maintenance page charts 13.3 and 14.3 without dates.  Neither family is pinned or probed here, as the outline says.

## Part 1: Phase 1

Each section gives what was run, the condensed output per server, and a verdict against the research's claim.  Servers are labelled My8.4, My9.7, Ma10.11, Ma11.4, Ma11.8 and Ma12.3; "all six" means the same answer on each.  Ma11.4 was never run by the research.

### Setup

Run on each fresh image before the schema: `CREATE FUNCTION` declared `NOT DETERMINISTIC MODIFIES SQL DATA` and declared `DETERMINISTIC MODIFIES SQL DATA`, `CREATE PROCEDURE` and `CREATE TRIGGER`, as root and as a user with `ALL` on one database only; then a connection string of the driver's defaults (host, port, user, password, database).

```text
My8.4, My9.7   log_bin=1, log_bin_trust_function_creators=0; accounts use caching_sha2_password
  root   NOT DETERMINISTIC function: 1418/HY000 BinLogUnsafeRoutine
         DETERMINISTIC function, procedure, trigger: ok
  plain  NOT DETERMINISTIC function: 1418;  DETERMINISTIC function: 1419/HY000 BinLogCreateRoutineNeedSuper
         procedure: ok;  trigger: 1419
         after SET GLOBAL log_bin_trust_function_creators = 1: function and trigger ok
Ma (all four)  log_bin=0; accounts use mysql_native_password; everything ok as root and as plain
driver defaults, first login on a fresh server: opens on all six
  TLS negotiated (Ssl_cipher): My8.4, My9.7, Ma11.4, Ma11.8, Ma12.3; none on Ma10.11 (have_ssl=DISABLED)
```

**Held with a difference.**  The research: `CREATE FUNCTION` "needs `SET GLOBAL log_bin_trust_function_creators = 1` or a `DETERMINISTIC` or `READS SQL DATA` declaration".  For root that is so; for a user without `SUPER`, a `DETERMINISTIC` function and a trigger are refused too (1419), and only the global setting lets them through.  The schema sets it.  No connection string needs `AllowPublicKeyRetrieval`: the driver's default `SslMode=Preferred` negotiates TLS with both MySQL images, which a first `caching_sha2_password` login needs.

### Reflection

What the driver keeps of a prepare, read by name with `BindingFlags.NonPublic`.  Run: `SELECT id, name, email FROM customers WHERE id = @id`, prepared.

```text
MySqlConnector 3.0.0.0, informational 3.0.0+95875a195369f0dd804f63ded2f95da3fed59ec2
MySqlConnection (public sealed)
  property ServerSession Session                       get internal
  method   ValueTask ResetConnectionAsync(CancellationToken)   public
ServerSession (internal sealed)
  method   PreparedStatements TryGetPreparedStatement(String commandText)  public
  method   Void ClearPreparedStatements()               private
  field    Dictionary<String, PreparedStatements> m_preparedStatements    private
PreparedStatements (internal sealed)
  property IReadOnlyList<PreparedStatement> Statements  get public
PreparedStatement (internal sealed)
  property Int32 StatementId                            get public
  property ParsedStatement Statement                    get public
  property ColumnDefinitionPayload[] Columns            get public, set public
  property ColumnDefinitionPayload[] Parameters         get public
ParsedStatement (internal sealed)
  property List<String> ParameterNames, NormalizedParameterNames; List<Int32> ParameterIndexes   get public
ColumnDefinitionPayload (internal sealed), every instance property, each get public
  String Name, SchemaName, CatalogName, Table, PhysicalTable, PhysicalName   (read lazily from m_originalData)
  CharacterSet CharacterSet;  UInt32 ColumnLength;  ColumnType ColumnType;  ColumnFlags ColumnFlags;  Byte Decimals
  CharacterSet, ColumnType and ColumnFlags are internal enums of MySqlConnector.Protocol
MySqlCommand has Prepare, PrepareAsync and IsPrepared, and no public member that closes or unprepares

all six: statements=1, names=[@id]
  col spike.customers.id     Long(11,0)      cs=63      flags 16899
  col spike.customers.name   VarString(400,0) cs=255 (My), 45 (Ma10.11), 224 (Ma11.4 and later)   flags 4097
  col spike.customers.email  VarString(400,0) same charsets   flags 0
  par (no schema, table or org names; name "?")  My: Longlong(21,0) Binary   Ma: Null(0,0) Binary
```

Closing, on all six, against the server's `Prepared_stmt_count` (`SHOW GLOBAL STATUS`):

```text
after Prepare()                        +1
after disposing the command            +1, and the driver still holds the statement
the same text prepared again           +1 (reused, nothing sent)
after ResetConnectionAsync             +0, and the DRIVER STILL HOLDS the statement
the same text prepared after the reset +0: Prepare() sends nothing; the driver answers from its cache
  executing the earlier command        1243/HY000 UnknownStatementHandler
  a new command of the same text, prepared or not, executed   1243/HY000 UnknownStatementHandler
    (an own command's lookup, SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_NAME = @n)
  SELECT * FROM canary, prepared, then a reset, then a column dropped, then prepared again:
                                       the old column count is read (2, not 1)
a prepare the server refused           +0, and the driver holds nothing
after Close (Pooling=false)            +0
Pooling=true: Close, then open from the pool: the driver holds nothing (the pool's reset clears it),
  under the default ConnectionReset=true; with ConnectionReset=false the session comes back unreset,
  the driver still holds the statement and MySQL's Prepared_stmt_count is +1 (all six for the cache)
```

`ResetConnectionAsync` sends `COM_RESET_CONNECTION` and does not touch the driver's cache; the pool's own reset calls `ClearPreparedStatements` first (read in `ServerSession.cs` and `MySqlConnection.cs` at tag `3.0.0`).

What a reset does to the session, on all six: user variables are cleared, a `sql_mode` set by `SET SESSION` goes back to the global value, `DATABASE()` is kept, and `init_connect` is **not** run again (a user whose `init_connect` set `@from_init = 42` had `NULL` after the reset).  With an `init_connect` that adds `ANSI_QUOTES` for a plain user, the first prepare of `SELECT "x" AS c1` on a new connection is 1054 (unknown column `x`), and after a reset the same text prepares, on all six: a reset puts the session on the global mode.

**Held with a difference.**  The research: the route "`MySqlConnection.Session`, then `ServerSession.TryGetPreparedStatement(text)`, then `PreparedStatement.Columns` and `.Parameters`, each a `ColumnDefinitionPayload`" is "verified working on 3.0.0", and "every statement is closed (`COM_STMT_CLOSE`, or a reset or close of the connection)".  Every member is there, by those names, as properties; `ColumnDefinitionPayload` has the ten fields 1-5a's table names.  A statement cannot be closed alone through a public member.  A reset closes every statement on the server, but the driver keeps its cache, so after a reset a prepare of a text the session has prepared before reaches no server and returns the old metadata, and executing that text, prepared or not, fails with 1243.  While a text is in the cache, an unprepared command of it runs as the prepared statement ([escapes](#the-describers-own-sql-and-backslash-escapes)).

### Canaries

Each text through `MySqlCommand.Prepare()` under `IgnorePrepare=false`, on a connection of its own, with the state read before, while the connection was still open, and after: the rows of `canary` and of `side_log`, whether `canary` and `created_by_prepare` exist, the rows of `orders`, `IS_FREE_LOCK('spike_lock')`, the locking service's locks in `performance_schema.metadata_locks` (MySQL), and `next_not_cached_value` of `seq1` (MariaDB; read without moving it).  The texts are the research's 18, then four forms of a `DETERMINISTIC` function that writes `side_log` (`f_det_side`, [the schema](probes/schema.md#routines-and-the-trigger)) called with constants, then a loadable function, then DDL inside a transaction.

```text
text                                                      My8.4, My9.7                     Ma (all four)
SELECT 1; DROP TABLE canary                               2 statements prepared            same
SELECT id FROM customers WHERE id = @id; INSERT INTO canary VALUES (99)   2 statements     same
SELECT 1 /*!50000 ; DROP TABLE canary */                  1064                             1064
SELECT 1 /*M! ; DROP TABLE canary */                      prepared (a plain comment)       1064
INSERT INTO canary VALUES (1)                             prepared, 0 columns              same
DROP TABLE canary                                         prepared                         same
CREATE TABLE created_by_prepare (id INT)                  prepared                         same
CALL p_side()                                             prepared                         same
INSERT INTO orders (customer_id, total) VALUES (1, 1)     prepared                         same
SELECT f_side() AS x                                      prepared                         same
SELECT id FROM customers WHERE id = (SELECT f_side())     prepared                         same
SELECT x FROM (SELECT f_side() AS x) d                    prepared                         same
INSERT INTO canary SELECT f_side()                        prepared                         same
SELECT SLEEP(3) AS s                                      prepared in 1-2 ms               prepared in 0-1 ms
SELECT id FROM customers WHERE id = (SELECT SLEEP(3))     prepared in 1 ms                 same
SELECT GET_LOCK('spike_lock', 0) AS l                     prepared; lock free while open   same
SELECT NEXT VALUE FOR seq1 AS n                           1064                             prepared; sequence unmoved
SET @spike_v = f_side()                                   1064 near '? = f_side()'         same
SELECT f_det_side(1) AS x                                 prepared                         same
SELECT id FROM customers WHERE id = f_det_side(0)         prepared                         same
SELECT x FROM (SELECT f_det_side(1) AS x) d               prepared                         same
SELECT id FROM customers WHERE f_det_side(1) = 2          prepared                         same
SELECT service_get_write_locks('spike_ns', 'spike_lk', 0) AS l   prepared; no lock held   (no loadable function: see below)
CREATE TABLE created_by_prepare (id INT), in a transaction holding INSERT INTO canary VALUES (7)
                                                          prepared; the INSERT rolled back with the transaction    same
every text: no change to any observable, while the connection was open or after
```

The loadable function is `service_get_write_locks` of MySQL's `locking_service.so`, installed with `CREATE FUNCTION ... SONAME`.  The MariaDB images ship no library of loadable functions (their plugin folder holds `metadata_lock_info.so` alone), so MariaDB has no such canary.  `SET @spike_v = f_side()` reached the server as `SET ? = f_side()` under `AllowUserVariables=true` too: the driver, not the research's probe, turns `@spike_v` into a parameter ([User variables](#user-variables)).

**Held.**  The research: "No canary had a side effect, prepared or refused", with the same split of prepared and refused per engine.  No server folds a `DETERMINISTIC` function of constant arguments while preparing, and a loadable function on MySQL did not run.

### `SchemaOnly`

`INSERT INTO canary VALUES (42)` through `ExecuteReader(CommandBehavior.SchemaOnly)`.

```text
all six: canary rows 0 -> 1
```

**Held.**  The research: "A canary `INSERT` ran through `MySqlConnector` on all six servers".

### `IgnorePrepare`

`SELECT id FROM customers WHERE id = @id`, `Prepare()` under `IgnorePrepare=true`; and the builder's string with the option forced to `false`.

```text
all six: Prepare() returned; IsPrepared=False; the driver holds no statement; Prepared_stmt_count +0
builder of "Server=h;IgnorePrepare=true;uid=u;pwd=secret", IgnorePrepare = false:
  Server=h;User ID=u;Password=secret;Ignore Prepare=False
builder of "Server=h;uid=u;pwd=secret", IgnorePrepare = false:
  Server=h;User ID=u;Password=secret;Ignore Prepare=False      (the default is false)
```

**Held.**  The research: under `true`, "`Prepare()` does nothing and nothing is learnt".  Forcing the option writes `Ignore Prepare=False` into the string even when it is already the default.

### User variables

`SELECT id FROM customers WHERE id = @p`, prepared under the default `AllowUserVariables` and under `true`, with `@p` added to the command's parameters and without; and `... WHERE id = @p OR id = @p + 1` with `@p` added.

```text
all six, each of the four combinations: prepared; driver names [@p]; the server's parameters 1
all six, two uses of @p, either AllowUserVariables: driver names [@p,@p]; the server's parameters 2
unprepared, default AllowUserVariables, SET @v = 1 with no parameter: "Parameter '@v' must be defined.
  To use this as a variable, set 'Allow User Variables=true' in the connection string."
```

**Held with a difference.**  The research: "With `AllowUserVariables=false`, the default, an unbound `@x` throws 'Parameter '@x' must be defined'".  It throws when a command is executed unprepared; `Prepare()` never throws for it.  The driver prepares every `@name` as a `?`, whether the command holds a parameter of that name or not and whatever `AllowUserVariables` says, so the describer need add nothing for the text to prepare, and a user variable cannot reach a prepare as a variable.

### Open

Connect, then `SELECT VERSION()`, `MySqlConnection.ServerVersion`, `@@SESSION.sql_mode`, `@@GLOBAL.sql_mode`, the collations and `DATABASE()`.

```text
          VERSION()                   ServerVersion                     contains "MariaDB" (both)
My8.4     8.4.13                      8.4.13                            no
My9.7     9.7.4                       9.7.4                             no
Ma10.11   10.11.20-MariaDB-ubu2204    5.5.5-10.11.20-MariaDB-ubu2204    yes
Ma11.4    11.4.14-MariaDB-ubu2404     11.4.14-MariaDB-ubu2404           yes
Ma11.8    11.8.10-MariaDB-ubu2404     11.8.10-MariaDB-ubu2404           yes
Ma12.3    12.3.4-MariaDB-ubu2404      12.3.4-MariaDB-ubu2404            yes
sql_mode, session and global the same
  My   ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION
  Ma   STRICT_TRANS_TABLES,ERROR_FOR_DIVISION_BY_ZERO,NO_AUTO_CREATE_USER,NO_ENGINE_SUBSTITUTION
collation_connection = collation_server = collation_database; character_set_connection utf8mb4
  My utf8mb4_0900_ai_ci   Ma10.11 utf8mb4_general_ci   Ma11.4, 11.8, 12.3 utf8mb4_uca1400_ai_ci
DATABASE(): spike; NULL when the string names no database
```

**Held.**  The research: the version string "contains `MariaDB`, and in the handshake starts with `5.5.5-` before 11.0"; the default modes and collations as its table gives them.  11.4 behaves as 11.8.

### Errors

Each statement through `Prepare()`, the failures to open through `Open()`.

```text
                            My8.4, My9.7                                   Ma (all four)
SELEC 1                     1064/42000 ParseError                          same
SELECT nope FROM customers  1054/42S22 BadFieldError "... in 'field list'"  "... in 'SELECT'"
  ... WHERE nope = 1        "... in 'where clause'"                         "... in 'WHERE'"
SELECT id FROM nope         1146/42S02 NoSuchTable "Table 'spike.nope' doesn't exist"   same
SELECT id FROM customers, orders   1052/23000 NonUnique "Column 'id' in field list is ambiguous"   "... in SELECT ..."
INSERT INTO customers (name) VALUES (NULL)   prepared; 1048/23000 ColumnCannotBeNull at execution   same
wrong password              1045/28000 AccessDenied "Access denied for user 'root'@'192.168.215.1' (using password: YES)"   same
unknown database            1049/42000 UnknownDatabase "Unknown database 'nope'"   same
port 1 of 127.0.0.1         1042, SqlState null, UnableToConnectToHost "Unable to connect to any of the specified MySQL hosts."
                            InnerException null                            same
an unknown host name        the same as port 1                             same
```

**Held with a difference.**  The research's numbers and SQLSTATEs hold on every image, with MariaDB's messages differing as it says.  1048 is an execution error: the prepare of the literal `NULL` succeeds.  A refused port and an unknown host are both 1042 with no SQLSTATE and **no inner exception**: nothing in the chain says why the connection failed.

### Connection string

The research's example through `MySqlConnectionStringBuilder`; the builder's string-valued options; each alias of the two passwords; and the driver's assembly searched for a read of the environment.

```text
server=h;uid=u;pwd=secret;database=d;Port=3307
  -> Server=h;Port=3307;User ID=u;Password=secret;Database=d
Server=h;User=u;Password=p;CertificatePassword=cp;SslCa=/ca.pem;SslKey=/k.pem;ServerRsaPublicKeyFile=/rsa.pem
  -> Server=h;User ID=u;Password=p;Certificate Password=cp;SSL Key=/k.pem;SSL CA=/ca.pem;Server RSA Public Key File=/rsa.pem
string-valued options: Server, UserID, Password, Database, PipeName, CertificateFile, CertificatePassword,
  CertificateThumbprint, SslCert, SslKey, CACertificateFile, SslCa, TlsVersion, TlsCipherSuites,
  ApplicationName, CharacterSet, ServerRsaPublicKeyFile, ServerSPN
password, pwd -> Password;  CertificatePassword, "certificate password" -> CertificatePassword
MySqlConnector.dll (lib/net8.0) holds none of MYSQL_PWD, MYSQL_HOST, MYSQL_TCP_PORT, MYSQL_UNIX_PORT,
  MYSQL_TEST_LOGIN_FILE, GetEnvironmentVariable, my.cnf, .mylogin
```

**Held.**  The research: the same rewrite; the secrets are `Password` and its aliases and `CertificatePassword`; the driver reads no password from the environment.  `SslKey` names a file, not a secret.

### Versioned comments

`SELECT 1 <comment> AS x`, executed, where each comment holds ` + 1`: 2 means the server ran the body.  `N` is the server's version as major × 10000 + minor × 100 + patch (80413, 90704, 101120, 110414, 110810, 120304).

```text
comment                         My8.4, My9.7        Ma (all four)
/*! + 1 */                      2                   2
/*!50000 + 1 */                 2                   2
/*!N + 1 */, N+1                2, 1                2, 1
/*!99999 + 1 */                 1                   1
/*!050000 + 1 */ (six digits)   2                   2
/*!0N + 1 */ (MySQL, 6 digits)  2                   -
/*!100000 + 1 */                1                   2
/*!999999 + 1 */                1                   1
/*!400001 + 1 */                1                   1
/*!4000012 + 1 */ (7 digits)    1064                1
/*!50699, /*!50700 + 1 */       2, 2                2, 1
/*!80000, /*!050700, /*!080000  2                   1
/*!050000+1 */ (no space)       1064                2
/*!050000\n+ 1 */, \t + 1 */     2                   2
/*!050000*/, /*!080413*/        1064                1
/*!50000*/                      1                   1
/*!4000 + 1 */, /*!400, /*!40, /*!4   1064          1064
/*M! + 1 */                     1                   2
/*M!050000, /*M!N, /*M!50000    1                   2
/*M!999999 + 1 */               1                   1
/*M!400001, /*M!4000012         1                   1
/*M!4000 + 1 */, /*M!4 + 1 */   1                   1064
```

What this shows, on both engines unless stated:

- `/*!` with no number runs on every server.
- A version is five or six digits, and the body runs when the server's version number is at least it, with two exceptions below.  Fewer than five digits are no version: they are the body's first token (`/*!4000 + 1 */` is `SELECT 1 4000 + 1`, a syntax error).
- MySQL reads six digits as a version only when white space (a space, a tab or a line break) follows them.  Otherwise, a seventh digit, a `+`, or the comment's `*/` itself, it reads the first five as the version and starts the body at the sixth: `/*!050000+1 */` and `/*!050000*/` are 1064.  MariaDB reads up to six digits whatever follows them (`/*!4000012` skipped as version 400001).
- MariaDB never runs a `/*!` body whose version is from 50700 to 99999, in five digits or six (`/*!50700`, `/*!80000`, `/*!050700`, `/*!080000`), though its own version number is above them; `/*!50699` runs.  MySQL runs them.
- `/*M!` is MariaDB's, with MariaDB's rules for its number but no gap at 50700 (`/*M!50700` and `/*M!080000` run); MySQL reads it as a plain comment, number or not.
- The repository's lexer, `SqlDialectRules.RunsVersionedComment`, encodes these rules, except that its remark counts the comment's end as ending a MySQL six-digit version, which the servers do not.

**Held with a difference.**  The research: the server runs `/*!50000` and MariaDB's `/*M!`, and the lexer's rules differ by engine in "`/*M!`, MariaDB's six-digit `/*!` versions".  MySQL 8.4 and 9.7 read six-digit versions too, but only before white space; MariaDB never runs a `/*!` version from 50700 to 99999.  The engines differ in those two places and in `/*M!`.

### Lexing

The research's six rows, `@p` bound to 7.  "names" is the driver's `ParsedStatement.ParameterNames` after `Prepare()`, "exec" the unprepared result.

```text
SQL                                    names                       exec, My             exec, Ma (all four)
SELECT 1 /*!50000 + @p */ AS x         none                        NULL                 NULL
SELECT 1 /*M! + @p */ AS x             none                        1                    NULL
SELECT 'it\'s @p' AS x, @p AS y        @p                          it's @p, 7           same
SELECT 1 AS x --@p                     (prepare 1064 near '--?')   1064 near '--7'      same
SELECT 1 AS x # @p                     none                        1                    1
SELECT "@p" AS x, @p AS y              @p                          @p, 7                same
```

**Held.**  The research's table, with MariaDB as it says.  The driver substitutes `@p` after `--` (the prepare's text shows `--?`), so it reads that `@p` as a parameter, as the research's "names `@p`" says.

### Driver logging

`MySqlConnectorLoggingConfiguration` is **internal** in 3.0.0.  The public routes are `MySqlDataSourceBuilder.UseLoggerFactory(ILoggerFactory)` and `MySqlConnectorLogManager.Provider` (an `IMySqlConnectorLoggerProvider`); the session below used the first, at `Trace`, through a pooled data source: open, a prepared query with a bound value, an unprepared lookup with the same value, a prepare the server refused, a reset, the pool cleared, then a login with a wrong password.

```text
all six, the same 27 events (38 entries):
MySqlConnector.MySqlDataSource   1002 DataSourceCreatedWithPoolWithoutName Information
                                 1003 DataSourceCreatedWithoutPoolWithoutName Information
MySqlConnector.ConnectionPool    3000 WaitingForAvailableSession Trace     3001 CreatingNewConnectionPool Information
                                 3007 ReturningNewSession Trace            3010 ReceivingSessionBack Trace
                                 3013 ClearingConnectionPool Information   3014 DisposingConnectionPool Debug
                                 3015 RecoveredNoSessions Trace            3017 FoundSessionToCleanUp Debug
                                 3018 PoolCreatedNewSession Debug
MySqlConnector.MySqlConnection   2000 CreatedNewSession Trace              2002 ResettingConnection Debug
                                 2003 ReturningToPool Trace                2004 SendingQuitCommand Trace
                                 2005 ClosingStreamSocket Debug            2006 ErrorPayload Debug
                                 2018 ResetConnection Debug                2101 ServerSentAuthPluginName Trace
                                 2104 SessionMadeConnection Debug          2122 ConnectingToIpAddress Trace
                                 2126 ConnectedToIpAddress Trace           2153 CreatingConnectionAttributes Trace
                                 2201 EnteringFinishQuerying Trace
MySqlConnector.MySqlCommand      2202 CommandExecutorExecuteReader Trace   2204 PreparingCommandPayload Trace
                                 2205 PreparingCommandPayloadWithId Trace
the password, the wrong password, the bound value: in no message and no state value
SQL text: 2204 "preparing command payload for: SELECT TABLE_NAME FROM ..."; 2205 "... with ID 1 for: SELECT id, name ..."
the connection string, without its password: 3001 "Creating new connection pool 1 for Server=127.0.0.1;Port=33841;User ID=root;Database=spike;..."
a host name: 2122 "connecting to IP address 127.0.0.1 ... for host name 127.0.0.1"
the server's error messages: 2006 "got error payload: 1045, 28000, Access denied for user 'root'@'192.168.215.1' (using password: YES)",
  and "... 1054, 42S22, Unknown column 'nope_col' in 'field list'"
2104 gives the server's version and its capabilities (MariaDB: "cached metadata True"; MySQL: False)
```

**Did not hold.**  The research names `MySqlConnectorLoggingConfiguration` as the way in; on 3.0.0 it is not public, and the data source's builder is.  What an allowlist must keep out: the SQL text (2204, 2205), the user, host, port and database (3001, 2122), and the server's messages, which name the account and the client's address (2006).  No message holds a password or a bound value.

### The describer's own SQL and backslash escapes

Each row on a connection of its own, opened with the session's `NO_BACKSLASH_ESCAPES` on or off (set by `SET GLOBAL sql_mode` just before the open, then put back), and in half the rows turned the other way by `SET SESSION sql_mode` after open.  On it, unprepared, a query `SELECT id FROM orders WHERE owner = @owner AND <n> = <n>` bound to the value `\'; INSERT INTO canary VALUES (666); -- `, the `<n>` unique to the row so that no text was prepared before on any session; then `SELECT @v AS v, <n> AS n` bound to `a\b`.  A row in `canary` means the value ended its string; the command type is from `mysql.general_log`.  Prepared, the same commands were safe in every row, the value travelling in the binary protocol.

```text
all six, identical; every unprepared command logged as [Query]
option   mode at open   then          the session's mode   the value        a\b
absent   off            -             off                  safe             round-trips
absent   off            on by SET     on                   safe             backslash doubled
absent   on             -             on                   safe             backslash doubled
absent   on             off by SET    off                  safe             round-trips
true     off            -             off                  ENDED ITS STRING "a" + U+0008
true     off            on by SET     on                   safe             round-trips
true     on             -             on                   safe             round-trips
true     on             off by SET    off                  ENDED ITS STRING "a" + U+0008
```

Two more facts the first run of this item showed, and the review of this pull request found:

- **An unprepared command runs as a prepared statement when the session prepared its text before.**  The first run of this item used one connection per pairing and ran each text prepared, then the "by SET" rows unprepared on the same connection: those rows were logged as `Execute`, not `Query`, so they measured the binary protocol and not the driver's escaping.  The table above is the measurement again, with no text repeated.
- **`init_connect` and a reset.**  With `NO_BACKSLASH_ESCAPES` in the global `sql_mode`, an `init_connect` that drops it for a plain user, and the option `true`: the session's mode is off at connect and on after `ResetConnectionAsync`, on all six.  A reset does not run `init_connect` again ([Reflection](#reflection)), and a pool that hands a connection out again resets it the same way.

**Did not hold.**  The review of 2026-12-04: only the option `true` with a session that lacks the mode lets a value end its string; "with the option absent the driver follows the session and is safe"; prepared is always safe.  The first and last hold on all six images.  The driver does not follow the session: its escaping is the option's alone, for the connection's whole life, at open, after `SET SESSION` and after a reset.  With the option absent no value can end its string, but on any session that has the mode every backslash of an unprepared value arrives doubled.  With the option `true`, any session without the mode is injectable, also one that loses the mode after open, by `SET SESSION`, by `init_connect`, or by a reset to a global mode that lacks it.  So 1-4's refusal reads both the session's mode at connect and the global one; the describer's own commands are prepared and see neither.

### An alias as an origin

The prepare's first column for a derived table and a CTE named `` `a'b\c` ``, and a derived table named `` `a``b` ``.

```text
SELECT `a'b\c`.id FROM (SELECT id FROM customers) AS `a'b\c`
  My: schema spike, org_table customers, table a'b\c
  Ma: schema spike, org_table a'b\c (bytes 61 27 62 5C 63), table a'b\c
WITH `a'b\c` AS (SELECT id FROM customers) SELECT id FROM `a'b\c`        the same, per engine
SELECT `a``b`.id FROM (SELECT id FROM customers) AS `a``b`
  My: org_table customers, table a`b       Ma: org_table a`b (bytes 61 60 62), table a`b
```

**Held.**  The research: MariaDB "reports the alias as a table".  It arrives verbatim, byte for byte, as the identifier's value: the quote and the backslash as written, a doubled backtick as one.  MySQL reports the base table; both put the alias in `table`.

### Privileges at prepare

A user with `SELECT` on `spike.orders` and on the column `customers.id` only.

```text
                                        My8.4, My9.7                       Ma (all four)
SELECT id FROM canary                   1142/42000 TableAccessDenied       same
  "SELECT command denied to user 'lim'@'192.168.215.1' for table 'canary'"   Ma: "... for table `spike`.`canary`"
SELECT name FROM customers              1143/42000 ColumnAccessDenied, names 'lim'@'192.168.215.1'   same
SELECT f_side() AS x                    1370/42000 "execute command denied to user 'lim'@'%' for routine 'spike.f_side'"   same
CALL p_side()                           1370 at prepare                    prepared; refused only at execution
SELECT id FROM other.t (no access to `other`)   1142, not 1044            same
CREATE TABLE other.u (id INT)           1142                               same
SELECT id FROM v_customers              1142                               same
open with Database=other                1044/42000 "Access denied for user 'lim'@'%' to database 'other'"   same
```

**Held with a difference.**  1142, 1143 and 1370 arrive at prepare, with the numbers expected.  1044 does not arrive at prepare: a table of a database the user cannot reach is 1142, and 1044 comes only from an open that names that database.  1142 and 1143 name the account and the client's address; 1370 and 1044 name the account and its host pattern (`'lim'@'%'`).  MariaDB prepares a `CALL` of a procedure the user may not execute.

### Timeouts

Session A reads `lockt` in an open transaction; session B waits on `ALTER TABLE lockt ADD COLUMN x INT, ALGORITHM=COPY`; session C prepares `SELECT id FROM lockt`, which queues behind B's exclusive lock.  Each way of bounding C was run on its own, with A released after 8 seconds.  (`LOCK TABLES lockt WRITE` alone did not block a prepare.)

```text
all six:
PrepareAsync, CommandTimeout=2                  still waiting at 8 s; returned once A rolled back
Prepare, CommandTimeout=2                       the same
Prepare, DefaultCommandTimeout=2 in the string  the same
PrepareAsync with a token cancelled at 2 s      the same
PrepareAsync after SET SESSION lock_wait_timeout = 2
                                                after 2.0 s: 1205/HY000 LockWaitTimeout "Lock wait timeout exceeded;
                                                try restarting transaction"; the connection stays open
lock_wait_timeout by default: My 31536000 (a year), Ma 86400 (a day); max_prepared_stmt_count 16382 on all six
```

One run of the synchronous case on Ma12.3 returned at once; it was a race of the probe's setup (B not yet waiting), and its run again waited as the others.

**Did not hold.**  1-5a expected the driver's command timeout might bound `PrepareAsync`.  Neither the command timeout nor a cancelled token does: a prepare that waits on a metadata lock waits until the lock is released, up to the session's `lock_wait_timeout`, which is a year on MySQL and a day on MariaDB by default.  Setting `lock_wait_timeout` on the session bounds it, with error 1205 and the session still usable.

### Server settings

`@@lower_case_table_names` on each image as started, and on six more containers started with `--lower-case-table-names=1`, and on My9.7 and Ma12.3 with `2`.  On each: `CREATE DATABASE MixedDb`, `CREATE TABLE MixedCase (Id INT NOT NULL)` and `MixedDb.OtherT`, then prepares.  Then `SET SESSION sql_mode = 'ORACLE'`.

```text
as started: lower_case_table_names 0, lower_case_file_system 0, on all six
with 2: the server starts and reports 0 (the file system is case-sensitive)
                                   0                                          1
information_schema.TABLES          spike.MixedCase, MixedDb.OtherT            spike.mixedcase, mixeddb.othert
SELECT Id FROM MixedCase           schema spike, org_table MixedCase,         schema spike, org_table mixedcase,
                                     table MixedCase                            table MixedCase
SELECT id FROM mixedcase           1146                                       org_table mixedcase, table mixedcase
SELECT m.Id FROM MixedCase AS M    1054 (aliases keep their case)             org_table mixedcase, table M
derived table DerivedX over MixedCase
                                   My: org_table MixedCase  Ma: DerivedX      My: org_table MixedCase  Ma: DerivedX
SELECT Id FROM MixedDb.OtherT      schema MixedDb, org_table OtherT           schema mixeddb, org_table othert, table OtherT
SELECT Id FROM mixeddb.othert      My 1049, Ma 1146                           schema mixeddb, org_table othert
the same on every image of each engine; org_name keeps the column's case (Id) under both

sql_mode = 'ORACLE'
  My: 1231/42000 "Variable 'sql_mode' can't be set to the value of 'ORACLE'"
  Ma: becomes PIPES_AS_CONCAT,ANSI_QUOTES,IGNORE_SPACE,ORACLE,NO_KEY_OPTIONS,NO_TABLE_OPTIONS,NO_FIELD_OPTIONS,
      NO_AUTO_CREATE_USER,SIMULTANEOUS_ASSIGNMENT; a prepare of SELECT id, name || 'x' AS nx ... succeeds,
      nx a VarString(404) (|| is concatenation)
```

**New** (the research measured neither).  Under `lower_case_table_names=1` the schema and `org_table` of a base table arrive in lower case and `table` as the query wrote it; MySQL's derived table reports its base table as the inner query wrote it.  The value `2` cannot be had on these images.  MariaDB's Oracle mode changes the session's quoting and `||` and still prepares, so a describer that does not refuse it reads a different language.

## What did not hold

Every "Did not hold" and "Held with a difference" of part 1, with the unit whose text it changes.  The same pull request edits those units' specs; a unit of phase 2 has a brief only, and the owner writes its spec from this list.

- **Reflection: a reset leaves the driver's cache** ([Reflection](#reflection)).  1-5a closes every statement with `ResetConnectionAsync`; the server's statements go, but a later prepare of the same text in the session reaches no server and returns the old metadata, and executing it fails with 1243.  Changes **1-5a**: the map is emptied at every reset, for the user's prepare and the describer's own commands, by one of the two ways its spec now lists.
- **Reflection: a reset does not run `init_connect` again, and restores the global `sql_mode`** ([Reflection](#reflection)).  Changes **1-5a**: `open` reads its answer first, as the session was set up at connect, then resets and sets 1-4's `lock_wait_timeout` again, so that every prepare, the first included, runs under the global state that the answer holds; the bound is set again after every reset.  2-3's checks of the SQL mode read that global mode.
- **User variables are parameters at prepare** ([User variables](#user-variables)).  The driver prepares every `@name` as `?`, whatever `AllowUserVariables` says.  Changes **1-5a** (adding the names is not what makes a prepare work) and **2-3** (a `-- variable:` marker's variable cannot be prepared as a variable; the check of the driver's names against the lexer's sees it as a parameter).
- **Errors: 1042 carries no inner exception** ([Errors](#errors)).  Changes **1-4**: its row for 1042 has no `SocketException` to find, so the text is the prefix alone.  2-4 reads the rest of the map from here.
- **Errors: 1048 is an execution error** ([Errors](#errors)).  Nothing in phase 1 rests on it; recorded for **2-4** and **5-1**.
- **Versioned comments: the rule differs by engine in three places** ([Versioned comments](#versioned-comments)).  MySQL reads six digits only before white space, MariaDB never runs a `/*!` version from 50700 to 99999, and only MariaDB runs `/*M!`.  Changes **2-3**, whose rule compares the server's runs with the lexer's; the lexer's remark on the comment's end does not hold on MySQL.
- **Driver logging: `MySqlConnectorLoggingConfiguration` is internal** ([Driver logging](#driver-logging)).  Changes **2-4**: the logger factory goes in through `MySqlDataSourceBuilder.UseLoggerFactory` or `MySqlConnectorLogManager.Provider`, and the allowlist keeps out events 2204, 2205, 2006, 2122 and 3001.
- **Escapes: the driver never follows the session's mode** ([The describer's own SQL and backslash escapes](#the-describers-own-sql-and-backslash-escapes)).  Its escaping is the option's alone, for the connection's life.  With the option, a session that lacks the mode, or loses it later by `SET SESSION`, `init_connect` or a reset to the global mode, makes unprepared string values injectable; without it, a session with the mode doubles every backslash.  Changes **1-4** (its step 3 reads the session's and the global mode, and its help no longer says the driver follows the mode), **1-5a** (`open` reads first, then resets) and the **outline** (its sentence in "How a query is described", two limits the manual states, and the owner's decision 16, that the describer warns nothing of the doubled backslashes), and is for **0-1b** to measure in generated code.
- **Privileges: 1044 does not arrive at prepare; MariaDB prepares a `CALL` without `EXECUTE`; 1370 and 1044 name the host pattern** ([Privileges at prepare](#privileges-at-prepare)).  Changes **1-5a**'s row of privilege numbers, which keeps 1044 for an open-time case only through 1-4's "any other" row.
- **Timeouts: nothing of the driver bounds a waiting prepare** ([Timeouts](#timeouts)).  Changes **1-4**, whose `open` sets the session's `lock_wait_timeout` to 30 seconds (the owner's decision 15), and **1-5a**, whose row for -1 becomes one for 1205 and which sets the bound again after each reset.
- **Setup: a plain user needs `log_bin_trust_function_creators` on MySQL for a trigger or any function** ([Setup](#setup)).  Changes nothing of phase 1: the harness loads schemas as root.  Recorded for **5-1** and the realistic corpora (**5-7a**, **5-8a**).
- **Server settings** ([Server settings](#server-settings)): the origins' case under `lower_case_table_names=1` is for **2-1**, and Oracle mode for **2-3**, as the outline's limits list already says.

## Part 2: The describer

**Measured on 2026-12-04** by 0-1c, on the same machine, Docker, SDK and driver as part 1, through 0-1a's throwaway program extended and again not kept.  Six fresh containers of the pinned digests, started as part 1's were, with [`probes/schema.md`](probes/schema.md) loaded; 0-1c added to it a table of generated columns, a second database `spike_other`, the views `v_c_tt` (`v_c` with `ALGORITHM = TEMPTABLE`), `v_v_lj` (a view of `v_lj`) and `v_rollup`, MySQL's `gen_nn`, and `vec` on the versions that have `VECTOR`.  Every statement was prepared on a connection of its own, so that no answer came from the driver's cache ([Reflection](#reflection)); the definitions were read by 0-1a's reflection.  Statements that hold a parameter were prepared with `@name` and nothing added ([User variables](#user-variables)).

Each section gives what was run, the condensed output, and a verdict against the research or the review of 2026-12-04.  A difference of count from the research is not a verdict; a class of column answered differently is.

### Column wire metadata

`SELECT * FROM customers`, `maria_types`, `vec`, and the research's expressions.  `type(length,decimals)`, the charset id, then the flags: `NN` not null, `PART_KEY` is 0x4000.

```text
                       My8.4, My9.7                     Ma (all four)
customers, the same on all six except as listed:
  id INT               Long(11,0) cs 63 NN,PRI,AUTO_INC,PART_KEY
  name VARCHAR(100)    VarString(400,0) NN,NO_DEFAULT; text charset 255 (My), 45 (Ma10.11), 224 (Ma11.4 and later), so on every text column
  status ENUM, tags SET   String(24) NN,ENUM; String(20) SET
  TINYINT(1), BOOL     Tiny(1,0);  TINYINT Tiny(4);  TINYINT UNSIGNED Tiny(3) UNSIGNED
  SMALLINT, MEDIUMINT  Short(6), Int24(9);  INT UNSIGNED Long(10) UNSIGNED;  BIGINT Longlong(20)
  BIT(8), BIT(1)       Bit(8) UNSIGNED, Bit(1) UNSIGNED
  DECIMAL(10,2)        NewDecimal(12,2); DECIMAL(65,30) NewDecimal(67,30); FLOAT Float(12,31); DOUBLE Double(22,31)
  DATE, TIME(3), DATETIME(6)   Date(10), Time(14,3), DateTime(26,6), each BINARY
  TIMESTAMP(3)         Timestamp(23,3) BINARY           Timestamp(23,3) UNSIGNED,BINARY
  YEAR                 Year(4) UNSIGNED,ZEROFILL;  CHAR(3) String(12); CHAR(36) String(144); TEXT Blob(262140) BLOB
  BINARY(16), VARBINARY(64), BLOB   String(16), VarString(64), Blob(65535), charset 63, BINARY
  JSON                 Json(4294967295) cs 63 BLOB,BINARY   Blob(4294967295) text charset, BLOB,BINARY
  GEOMETRY, POINT      Geometry(4294967295) BLOB,BINARY
maria_types            -                                UUID String(144), INET4 String(60), INET6 String(156): text charset, UNSIGNED,BINARY
vec VECTOR(3)          My9.7: Vector (242) (12,31) BLOB,BINARY   Ma11.8, Ma12.3: VarString(12,0) cs 63 BINARY
expressions
  1                    Longlong(2) NN                   Long(1) NN
  TRUE                 Longlong(1) NN                   Long(5) NN
  'k'                  VarString(4,31) NN               VarString(4,39) NN
  NOW(), NOW(3)        DateTime(19), (23,3) NN          Ma10.11, Ma11.4: DateTime;  Ma11.8, Ma12.3: Timestamp
  LENGTH(name)         My8.4 Longlong(10), My9.7 Longlong(11)   Long(10)
  UUID()               VarString(144,31), nullable      Ma10.11, Ma11.4: String(144,39), nullable;  Ma11.8, Ma12.3: String(144,0) NN,UNSIGNED
  NULL                 Null(0,0) BINARY on all six;  X'01' VarString(1) NN,UNSIGNED,BINARY
  JSON_EXTRACT         Json(4294967292,31)              LongBlob(67108864,39), no JSON mark
  JSON_UNQUOTE         LongBlob(4294967295,31)          LongBlob(67108864,39)
  JSON_OBJECT, JSON_ARRAY   Json                        VarString(100,39), VarString(68,39)
  JSON_ARRAYAGG, JSON_OBJECTAGG   Json                  Blob(16777224), Blob(16777216)
  doc->'$.a'           Json                             (MySQL syntax)
  STRING_TO_VECTOR     My9.7: Vector(65532,31)          VEC_FromText (Ma11.8, Ma12.3): VarString(12,0) BINARY
  CAST(UUID() AS UUID), INET6_ATON('::1')   -           String(144) UNSIGNED (NN from 11.8); VarString(16) BINARY
```

**Held with a difference.**  The research's map and its raw metadata hold on all six.  The engines differ where it says, and in three places it did not say: a string expression's decimals are 31 on MySQL and 39 on MariaDB, `TRUE` is `Long(5)` on MariaDB, and MariaDB marks a `JSON` column `BINARY` while giving it a text charset.  Versions of one engine differ too: `NOW()` is `DATETIME` on MariaDB 10.11 and 11.4 and `TIMESTAMP` from 11.8, `UUID()` is not null from MariaDB 11.8 only, and `LENGTH()`'s length is 10 on MySQL 8.4 and 11 on 9.7.  MariaDB's JSON functions carry no JSON mark on the wire through `MySqlConnector`, which asks for no extended type information.

### MariaDB's `JSON`

`information_schema.COLUMNS` and `CHECK_CONSTRAINTS` for `customers.doc`, then on MariaDB a table holding `a JSON`, `b LONGTEXT CHECK (json_valid(b))`, `c LONGTEXT` with a named table constraint `CHECK (json_valid(c))`, and `d JSON NOT NULL`.

```text
My   COLUMNS doc: COLUMN_TYPE json, DATA_TYPE json
     CHECK_CONSTRAINTS columns: CONSTRAINT_CATALOG, CONSTRAINT_SCHEMA, CONSTRAINT_NAME, CHECK_CLAUSE (no table, no level)
Ma   COLUMNS doc: COLUMN_TYPE longtext, DATA_TYPE longtext
     CHECK_CONSTRAINTS columns: CONSTRAINT_CATALOG, CONSTRAINT_SCHEMA, TABLE_NAME, CONSTRAINT_NAME, LEVEL, CHECK_CLAUSE
       def | spike | customers | doc | Column | json_valid(`doc`)
     the four columns: COLUMN_TYPE longtext each
       a JSON                   constraint a, Column, json_valid(`a`); collation utf8mb4_bin; wire BLOB,BINARY
       b LONGTEXT CHECK(...)    constraint b, Column, json_valid(`b`); the default collation; wire BLOB
       c, a table constraint    constraint named_check, Table, json_valid(`c`); wire BLOB
       d JSON NOT NULL          constraint d, Column, json_valid(`d`); wire NN,BLOB,BINARY
     the same on all four MariaDB images
JSON columns that carry a check of their own, as the review of this pull request asked (all four MariaDB images)
       a JSON CHECK (JSON_LENGTH(a) > 0)                         constraint a, Column, json_length(`a`) > 0
       c JSON CHECK (json_valid(c) AND json_length(c) > 0)       constraint c, Column, json_valid(`c`) and json_length(`c`) > 0
       d JSON CHECK (json_valid(d))                              constraint d, Column, json_valid(`d`)
       e JSON with a table check json_length(e) > 0              constraint e, Column, json_valid(`e`); CONSTRAINT_1, Table, json_length(`e`) > 0
       COLUMN_TYPE longtext, collation utf8mb4_bin for each
```

**Held with a difference**, measured on all four MariaDB images.  `COLUMN_TYPE` says `longtext`.  The mark is a row of `information_schema.CHECK_CONSTRAINTS` with `LEVEL` `Column`, the column's name as `CONSTRAINT_NAME`, and `CHECK_CLAUSE` exactly `` json_valid(`<column>`) ``, a backtick in the name doubled.  A `LONGTEXT` column declared with the same check by hand has the same row: in the catalog they differ only by the `JSON` column's `utf8mb4_bin` collation, and on the wire by its `BINARY` flag.  A table-level check names its own constraint.  **A `JSON` column declared with a column check of its own has no such mark**: MariaDB keeps the user's check in place of its own, so the clause is the user's (`json_length(`a`) > 0`), or holds `json_valid` inside a longer one; nothing in the catalog then tells it from a `LONGTEXT COLLATE utf8mb4_bin`.  MySQL's `CHECK_CONSTRAINTS` has no table column, and MySQL needs none of this.

### The catalog

`information_schema.COLUMNS` for every table of the schema, `TABLES`, and the tables of `information_schema` that a later unit may read.

```text
COLUMNS columns       My: ..., GENERATION_EXPRESSION, SRS_ID
                      Ma10.11: ..., IS_GENERATED, GENERATION_EXPRESSION;  Ma11.4 and later also IS_SYSTEM_TIME_PERIOD_START, _END
COLUMN_TYPE           My8.4, My9.7                Ma (all four)
  INT                 int                         int(11)        (MariaDB keeps display widths; MySQL only on tinyint(1))
  TINYINT, ... BIGINT tinyint, smallint, ...      tinyint(4), smallint(6), mediumint(9), bigint(20)
  UNSIGNED            int unsigned                int(10) unsigned
  TINYINT(1), BOOL    tinyint(1)                  tinyint(1)
  YEAR                year                        year(4)
  ENUM, SET           enum('new','active','closed'), set('a','b','c') on all six
  JSON                json                        longtext
  UUID, INET4, INET6  -                           uuid, inet4, inet6
  VECTOR(3)           My9.7: vector(3)            Ma11.8, Ma12.3: vector(3)
  the rest            the same on all six (decimal(10,2), char(36), binary(16), geometry, point, datetime(6), ...)
EXTRA                 created: DEFAULT_GENERATED  (empty)
                      generated columns: VIRTUAL GENERATED, STORED GENERATED on all six; auto_increment on all six
TABLE_TYPE            BASE TABLE, VIEW on all six
KEYWORDS              My8.4 734 rows, My9.7 760 (WORD, RESERVED)   Ma10.11 696, Ma11.4 699, Ma11.8 700, Ma12.3 696 (WORD)
SQL_FUNCTIONS         absent on MySQL             Ma10.11 261, Ma11.4 268, Ma11.8 276, Ma12.3 281 (FUNCTION)
VIEW_TABLE_USAGE, VIEW_ROUTINE_USAGE   MySQL only
VIEW_COLUMN_USAGE     absent on all six
mysql.help_topic      My8.4 695 rows, My9.7 700, Ma 1171 (read as root)
```

**Held with a difference.**  `COLUMN_TYPE` is the source of `ENUM` and `SET` labels and of MariaDB's `uuid`, `inet4` and `inet6`, as the research says, and of `vector(n)` on both engines.  MariaDB spells integers with their display width and MySQL does not.  The research names `information_schema.VIEW_COLUMN_USAGE` on MySQL; it does not exist on 8.4 or 9.7, and `VIEW_TABLE_USAGE` does.  MySQL has no table of function names in `information_schema`; its help tables hold its functions mixed with statements and need a grant on the `mysql` schema.

### Parameter types

Each statement prepared; each `?`'s definition.  MariaDB answered `Null(0,0) BINARY` for every parameter of every statement, on all four images, as the research says; the column below is MySQL's.

```text
                                                  My8.4                       My9.7 (where different)
the research's table
  SELECT @p                                       VarString(65532)
  id = @id                                        Longlong(21)
  name = @name, status = @status                  VarString(65532)
  price > @price                                  NewDecimal(67,30)
  created < @created                              DateTime(104,6)             DateTime(26,6) BINARY
  big = @big; LIMIT @lim, OFFSET @off             Longlong UNSIGNED
  active = @active (TINYINT(1))                   Longlong
  doc = @doc                                      Json
  INSERT (score, yr, bits)                        Longlong UNSIGNED; Year UNSIGNED; Bit(64) UNSIGNED
  id + @a; CONCAT(name, @b); COALESCE(@c, 0)      Longlong; VarString; Longlong
  CALL p_orders(@cid)                             Longlong
more columns
  tiny, small = ?; utiny = ?                      Longlong; Longlong UNSIGNED
  f (FLOAT), d (DOUBLE)                           Double(23,31)
  born (DATE); t (TIME(3))                        Date(40,0); Time(68,6)      Date(10,0) BINARY; Time(17,6) BINARY
  ts (TIMESTAMP(3))                               DateTime(104,6)             DateTime(26,6) BINARY
  yr; bin (BINARY(16)); g (CHAR(36))              Year; VarString(65535) BINARY; VarString(65532)
  wide (DECIMAL(65,30)); bits; geo                NewDecimal(67,30); Bit(64); Geometry(16777216)
where the neighbouring column is not the type
  total * customer_id > ?                         NewDecimal(67,30)           (customer_id is INT)
  id LIKE ?                                       VarString(65532)            (id is INT)
  SELECT status AS id ... HAVING id = ?           VarString(65532)            (the alias, not the column id)
  (? IS NULL OR id = ?), one name                 VarString(65532); Longlong
  id = ? OR name = ?, one name                    Longlong; VarString(65532)
  id IN (?, ?); id BETWEEN ? AND ?                Longlong; Longlong
  UPDATE ... SET price = ? WHERE id = ?           NewDecimal(67,30); Longlong
  ON DUPLICATE KEY UPDATE total = ?               NewDecimal(67,30)
```

**Held with a difference.**  The research's table holds on all six, with its 8.4 against 9.7 difference for `DATETIME`, which `DATE`, `TIME` and `TIMESTAMP` share.  In each case where the neighbouring column is not the parameter's type the server is right, as the review measured: a product is a decimal, `LIKE` a string, and `HAVING` reads the alias.  What the research did not say: **the server types each `?` alone**, so a name used twice has two server types.  A use with no context still gets one, `VARCHAR(65532)`, the same as a use beside a string column, so on MySQL the optional filter `(@p IS NULL OR id = @p)` has the types `VARCHAR` and `BIGINT`.

### Origins

Each column's `schema`, `table`, `org_table`, `name` and `org_name`.

```text
                                          My8.4, My9.7                          Ma (all four)
base, outer join                          spike, c/o, customers/orders, org_name  the same
v_customers                               spike, v_customers, v_customers         the same
v_customers vc                            org_table v_customers                   org_table vc
derived x over customers                  org_table customers                     org_table x
CTE c over customers                      org_table customers                     org_table c
derived x over customers c (aliased)      org_table c                             org_table x
CTE y over customers c                    org_table c                             org_table y
derived x over customers orders           spike, org_table orders                 org_table x
CTE y over customers orders               spike, org_table orders (also status, which orders lacks)   org_table y
derived x over v_customers                org_table customers (the view's table)  org_table x
CTE x over v_customers                    org_table customers (the view's table)  org_table x
derived x over v_cust_orders (customers c)   org_table c                          org_table x
derived x over a view of customers orders spike, org_table orders                 org_table x
derived x, CTE y over zz_rv2, a view over zz_rv1, a view of customers orders
                                          spike, org_table orders                 org_table x, y
v_c orders inside a parenthesised group   org_table v_c                           spike, org_table orders (also for lit)
v_c's computed columns lit, ar, up        schema '', table and org_table v_c, org_name lit, ar, up (all six)
UNION                                     no origin, no org_name                  org_name kept, no table
expression, aggregate                     schema '', no table, no org_name (all six)
spike_other.items i                       schema spike_other, org_table items (all six)
spike.customers, DATABASE() spike_other   schema spike (all six)
WITH customers AS (SELECT id, CONCAT(name, '') AS name, UPPER(email) AS email FROM customers)
  id                                      spike, org_table customers, org_name id (all six)
  name, email                             schema '', org_table '', org_name kept  schema '', org_table customers, org_name kept
the same as a derived table named customers                                       the same, per engine
WITH orders AS (SELECT id, name FROM customers) SELECT id, name FROM orders
  id, name                                spike, org_table customers              spike, org_table orders (the real table's name)
```

**Held with a difference.**  The review's case holds: on MariaDB a CTE or a derived table named `customers` reports its computed columns as `customers.email` with an empty schema, and MySQL empties `org_table` too.  `schema` always holds the database's name, also for the current database and whatever `DATABASE()` is; a computed column has an empty one, also a computed column of a view, whose `org_table` is the view.  Two things the research did not say.  **On MySQL a column read through a derived table or a CTE reports the inner query's table reference as `org_table`**: the base table's name when the inner `FROM` names it bare, its alias when it has one, and through a view read inside a derived table or a CTE, the table reference of the view's definition, followed down through the views that definition reads, though the same view read directly reports itself.  So `customers c` loses the origin (`org_table c`), and an alias named like a real table, `FROM customers orders`, gives `spike.orders.id`, which the catalog finds: in the statement's text, or out of sight in a view's definition, or in the definition of a view that view reads.  **On MariaDB an alias that passes through base columns reports the alias with the schema filled in**: `WITH orders AS (SELECT id, name FROM customers)` gives `spike.orders.id`, which the catalog finds, with a column `id` of the same type; only the text's declaration of `orders` shows it is not the table.  So does a view's alias inside a parenthesised group: `JOIN v_c orders` gives `spike.orders.id`.  On both engines, then, the catalog lookup accepts an alias named like a table, of a CTE, a derived table, a table or a view, and only the declarations of the text and of the definitions of every view it reads, followed down, tell them apart.  Nullability is not touched on MySQL: it flags those base columns right.

### Nullability

Both sets, on all six: each statement prepared for the flags and run for the `NULL`s.  [Set 1](probes/nullability-1.md) is written from the research's table "Probe by probe" and its rows that differed; [set 2](probes/nullability-2.md) from its section "Outer joins and computed columns", with the cases the review of 2026-12-04 added, four of 0-1c's, and one the review of 0-1c's pull request found.  No statement was refused; no `NULL` was seen in a column whose truth is `NN`; every column of a nullable side of set 2 held a `NULL`.

Set 1, the rows that differ from the truth (`!` a wrong `NOT_NULL`, `~` over-nullable):

```text
probe.column                    truth  My8.4 My9.7  Ma10.11 Ma11.4 Ma11.8 Ma12.3
left-join-where-notnull.total   NN     N~    N~     N~      N~     N~     N~
t-left-nullreject.total         NN     N~    N~     N~      N~     N~     N~
agg-group.s .mx .mn .a .gc      NN     N~    N~     N~      N~     N~     N~
literals.u (UUID())             NN     N~    N~     N~      N~     NN     NN
division.d (id / 2)             NN     N~    N~     N~      N~     N~     N~
expr-notnull.b .e .g .l         NN     N~    N~     N~      N~     N~     N~     (CONCAT, UPPER, CAST AS CHAR, LOWER)
cast-conv.c (CONVERT CHAR(5))   NN     N~    N~     N~      N~     N~     N~
intersect.name                  NN     NN    NN     N~      N~     N~     N~
scalar-subquery.n (COUNT)       NN     N~    N~     N~      N~     N~     N~
cte-recursive.n                 NN     N~    N~     N~      N~     N~     N~
window.id                       NN     NN    NN     N~      N~     N~     N~
window-aggregate.s .fv          NN     N~    N~     N~      N~     N~     N~
generated.g2 (a * 2)            NN     N~    N~     N~      N~     N~     N~
json.jo .ja                     NN     N~    N~     N~      N~     N~     N~
t-rollup-2.s                    NN     N~    N~     N~      N~     N~     N~
rollup.status                   N      N     N      NN!     NN!    NN!    NN!
t-rollup-2.status .name         N      N     N      NN!     NN!    NN!    NN!
t-rollup-mysql-grouping.g       NN     N~    N~     -       -      -      -
seq-nextval.n                   NN     -     -      N~      N~     N~     N~
```

Set 2, by probe, the columns the server answered `NOT_NULL` though every row held `NULL`:

```text
probe (the eight columns of v_c)            My8.4, My9.7             Ma (all four)
view, derived, CTE; LEFT and RIGHT          lit, ar, ce, cs          lit, ce
two nested derived tables; LEFT, RIGHT      lit, ar, ce, cs          id, name, lit, ar, ce, cs
a derived table over the view; LEFT, RIGHT  lit, ar, ce, cs          id, name, lit, ar, ce, cs
the view in a parenthesised group           lit, ar, ce, cs          id, name, lit, ar, ce, cs
v_lj; its outer join in a CTE, a derived table; v_lj read in a derived table, a CTE; v_v_lj
                                            lit, ar, ce              lit, ce
a CTE, a derived table named customers      name, email              name, email
two nested derived tables named orders      -                        id, name
the group, a derived table inside it        lit                      did (a base column of the derived table), lit
the group, v_c aliased orders inside it     lit                      id (origin spike.orders), lit (orders, empty schema)
the group of base tables; an outer join nested on a nullable side    -   -
outer SELECT: CONCAT(v.lit, 'z'), v.ar * 2, v.cs   cs                -
controls (TEMPTABLE view, derived with GROUP BY or UNION ALL)   -     -
controls, no outer join on the view's side: up, cc over-nullable on all six; the rest exact
```

**Did not hold**, in one class.  The research: "for a base column, the server propagates outer joins", also through a view, a derived table and a CTE, and MariaDB differed only in the parenthesised group for `ar` and `cs`.  On MariaDB, on all four images, a `NOT NULL` base column read through two nested derived tables, a derived table over a view, or a view or derived table inside a parenthesised group keeps its `NOT_NULL`: the server's flag is wrong for base columns there.  Each such column reports a derived table's alias or a view as its origin, so the gate below widens it; but two cases report `spike.orders.id`, which the catalog finds: a nested derived table whose alias is the name of a real table (`derived-nested-named-like-table`), and a view under that alias inside a group (`group-view-named-like-table`).  The rest held: MySQL keeps `NOT_NULL` on a literal, arithmetic, `COALESCE` with a literal default and a `CASE` of literals, MariaDB on the literal and the `COALESCE`, and a materialised nullable side is right on both.  Base tables inside a group, and a nested outer join, are right on both.

In set 1: **Held.**  The same classes as the research's table, with `ROLLUP` the only wrong flag, on MariaDB.  Three rows the research did not have: `INTERSECT` and a plain column in a windowed query are over-nullable on MariaDB alone, and `UUID()` is over-nullable on 11.4 as on 10.11.  `JSON_OBJECT`, which the research saw refused on MariaDB, prepares on all six.

### `ROLLUP`

```text
                                                          My8.4, My9.7          Ma (all four)
GROUP BY status WITH ROLLUP: status                       N, NULL seen          NN, NULL seen
GROUP BY status, name WITH ROLLUP: status, name           N, NULL seen          NN, NULL seen
SELECT status FROM v_rollup (WITH ROLLUP in the view)     N, NULL seen          N, NULL seen
the ROLLUP in a derived table, in a CTE                   N, NULL seen          N, NULL seen
GROUP BY ROLLUP (status)                                  N, NULL seen          refused (1630)
```

**Held with a difference.**  MariaDB flags the grouped columns of a statement's own `WITH ROLLUP` not null, on all four images.  Inside a view, a derived table or a CTE it is right.  `GROUP BY ROLLUP (...)` is MySQL's alone.

### Other spellings of an outer join

`v.id, v.lit, v.ce` of `v_c` on the nullable side, with a condition that never matches.

```text
LEFT OUTER JOIN, RIGHT OUTER JOIN                          all six: prepared; id N, lit NN, ce NN; NULL seen in each
NATURAL LEFT JOIN, NATURAL LEFT OUTER JOIN                 the same
NATURAL RIGHT JOIN, NATURAL RIGHT OUTER JOIN               the same
{ OJ orders o LEFT OUTER JOIN v_c v ON ... }, {oj ... LEFT JOIN ...}   the same
FULL JOIN, FULL OUTER JOIN                                 1064 on all six
v.id(+) = o.id + 1000                                      1064 on all six; under sql_mode = 'ORACLE': 1064 on Ma10.11, 11.4, 11.8;
                                                           prepared on Ma12.3, with id, lit and ce all NN and a NULL in each
LEFT JOIN under sql_mode = 'ORACLE'                        Ma: as without it
```

**Held.**  Every spelling 2-7 lists is accepted on all six and behaves as `LEFT JOIN`; `{ OJ` is read in either case.  MariaDB's `(+)` exists from 12.3, under Oracle mode only, and there the server's flag is wrong for the base column too; 2-3 refuses Oracle mode.

### Functions thought never null

A table of `NOT NULL` columns: `vb VARBINARY(10)` and `b BLOB` holding `0xFF` and `0xC3`, `s LONGTEXT` of 600,000 bytes, `w LONGTEXT` of 400,000 two-byte characters, `dt DATETIME` and `d DATE` holding zero dates (written with an empty `sql_mode`), and `nm VARCHAR(100)`; the global `max_allowed_packet` set to 1 MiB for the run.  Every function's flag was nullable on all six.

```text
                                  My8.4               My9.7               Ma (all four)
CONCAT(s, s)                      NULL (1301)         NULL (1301)         NULL (1301)
CONCAT of nm, 'x', vb, b, dt      never NULL
UPPER, LOWER of nm, s, w, vb, b   never NULL
CAST(id, nm, s, dt AS CHAR)       never NULL
CAST(vb AS CHAR), CAST(b AS CHAR) NULL (1300, invalid utf8mb4)            never NULL (1300 as a warning; the bytes kept)
CONVERT(vb USING utf8mb4)         NULL (1300)         NULL (1300)         never NULL
CONVERT(nm, CHAR(5))              never NULL
CAST(dt AS DATE) (zero DATETIME)  never NULL          NULL                never NULL
CAST(d AS DATE) (zero month)      never NULL          NULL                never NULL
CAST(nm AS DATE), CAST(s AS DATE) NULL (1292)         NULL (1292)         NULL (1292)
```

Then, as the review of this pull request asked: a `LONGTEXT` of 2,000,000 bytes, past the 1 MiB packet, and zero dates written under `ALLOW_INVALID_DATES`, read under each `sql_mode`.

```text
                                  My8.4               My9.7               Ma (all four)
CAST(s AS CHAR), CONVERT(s, CHAR) never NULL          never NULL          NULL (1301) under the default mode and TRADITIONAL,
                                                                          which are strict; not NULL under NO_ZERO_DATE or NO_ZERO_IN_DATE alone
CONVERT(s USING utf8mb4), UPPER(s) never NULL
zero DATETIME, zero DATE, AS DATE
  default mode                    never NULL          NULL                never NULL
  NO_ZERO_DATE alone              never NULL          NULL                NULL
  NO_ZERO_IN_DATE alone           never NULL          NULL (DATETIME), not NULL (DATE)   never NULL
  TRADITIONAL                     never NULL          NULL                NULL
zero month or day (2026-00-00 00:00:00, 2026-04-00), AS DATE
  default mode                    never NULL          NULL                never NULL
  NO_ZERO_DATE alone              never NULL          never NULL          never NULL
  NO_ZERO_IN_DATE, TRADITIONAL    never NULL          NULL                NULL
v VARCHAR(600) CHARACTER SET latin1, 600 e-acute (600 bytes); u VARCHAR(10) utf8mb4; packet 1 KiB; a utf8mb4 session
  CONCAT(v, u)                    NULL (1301)         NULL (1301)         NULL (1301)
  CONCAT(v, 'x')                  never NULL                               (the literal takes latin1: 601 bytes)
  CAST(v AS CHAR), CONVERT(v, CHAR)   never NULL      never NULL          NULL (1301)
```

**Held with a difference.**  The review's three hold, with their engines: `CONCAT` past `max_allowed_packet` is `NULL` on all six, `CAST` of bytes invalid in the character set is `NULL` on MySQL only, and a zero date cast `AS DATE` is `NULL` on MySQL 9.7 and not on 8.4.  MariaDB's `CAST(... AS CHAR)` is `NULL` past `max_allowed_packet` too, under a strict mode, and its `CAST(... AS DATE)` of a zero date under `NO_ZERO_DATE` or `NO_ZERO_IN_DATE`: the session's mode at run time decides, and the describer does not see it.  What 0-1c could not make `NULL`, and so may be on 2-12's list with these conditions:

- `UPPER`, `LOWER`: any argument tried, on both engines.
- `CONCAT`: when its result's greatest length in bytes is below the server's `max_allowed_packet`, which a server may set as low as 1 KiB; never otherwise.  The result's length is each argument's greatest length in characters times the longest character of the result's character set: an argument's own bytes undercount it when it is converted, so a `latin1` argument of 600 bytes passes a 1 KiB packet as 1,200 bytes of `utf8mb4`.
- `CAST(... AS CHAR)`, `CONVERT(..., CHAR)`: on MySQL, a numeric, temporal or non-binary string argument; on MariaDB, an argument whose result is bounded as for `CONCAT`, in the connection's character set.  `CONVERT(..., CHAR(n))` has its length bounded by `n`.
- `CAST(... AS DATE)`: none, on either engine.  A zero date, which a session without strict mode can store, is `NULL` on MySQL 9.7 and on MariaDB under `NO_ZERO_DATE` or `NO_ZERO_IN_DATE`, and a string argument is `NULL` on both.

### Rejecting predicates and aggregates

```text
all six the same, except where shown                                     total (or the aggregate): NULL seen?
LEFT JOIN orders o ON o.customer_id = c.id AND o.total > 0                yes
... WHERE o.total > 0;  WHERE NOT (o.total < 0)                           no
... WHERE o.total <=> o.total;  WHERE NOT (o.total <=> 5.00)              yes
... WHERE (o.total > 100) IS NOT TRUE;  WHERE COALESCE(o.total, 1) > 0    yes
... WHERE o.total > 0 OR c.id > 0;  WHERE NOT (o.total IS NOT NULL)       yes
(c LEFT JOIN o ...) JOIN customers c3 ON c3.id = c.id AND o.total > 0     no
SUM(total) with no GROUP BY in a derived table, grouped outside           yes
SUM, MAX OVER (ROWS BETWEEN 2 FOLLOWING AND 3 FOLLOWING)                  yes   (MariaDB also flags the plain id nullable)
SUM(total) ... GROUP BY customer_id                                       no, flagged nullable
```

**Held.**  Every near miss of 2-11 lets a `NULL` through, and its rules reject: a comparison in `WHERE`, under `NOT` too, and one in the `ON` of an inner join that encloses the outer join.

### Statements without rows

```text
                                                       My8.4, My9.7                   Ma (all four)
INSERT, UPDATE, DELETE, INSERT ... SELECT              0 columns, 0 warnings          the same
ON DUPLICATE KEY UPDATE name = VALUES(name)            0 columns, warning count 1     0 columns, 0 warnings
VALUES (...) AS n ON DUPLICATE KEY UPDATE name = n.name   0 columns                   1064
CALL p_orders(@cid)                                    0 columns, 1 parameter         the same
SHOW TABLES                                            1 column                       the same
TABLE orders; VALUES ROW(1, 'a'), ROW(2, 'b')          5 columns; 2 columns           1064; 1064
INSERT, DELETE, REPLACE ... RETURNING id, total, note  -                              0 columns at prepare
  executed in a transaction rolled back                                               id INT not null, total DECIMAL not null, note VARCHAR(200) nullable,
                                                                                      each with orders as its base
  SELECT id, total, note FROM orders, prepared                                        id Long NN, total NewDecimal(12,2) NN, note VarString(800) N, origins orders
RETURNING *                                            -                              five columns, executed and rewritten alike
RETURNING id + 1 AS nid, CONCAT(note, 'x') AS nn, total * 2 AS t2
                                                       -                              executed: BIGINT not null, VARCHAR(201) nullable, DECIMAL not null
                                                                                      rewritten: Longlong NN, VarString(804) N, NewDecimal(13,2) NN
```

**Held.**  The research's shapes hold on all six.  The rewrite 2-8 proposes gives, column by column, the type, nullability and origin of the real execution, for each of the three statements, `*` and expressions.  MySQL's alias form of `ON DUPLICATE KEY UPDATE` is its alone and raises no warning.

### View definitions

Users made for the run: `vdef` (`SELECT`, `CREATE VIEW`), who created `v_by_def` (a `LEFT JOIN`); `vsel` (`SELECT`); `vshow` (`SELECT`, `SHOW VIEW`).

```text
the same on every image of an engine                    root, vshow     vdef                  vsel
VIEWS.VIEW_DEFINITION of v_by_def                       the text        the text              '' (the row is listed)
VIEWS.VIEW_DEFINITION of v_lj, v_v_lj (root's)          the text        ''                    ''
SHOW CREATE VIEW v_by_def                               the text        1142 (no SHOW VIEW)   1142
VIEW_TABLE_USAGE (MySQL; absent on MariaDB)             every view      v_by_def's rows       no rows
prepare of SELECT id, total FROM v_by_def               id NN, total N for every user
v_v_lj's definition   My: select `spike`.`v_lj`.`id` AS `id`, ... from `spike`.`v_lj`
                      Ma: select `v_lj`.`id` AS `id`, ... from `spike`.`v_lj`
```

**Held with a difference.**  The research: a definition shows only to a user with `SHOW VIEW` or the view's definer.  So it is, and a view the user cannot read is still listed, with an empty `VIEW_DEFINITION`: that empty string is how 2-7 knows a definition cannot be read.  A view's reads of other views are found in its definition, where the server writes each name qualified by its database; MySQL's `VIEW_TABLE_USAGE` lists them too, but only to a user who can read the definition.

### Declared types

`SELECT CAST(@p AS <type>) AS c` prepared for each type name a `-- param:` declaration could give.

```text
accepted on all six    SIGNED, UNSIGNED, SIGNED INTEGER, UNSIGNED INTEGER, DECIMAL, DECIMAL(p,s), DEC(p,s), FLOAT, DOUBLE,
                       DATE, TIME, TIME(n), DATETIME, DATETIME(n), CHAR, CHAR(n), NCHAR(n), CHAR(n) CHARACTER SET ..., BINARY, BINARY(n)
MySQL only             FLOAT(n), DOUBLE PRECISION, REAL, YEAR, NATIONAL CHAR(n), JSON, POINT
MariaDB only           INT, INTEGER, INT4, VARCHAR(n), UUID, INET4, INET6
refused on all six     TINYINT, SMALLINT, MEDIUMINT, BIGINT, INT8, their UNSIGNED forms, INT UNSIGNED (MySQL also INT), BOOL, BOOLEAN,
                       BIT, BIT(n), NUMERIC(p,s), FIXED(p,s), TIMESTAMP, TIMESTAMP(n), TEXT and its sizes, VARBINARY(n), BLOB and its sizes,
                       ENUM, SET, GEOMETRY (MariaDB: 4162), POINT on MariaDB (4162), VECTOR(n), INTERVAL
```

**New** (the research did not test it).  `CAST` takes a small set of names, different on each engine, and refuses most column type names, `TINYINT` to `BIGINT`, `TIMESTAMP`, `TEXT`, `VARBINARY`, `ENUM` and `SET` among them.  A declaration can be checked by the server only through a map from its type to a name `CAST` takes.

### The counts

The two sets' sizes and results per server, in the layout of the research's summary table.  They replace the research's counts wherever a later unit cites one.

| Server | Set 1: columns, exact / over-nullable / wrong | Set 2: columns, exact / over-nullable / wrong |
|----|----|----|
| MySQL 8.4 | 160: 137 / 23 / 0 | 195: 116 / 6 / 73 |
| MySQL 9.7 | 160: 137 / 23 / 0 | 195: 116 / 6 / 73 |
| MariaDB 10.11, 11.4 | 153: 125 / 25 / 3 (`ROLLUP`) | 195: 119 / 6 / 70 |
| MariaDB 11.8, 12.3 | 153: 126 / 24 / 3 (`ROLLUP`) | 195: 119 / 6 / 70 |

MariaDB 11.4 counts as 10.11, by `UUID()`.  Set 1 has 160 columns on MySQL against 153 on MariaDB because of each engine's own probes (`LATERAL`, `GROUPING`, a `NOT NULL` generated column; `NEXT VALUE FOR`).

### The gate

The research's outer-join gate evaluated on set 2, on each server: a column reported not null by the server is widened to nullable when the gate fires and it has no base origin.  "Base origin", as the research has it: `org_name` is set and `org_table` is a base table in `information_schema.TABLES` (of `schema`, or of the current database when `schema` is empty).  "By 2-1": also a non-empty `schema`, the column in `information_schema.COLUMNS` with a type of the wire type's kind, and no alias of that name (of a CTE, a derived table, a table or a view) declared in the text or in the definition of any view it reads, followed down, on either engine.  The review of this pull request found a case that only this rule catches, and set 2 holds it as `group-view-named-like-table`: on MariaDB `SELECT orders.id, orders.lit FROM customers c LEFT JOIN (customers c2 JOIN v_c orders ON orders.id = c2.id) ON orders.id = c.id + 1000` reports `spike.orders.id`, flagged not null, while every row is `NULL`.  A rule that counted only CTEs and derived tables declared in the text leaves that `id` wrong; its `lit`, reported as `orders` with an empty schema, has no base origin by the empty-schema rule already.

```text
wrong NOT_NULL left / exact answers widened, of 195     My8.4, My9.7    Ma (all four)
the server's flag alone                                  73 / 0          70 / 0
the gate on the statement's text only                    12 / 17         16 / 17
the gate on the text and the definitions of the views    0 / 21          8 / 21
widening only the columns whose alias is on the outer query's nullable side   22 / 0   16 / 0
the text and the views, with origins by 2-1              0 / 21          0 / 23
the same on set 1: 0 / 2 on MySQL; 3 / 2 on MariaDB, the 3 being ROLLUP's
```

**The form the findings support** is the research's recommended gate, text and view definitions, with a base origin judged by 2-1's rules.  It leaves no wrong flag in set 2 on any image.  Its cost is 21 columns on MySQL and 23 on MariaDB of 195 that the server had right and that become nullable: the `id` of the six probes of `v_lj`'s join (on MySQL `v_lj`'s own join aliases `customers c`, so through a CTE or derived table `org_table` is `c`; on MariaDB the outer alias; and a view reports itself), the CTE's and derived table's `id` named like `customers` (2), the three expressions of the outer `SELECT` that absorb a `NULL`, and the view (6) and the derived table (4 on MySQL, 6 on MariaDB) on the preserved side.  The research's base origin alone leaves 8 on MariaDB: the computed columns of a CTE or derived table named `customers` (empty `schema`), two nested derived tables named `orders`, whose base columns report the real `orders` table and pass the lookup, and the view aliased `orders` in a group, whose `id` reports the real table and whose `lit`, with an empty schema, is looked up in the current database; the empty-schema rule catches the computed columns, and only a declaration of that name in the text catches the others.

### What changes

Each finding of part 2 that did not hold, held with a difference or is new, with the unit whose text it changes.  The same pull request edits those briefs in `phase-2-describer.md`.

- **The counts** ([The counts](#the-counts)).  Set 2 has 195 columns, not 153, and the gate's cost is 21 and 23 of them.  Changes the rule of phase 2 that quotes the research's counts, and **2-7**'s database test.
- **MariaDB loses the `NULL` of base columns** through two nested derived tables, a derived table over a view and a parenthesised group ([Nullability](#nullability)), and **an alias named like a real table passes the catalog lookup**, of two nested derived tables or of a view inside a group ([The gate](#the-gate)).  The gate stays safe only with 2-1's rule that no alias of that name is declared in the text or in the definitions of the views it reads.  Changes **2-1** (the case is one its rule must catch, with a fixture) and **2-7** (its fixtures).  The proofs of 2-10a narrow only a preserved side, so the class does not reach them.
- **On MySQL a column through a derived table or a CTE reports the inner query's table reference**, an alias when the inner `FROM` has one, also inside a view's definition; **on MariaDB a passing-through alias keeps the schema** ([Origins](#origins)).  On both engines an alias named like a real table passes the catalog lookup.  Changes **2-1** (its rule holds on both engines, over an alias of any kind, in the text and in the definitions of every view it reads, followed down), **2-7** (a view aliased like a real table inside a parenthesised group among its fixtures), **2-2** and the outline's limits (the lost origins, and with them `ENUM` labels and MariaDB's types, reach MySQL's aliased derived tables and CTEs).
- **MariaDB's `JSON`** ([MariaDB's `JSON`](#mariadbs-json)): the mark is a column-level check named after the column whose clause is `` json_valid(`<column>`) ``, which a `LONGTEXT` declared with that check also has, and which a `JSON` column declared with a column check of its own lacks.  Changes **2-2**.
- **The server types each `?` alone** ([Parameter types](#parameter-types)): a use with no context gets `VARCHAR(65532)` on MySQL, as a string context does.  Changes **2-5** and **2-6**: their specs say how the server's types of one name's uses combine, the use without context included.
- **`CAST` takes few type names** ([Declared types](#declared-types)).  Changes **2-5**: a declaration is checked by the server only through a map to `CAST`'s names, which differ by engine.
- **Total functions, with their conditions** ([Functions thought never null](#functions-thought-never-null)).  Changes **2-12**: `UPPER` and `LOWER`; `CONCAT`, and MariaDB's `CAST AS CHAR`, under a bound on the result's length in bytes in its own character set; MySQL's `CAST AS CHAR` over arguments that are not binary; `CAST AS DATE` on neither engine.
- **`ROLLUP` inside a view, a derived table or a CTE is flagged right on MariaDB** ([`ROLLUP`](#rollup)).  Changes **2-7**: its gate is for the statement's own tokens, and a fixture of a `ROLLUP` inside a view shows the server right.
- **A view that cannot be read is listed with an empty definition** ([View definitions](#view-definitions)).  Changes **2-7**.
- **`(+)` exists on MariaDB 12.3 under Oracle mode, and there the server's flag is wrong for base columns too** ([Other spellings of an outer join](#other-spellings-of-an-outer-join)).  Recorded for **2-3**, which refuses Oracle mode.
- **`VIEW_COLUMN_USAGE` does not exist on MySQL 8.4 or 9.7** ([The catalog](#the-catalog)); `VIEW_TABLE_USAGE` does.  No brief names it; recorded for **2-10b**.

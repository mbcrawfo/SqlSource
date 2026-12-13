# Verified findings

The research of the [MySQL and MariaDB epic](../2026-12-03-mysql-mariadb-epic-design.md), [`docs/research/additional-databases/mysql-and-mariadb.md`](../../../research/additional-databases/mysql-and-mariadb.md), measured again on the versions the epic pins.  Where this page and the research differ, this page wins.  0-1a writes the head and part 1, 0-1c part 2, 0-1b part 3, and 1-3a part 4.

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

**Measured on 2026-12-05** by 1-5a, through its container tests (`tests/DatabaseTests/MySqlFamily/Describer/PrepareTests.cs`) on all six images: `ResetConnectionAsync` followed by the private `ServerSession.ClearPreparedStatements()`, called by reflection, empties the cache.  A text prepared again then reaches the server and reads a column added since the first prepare (two columns, not one), and an own command of the same text with a value, prepared and executed twice with a reset between, runs both times with no `1243`.  `Prepared_stmt_count` is unchanged after a prepare, after one the server refused (`1054`), and after a prepared own command is disposed and the session reset.  A `SET SESSION sql_mode` before a prepare is the global mode after it, and `lock_wait_timeout` is 30 again.  With the clearing left out, the two repeats fail as the table above says.  On MySQL the reset also puts `character_set_client`, `character_set_results` and `collation_connection` back to the server's globals, which MySqlConnector does not follow: with the globals set to latin1, a prepare after a reset read a utf8mb4 `VARCHAR(100)` with length 100 and character set 8, and refused a column named outside ASCII with 1054 (the review of 1-5a, on mysql:8.4.13.1 and 9.7.4.1; MariaDB 10.11 and 11.8 kept the connect's character set).  `SET NAMES utf8mb4` after the reset gives length 400 again (`PrepareAsync_ServerWhoseGlobalCharacterSetIsLatin1_ReadsUtf8mb4`, on all six images).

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

**Measured on 2026-12-05** by 1-4, found by its branch review: `MySqlConnection.OpenAsync` on the harness's containers, through a temporary container test over `MySqlConnector` 3.0.0 that was not kept, with the container's connection string and `SslMode` changed.  The user is the module's, with its password, or one made by `CREATE USER 'u'@'%'` with none, and then no database.

```text
                         VerifyFull, the module's user        VerifyFull or VerifyCA, a user with no password
My8.4, My9.7             1042, SqlState null, "SSL Authentication Error"
                           Inner AuthenticationException        the same
Ma10.11                  1042, SqlState null, "Server does not support SSL", InnerException null, and under Required too
Ma11.4, Ma11.8, Ma12.3   opens                                1042 as on MySQL, AuthenticationException inside
SslCa=<a CA that signed nothing of the server's>   as without it, on every image
a user with no password, its database named        1044 on all but Ma10.11: the login is refused before the certificate
the module's user, Password=""                     1045 on all but Ma10.11
```

**A failed TLS handshake is 1042 too, and carries an inner exception.**  A certificate that the mode refuses is 1042 with no SQLSTATE and an `AuthenticationException` inside, whose message names the policy errors (`RemoteCertificateNameMismatch`, `RemoteCertificateChainErrors`); a server that offers no TLS to a mode that requires it, as MariaDB 10.11's image does, is 1042 with none.  MySqlConnector checks the certificate only once the login has passed, so a refused login is reported first, and from MariaDB 11.4 it trusts the server's own certificate by the password, so only a user with no password meets the refusal there.  2-4's error map reads the inner `AuthenticationException`; until then each takes 1042's text.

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
- **Errors: 1042 carries no inner exception** ([Errors](#errors)), for a refused port or an unknown host; a failed TLS handshake does, an `AuthenticationException`.  Changes **1-4**: its row for 1042 has no `SocketException` to find, so the text is the prefix alone.  2-4 reads the rest of the map from here, with a text of its own for the failed handshake.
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

**Measured on 2026-12-05** by 1-5b, through the session's prepare, on `mysql:9.7.4.1`, `mysql:8.4.13.1`, `mariadb:12.3.4` and `mariadb:10.11.20`.  A MySQL parameter typed as a string is `VAR_STRING(65532)` with character set 255 (utf8mb4) and flags 0, so `varchar(16383)`, beside a utf8mb4 column; beside a `VARCHAR` or `CHAR` column of latin1 or ascii it is `VAR_STRING(262140)`, so `varchar(65535)`, and beside one of utf8mb3 `VAR_STRING(87380)`, so `varchar(21845)`, each with character set 255 and flags 0 (the review of 1-5b, on `mysql:9.7.4.1` and `mysql:8.4.13.1`, through a temporary container test that was not kept); one typed as a number is `LONGLONG(21)` with character set 63 and flags 128 (binary), and `LIMIT ?` has flags 160 (binary, unsigned).  Every MariaDB parameter is `NULL(0)` with character set 63 and flags 128.  `SELECT id * ? AS scaled FROM integer_values` gives the column `LONGLONG(31)` on MySQL and `DOUBLE(17)` on MariaDB, flags 128 on both.

**Held.**  The table above and MariaDB's `NULL` for every parameter, on the four images.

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

### Errors a describe meets

**Measured on 2026-12-13** by 2-4: each image's message formats, from `perror` on MariaDB's images (1000 to 4300) and from MySQL's `errmsg.sys` read in the order of `performance_schema.events_errors_summary_global_by_error`, each format searched for a user, a host, a role, a definer, an account, an authorization id, a proxy or an `@`, and read; a `SQL SECURITY DEFINER` view whose definer was dropped, prepared with `PREPARE` as `root` and as an account with `SELECT` on the view alone; a statement time limit on a slow `SELECT` and on a prepare; and the message templates of `MySqlConnector` 3.0.0, read by reflection of its `LoggerMessageAttribute`s and its strings.

```text
formats that name an account with its host ('%s'@'%s')
  both, the same ER_ name   1044 1045 1142 1143 1211 1370 1448 1449 1698 1873
                            1448 on My8.4, My9.7 and Ma10.11 only; from Ma11.4 its text names no account
                            1449 ER_NO_SUCH_USER: the definer's text, but "The user '%s'@'%s' does not exist" on Ma12.3
  MySQL alone (8.4, 9.7)    3118 3211 3212 3639 3878 3894 3895 3914 3955 4060 4064 4102 6126 6127
  MariaDB alone (10.11-12.3) 1275 (MySQL keeps an obsolete text with no name)  1446 (12.3 alone)  1973 1974
formats that name a user, a host or an account another way (`%s`@`%s`, for user '%s' on host '%s', a user or a host
alone, an account through one %s)
  both, the same ER_ name   1080 1129 1130 1141 1147 1152 1184 1203 1226 1396 1403
  MySQL alone               3162 3163 3232 3523 3524 3530 3531 3628 3638 3879 3880 3897 3925 3926 3928 3946 4005 4006 4027
  MariaDB alone             1700 1959 1961 1962 4227 (12.3 alone)
  My9.7's section from 6000 holds texts past 6141 whose numbers this reading could not tie to their names, among
  them five that name a user or an account (offline mode set by a user, trimmed spaces of an account, an audit
  filter of a user, default roles and users of CREATE and ALTER USER IF [NOT] EXISTS); none is a prepare's
SET DEFAULT ROLE of a role never granted, prepared by an account that may read mysql.*
  Ma12.3, Ma10.11           1959/OP000 "User `u`@`%` has not been granted role `r`"
  1446 ER_MALFORMED_DEFINER: Ma12.3 "The user specified as a definer ('%s'@'%s') does not exist";
                             Ma10.11-11.8 "Invalid definer"; MySQL "Definer is not fully qualified"
a view whose definer was dropped, prepared
  as root                   My8.4, My9.7, Ma10.11  1449/HY000   Ma12.3  1446/HY000   "... ('gone'@'%') does not exist"
  as an account with SELECT on the view alone   all four  1045/28000 "Access denied for user 'lim'@'%' (using password: YES)"
a statement time limit
  My  SET SESSION max_execution_time=1, a slow SELECT     3024/HY000 "Query execution was interrupted, maximum statement execution time exceeded"
      PREPARE of the same text                             prepared
  Ma  SET SESSION max_statement_time=0.001, a slow SELECT  1969/70100 ("execution time limit 0.001 sec exceeded" on 12.3)
      SELECT VERSION(), DATABASE()                          answered
  3024 on MariaDB is ER_UNUSED_1; 1969 on MySQL has no message
MySqlConnector 3.0.0 templates
  1002 Data source {DataSourceId} created with pool {PoolId} and no name        1003 ... with no pool and no name
  2002 Session {SessionId} resetting connection    2018 ... reset connection    2005 ... closing stream/socket
  2104 Session {SessionId} made connection; server version {ServerVersion}; connection ID {ConnectionId}; supports: ... (booleans)
  3013 Pool {PoolId} clearing connection pool      3014 ... disposing connection pool
  3017 Pool {PoolId} found session {SessionId} to clean up
  3018 Pool {PoolId} has no pooled session available; created new session {SessionId}
  3001 Creating new connection pool {PoolId} for {ConnectionString}
  2122, 2126 ... IP address {IpAddress} ... host name {HostName} ...           2006 got error payload: {ErrorCode}, {State}, {Message}
  2204, 2205 ... for: {CommandText}
```

**New.**  Every shared number keeps one SQLSTATE on every image, so the number alone chooses a text.  A reading for `'%s'@'%s'` alone missed the formats that write an account another way; `1959` is one a prepare gives, and the others were raised only at execution.  Past the shared numbers the engines gave numbers to different errors, and a dropped definer is `1446` on MariaDB 12.3 where it is `1449` elsewhere, so the numbers of one engine alone are its flavour's.  A statement time limit stops an executing statement and not a prepare, and did not stop `open`'s quick `SELECT`: too uneven for a test against a server.  The ids that the describer's allowlist forwards hold numbers, a version, booleans or a fixed text; `3001`, `2122`, `2126`, `2006`, `2204` and `2205` hold the connection string, the host, the server's message or the SQL text.

## Part 3: Generated code

**Measured on 2026-12-04** by 0-1b, on the same machine and Docker as the head (macOS 27.2.1, Apple M3 Max arm64, Docker 29.8.2, .NET SDK 10.0.401), through a throwaway console program targeting `net8.0` and run on .NET 8.0.16, which was not kept.  It was built once per driver version from one source: over `MySqlConnector` 2.5.0, the proposed floor, and 3.0.0, the tool's pin, for every section, over 2.2.7, 2.3.0 and 2.4.0 as well for [the floor](#the-floor), and with NetTopologySuite 2.6.0.  It ran on the four default and floor images, and on Ma11.4 and Ma11.8 where a section's answer differed between Ma10.11 and Ma12.3 or the spec asked for them.  Its schema is [`probes/schema.md`](probes/schema.md); a table a section made for itself is given in that section.  Every parameter came from `CreateParameter()`, on a command or on a batch command, with `ParameterName` and `Value` set and nothing else, and every command ran unprepared under the driver's default connection string, as generated code runs, unless a section says otherwise.

Each section gives what was run, the condensed output per server and driver, and a verdict against the research or, where the research said nothing, against the review of 2026-12-04 that [phase 3's briefs](phase-3-generator.md) quote or the spec's expectation.  Servers are labelled as in part 1; "all four" means My8.4, My9.7, Ma10.11 and Ma12.3 alike, and "both drivers" 2.5.0 and 3.0.0.

### Reads

A table `b_reads` with the 36 column definitions of `customers`, one row with every column set and one with every nullable column `NULL`, read by `SELECT * FROM b_reads WHERE id = <n>` on a fresh connection, unprepared, then again prepared.  For each column: `GetFieldType`, `GetDataTypeName`, `GetValue`, and `GetFieldValue<T>` for the research map's type and each alternative the spec names, on the value and on `NULL`.  On MariaDB the same of a copy of `maria_types` (`UUID`, `INET4`, `INET6`).  Session `time_zone` `SYSTEM` (UTC in the images).

```text
all four, unprepared and prepared the same, both drivers the same but for the text of InvalidCastException
column              GetFieldType  reads of the value
id INT              Int32     <int> 1
name, email VARCHAR String    <string> "Ada"
status ENUM         String    <string> "active"                       DataTypeName ENUM
tags SET            String    <string> "a,c"                          DataTypeName SET
active TINYINT(1)   Boolean   <bool> True; <sbyte> 1                  DataTypeName BOOL
flag BOOL           Boolean   <bool> True; <sbyte> 1
tiny TINYINT        SByte     <sbyte> -5
utiny ... UNSIGNED  Byte      <byte> 250
small SMALLINT      Int16     <short> -30000;   usmall UInt16 <ushort> 65000
medium MEDIUMINT    Int32     <int> -8000000;   umedium UInt32 <uint> 16000000
score INT UNSIGNED  UInt32    <uint> 4000000000
sbig BIGINT         Int64     <long> -9000000000000000000;   big UInt64 <ulong> 18000000000000000000
bits BIT(8)         UInt64    <ulong> 165
bit1 BIT(1)         UInt64    <ulong> 1; <bool> True
price DECIMAL(10,2) Decimal   <decimal> 12345678.91
wide DECIMAL(65,30) Decimal   <decimal> 1.5000000000000000000000000000; <MySqlDecimal> 1.500000000000000000000000000000
f FLOAT             Single    <float> 1.25;   d DOUBLE Double <double> 2.5
born DATE           DateTime  <DateOnly> 2026-01-02; <DateTime> 2026-01-02T00:00:00 (Unspecified)
t TIME(3)           TimeSpan  <TimeSpan> 10:11:12.345; <TimeOnly> 10:11:12.345
created DATETIME(6) DateTime  <DateTime> 2026-01-02T03:04:05.123456 (Unspecified)
ts TIMESTAMP(3)     DateTime  <DateTime> 2026-01-02T03:04:05.678 (Unspecified); <DateTimeOffset> 2026-01-02T03:04:05.678+00:00
yr YEAR             Int32     <int> 2026; <short> 2026   (Ma10.11 and Ma12.3 too, from the table column)
code CHAR(3)        String    <string> "abc";   note TEXT String <string> "some text" (DataTypeName VARCHAR)
g CHAR(36)          Guid      <Guid> 00112233-4455-6677-8899-aabbccddeeff; <string> InvalidCastException "Can't convert Guid to String"
bin BINARY(16)      Byte[]    <byte[]> 0x00112233445566778899AABBCCDDEEFF; <Guid> 33221100-5544-7766-8899-aabbccddeeff
vbin VARBINARY(64), data BLOB   Byte[]  <byte[]> 0x0102, 0xDEADBEEF
doc JSON            String    <string> {"a": 1}   DataTypeName JSON on My, VARCHAR on Ma
geo GEOMETRY, pt POINT  Byte[]  <byte[]> 25 bytes, 0x00000000 0101000000..
Ma10.11, Ma12.3, maria_types:
u UUID              Guid      <Guid> 00112233-4455-6677-8899-aabbccddeeff; <string> InvalidCastException   DataTypeName CHAR(36)
i4 INET4            String    <string> "192.0.2.1"     DataTypeName CHAR(15)
i6 INET6            String    <string> "2001:db8::1"   DataTypeName CHAR(39)
NULL, every nullable column and every <T> above: GetValue DBNull; GetFieldValue<T> InvalidCastException
  3.0.0  "Can't convert NULL to <the column's type> for column '<c>' (ordinal <n>)", e.g. "to DateTime" for <DateOnly>
         (TIME, and <byte[]> of the binary and spatial columns: the 2.5.0 text)
  2.5.0  "Unable to cast object of type 'System.DBNull' to type '<T>'"
```

**Held with a difference.**  The research's map reads, every type and every alternative it names, on both engines, both drivers and both protocols, and `YEAR`, which the research could not read on MariaDB, reads as `int` and `short` from a table column there.  The difference: `GetFieldType` of `DATE` is `DateTime`, not the map's `DateOnly`, so the map's `DateOnly` is a conversion `GetFieldValue<DateOnly>` makes and not the driver's runtime type; a probe or a test that compares the map with `GetFieldType` will see `DateTime`.  A `DECIMAL(65,30)` holding a value that fits reads as `decimal` ([Wide decimals](#wide-decimals) says where it does not).  `GetFieldValue<T>` of a `NULL` throws `InvalidCastException` for every `T`, reference types included, so generated code tests `IsDBNull` first.  This concerns 3-1a.

### Booleans and GUIDs

A table `b_guids` with `tb TINYINT(1)` = 1, `tb2 TINYINT(1)` = 2, `g CHAR(36)` = `'00112233-4455-6677-8899-aabbccddeeff'`, `bin BINARY(16)` and `vb VARBINARY(16)` = `0x00112233445566778899AABBCCDDEEFF`, and on MariaDB `u UUID` = the same GUID; and `SELECT UUID()`.  Each read under the default connection string, `TreatTinyAsBoolean=false`, each `GuidFormat` (`Default`, `None`, `Char36`, `Char32`, `Binary16`, `TimeSwapBinary16`, `LittleEndianBinary16`) and `OldGuids=true`, ten settings in all, unprepared and prepared, on a fresh connection each.  The format is spelled `TimeSwapBinary16`: `GuidFormat=TimeSwappedBinary16` throws `ArgumentException` "Requested value 'TimeSwappedBinary16' was not found." at open.

```text
all four, unprepared and prepared the same; both drivers the same but for VARBINARY(16), below
TINYINT(1)     default and every GuidFormat: FieldType Boolean; tb <bool> True <sbyte> 1; tb2 <bool> True <sbyte> 1
               TreatTinyAsBoolean=false:     FieldType SByte;   tb <bool> True <sbyte> 1; tb2 <bool> True <sbyte> 2
CHAR(36) g     (default), TreatTinyAsBoolean=false, Default, Char36:  FieldType Guid; <Guid> reads; <string> InvalidCastException
               None, Char32, Binary16, TimeSwapBinary16, LittleEndianBinary16, OldGuids=true:
                                                                      FieldType String; <Guid> reads; <string> reads
               <Guid> 00112233-4455-6677-8899-aabbccddeeff under every setting
BINARY(16)     (default), TreatTinyAsBoolean=false, Default, None, Char36, Char32:
                 FieldType Byte[]; <byte[]> reads; <Guid> 33221100-5544-7766-8899-aabbccddeeff
               Binary16:             FieldType Guid; <byte[]> InvalidCastException; <Guid> 00112233-4455-6677-8899-aabbccddeeff
               TimeSwapBinary16:     FieldType Guid; <byte[]> InvalidCastException; <Guid> 44556677-2233-0011-8899-aabbccddeeff
               LittleEndianBinary16: FieldType Guid; <byte[]> InvalidCastException; <Guid> 33221100-5544-7766-8899-aabbccddeeff
               OldGuids=true:        FieldType Guid; <byte[]> InvalidCastException; <Guid> 33221100-5544-7766-8899-aabbccddeeff
VARBINARY(16)  3.0.0, every setting: FieldType Byte[]; <byte[]> reads; <Guid> reads, the value BINARY(16) gives under that setting
               2.5.0, as 3.0.0 except under Binary16, TimeSwapBinary16, LittleEndianBinary16, OldGuids=true:
                 FieldType Guid, DataTypeName CHAR(36); <byte[]> InvalidCastException; <Guid> as BINARY(16)
UUID u (Ma)    (default), TreatTinyAsBoolean=false, Default, Char36: FieldType Guid; <Guid> reads; <string> InvalidCastException
               the other six settings: FieldType String; <Guid> reads; <string> reads
UUID() expr    Ma10.11, Ma12.3: DataTypeName CHAR(36), then as the UUID column above under every setting
               My8.4, My9.7: DataTypeName VARCHAR; FieldType String under every setting; <Guid> reads; <string> reads
```

**Held.**  The outline's calls hold under every setting measured: `GetFieldValue<bool>` reads `TINYINT(1)` under either `TreatTinyAsBoolean`, `<Guid>` reads `CHAR(36)` under every `GuidFormat` and `OldGuids`, and `<Guid>` reads MariaDB's `UUID` column and `UUID()` expression under every setting.  Three things generated code and the manual must know.  `GetFieldValue<sbyte>` of a `TINYINT(1)` holding 2 reads 1 under the default `TreatTinyAsBoolean`, so an override of such a column to `sbyte` loses its value unless the connection string turns the option off.  `BINARY(16)` read as `byte[]` throws under `Binary16`, `TimeSwapBinary16`, `LittleEndianBinary16` and `OldGuids=true`, and read as `Guid` gives three different values by setting.  On 2.5.0 `VARBINARY(16)` behaves as `BINARY(16)` under those four settings and its `byte[]` read throws; on 3.0.0 it stays `byte[]` (#1691).  This concerns 3-1a, 3-8 and [the floor](#the-floor).

### The review's reads, again

The review's claims of 2026-12-04, measured again on both drivers by the code of [Booleans and GUIDs](#booleans-and-guids) and [Wide decimals](#wide-decimals): the five string readers (`GetFieldValue<string>`, `GetString`, `GetChars`, `GetStream`, `GetTextReader`) and `<Guid>`/`GetGuid` on `CHAR(36)` holding a GUID and holding `'not a guid at all, thirty-six chars!'`, under every setting; `UUID()` on MariaDB; `BINARY(16)` as `byte[]`; a `DECIMAL(65,30)` of 40 digits as `string`.

```text
all four, unprepared and prepared the same
CHAR(36) GUID, default string: <string>, GetString, GetChars, GetTextReader InvalidCastException
                                 3.0.0 "Can't convert Guid to String for column 'g' (ordinal 2)"
                                 2.5.0 "Unable to cast object of type 'System.Guid' to type 'System.String'."
                               GetStream InvalidCastException  3.0.0 "Can't convert Guid to Stream ..."  2.5.0 "Can't convert String to bytes."
<Guid> on CHAR(36): reads under (default), Default, None, Char36, Char32, Binary16, TimeSwapBinary16, LittleEndianBinary16, OldGuids=true
CHAR(36) non-GUID text, (default), TreatTinyAsBoolean=false, Default, Char36:
    GetValue, <string>, GetString, GetChars, GetTextReader, <Guid>, GetGuid
      FormatException "Could not parse CHAR(36) value as Guid: not a guid at all, thirty-six chars!"
    GetStream InvalidCastException
  the other six settings: the string readers read the text; <Guid>, GetGuid InvalidCastException "Can't convert String to Guid"
UUID() on Ma10.11, Ma12.3: DataTypeName CHAR(36), FieldType Guid under the default string, the same reads as a CHAR(36) column
BINARY(16) as byte[]: InvalidCastException under Binary16, TimeSwapBinary16, LittleEndianBinary16, OldGuids=true; reads otherwise
DECIMAL(65,30) of 40 digits: <string>, GetString FormatException; <MySqlDecimal> reads every digit
DECIMAL(65,30) holding a value that fits decimal: <string>, GetString InvalidCastException
                                 3.0.0 "Can't convert NewDecimal to String"  2.5.0 "Unable to cast object of type 'System.Decimal' to type 'System.String'."
VARBINARY(16) as byte[] under GuidFormat=Binary16: 2.5.0 InvalidCastException (read as Guid); 3.0.0 reads
```

**Held with a difference.**  Every claim holds on the pins, except that `GetStream` of a `CHAR(36)` holding non-GUID text throws `InvalidCastException`, not `FormatException`; `GetStream` refuses every text column under every setting, so it is no reader of text at all.  `BINARY(16)` as `byte[]` throws under `TimeSwapBinary16` and `LittleEndianBinary16` too.  A wide `DECIMAL` read as `string` throws `FormatException` when the value overflows `decimal` and `InvalidCastException` when it fits, so no override to `string` reads it.  New: 2.5.0 reads a `VARBINARY(16)` as `Guid` under the four binary formats, where 3.0.0 reads `byte[]`.  Decision 11 (`CHAR(36)` as `Guid`) and the override to `MySqlDecimal` alone stand.  This concerns 3-1a, 3-8 and [the floor](#the-floor).

### Wide decimals

A table `b_wide (id INT, w DECIMAL(65,30))` holding 1234567890123456789012345678901234.567890 (40 digits), 99999999999999999999999999999 (29 digits, above `decimal.MaxValue`), 0.123456789012345678901234567891 (30 significant digits), 1234567890123456789.123456789, 1.5 and `NULL`.  `SELECT id, w, CAST(w AS CHAR) FROM b_wide`, unprepared and prepared: `GetFieldType`, `GetValue`, `<decimal>`, `<MySqlDecimal>`, `<string>`, `GetString`, `<double>`, `MySqlDecimal.Value`, and whether `MySqlDecimal.ToString()` equals `CAST(w AS CHAR)`.

```text
all four, unprepared and prepared the same, both drivers the same but for the text of InvalidCastException
FieldType Decimal on every row
40 digits   GetValue, <decimal>, <string>, GetString, <double>: FormatException "One of the identified items was in an invalid format."
            <MySqlDecimal> 1234567890123456789012345678901234.567890000000000000000000000000 (== CAST(w AS CHAR): True)
            MySqlDecimal.Value OverflowException "Value was either too large or too small for a Decimal."
29 nines    the same as 40 digits; <MySqlDecimal> 99999999999999999999999999999.000000000000000000000000000000 (== CAST: True)
30 digits   <decimal> 0.1234567890123456789012345679, no exception; <MySqlDecimal> 0.123456789012345678901234567891 (== CAST: True)
            <string>, GetString InvalidCastException; <double> 0.12345678901234569
1234567890123456789.123456789
            <decimal> 1234567890123456789.1234567890; <MySqlDecimal> exact; <string> InvalidCastException
1.5         <decimal> 1.5000000000000000000000000000; <MySqlDecimal> 1.500000000000000000000000000000; <string> InvalidCastException
NULL        every reader InvalidCastException
```

**Held, with a new finding.**  A value past `decimal`'s range throws `FormatException` from `<decimal>`, `<string>`, `GetString` and `GetValue` alike; `MySqlDecimal` keeps every digit, its text equal to the server's on every row, and `<string>` never reads.  New: a value within `decimal`'s range but with more significant digits than `decimal` holds is rounded silently, 0.123456789012345678901234567891 reading as 0.1234567890123456789012345679 with no error.  So the map's `decimal` for a column wider than 28 digits does not only throw: it may also lose digits without a sign, and the manual's limit says both.  This concerns 3-8 and "Limits the manual states".

### Zero dates

A table `b_zero (id INT, d DATE, dt DATETIME)` with `'0000-00-00'` and `'0000-00-00 00:00:00'` inserted under the server's default `sql_mode` (on MySQL, where that is refused, again under `SET SESSION sql_mode = ''`), then `SELECT d, dt` under the default string, `ConvertZeroDateTime=true` and `AllowZeroDateTime=true`, unprepared and prepared: `GetFieldType`, `IsDBNull`, `GetValue`, `<DateOnly>`, `<DateTime>`, `<MySqlDateTime>`.

```text
insert     Ma10.11, Ma12.3: default sql_mode accepts it; CAST('0000-00-00' AS DATE) IS NULL 0
           My8.4, My9.7: MySqlException 1292/22007 "Incorrect date value: '0000-00-00' for column 'd' at row 1";
                         accepted under sql_mode ''; CAST('0000-00-00' AS DATE) IS NULL 1
reads: all four the same, DATE and DATETIME the same, both drivers the same
(default)                 FieldType DateTime; IsDBNull False; GetValue, <DateOnly>, <DateTime>, <MySqlDateTime> InvalidCastException
                            unprepared "Unable to convert MySQL date/time to System.DateTime, set AllowZeroDateTime=True or
                                        ConvertZeroDateTime=True in the connection string. See https://mysqlconnecto.." (cut by the probe)
                            prepared   "Unable to convert MySQL date/time to System.DateTime."
ConvertZeroDateTime=true  FieldType DateTime; GetValue DateTime 0001-01-01T00:00:00; <DateOnly> 0001-01-01; <DateTime> 0001-01-01T00:00:00;
                          <MySqlDateTime> InvalidCastException
AllowZeroDateTime=true    FieldType MySqlDateTime; GetValue MySqlDateTime 0000-00-00; <MySqlDateTime> reads;
                          <DateOnly>, <DateTime> MySqlConversionException "Cannot convert MySqlDateTime to DateTime when IsValidDateTime is false."
```

**Held with a difference.**  The research: on MariaDB a zero date is legal and "converting one to `DateTime` throws unless the user's connection string says `ConvertZeroDateTime` or `AllowZeroDateTime`".  It throws `InvalidCastException` under the default string, but only `ConvertZeroDateTime=true` makes the map's `DateOnly` and `DateTime` read, as `0001-01-01`; under `AllowZeroDateTime=true` they still throw, now `MySqlConversionException`, and only `MySqlDateTime` reads.  The prepared protocol's message drops the hint about the options.  MySQL refuses to store the value under its default mode, but reads one stored under a looser mode the same way.  The manual's limit names `ConvertZeroDateTime`, not `AllowZeroDateTime`, as the option that makes the map's types read.  This concerns 3-8.

### Binding

A table `b_bind` with one nullable column of each type of the map (`TINYINT(1)`, `BIT(1)`, `TINYINT` and `UNSIGNED`, `SMALLINT` and `UNSIGNED`, `MEDIUMINT`, `INT` and `UNSIGNED`, `BIGINT` and `UNSIGNED`, `BIT(64)`, `YEAR`, `DECIMAL(10,2)`, `DECIMAL(65,30)`, `FLOAT`, `DOUBLE`, `DATE`, `TIME(6)`, `DATETIME(6)`, `TIMESTAMP(6)`, `VARCHAR(100)`, `TEXT`, `ENUM`, `CHAR(36)`, `BINARY(16)`, `VARBINARY(64)`, `BLOB`, `JSON`, and on MariaDB `UUID`).  Each value is bound into `INSERT INTO b_bind (id, <col>) VALUES (<id>, @v)` on a command and on a batch command (`CreateBatchCommand()`, `CreateParameter()` on it), unprepared and with `Prepare()`, a fresh connection each; then read back on a fresh connection with `GetFieldValue<T>` of the bound type and the server's text (`CAST(col AS CHAR)`, or `HEX(col)` for binary and `BIT`).  Then the same with `((MySqlParameter)p).MySqlDbType` set: `Guid` as `Guid` and `String` (into `CHAR(36)` and `UUID`) and as `Guid` and `Binary` (into `BINARY(16)`), `DateOnly` as `Date`, `TimeOnly` and `TimeSpan` as `Time`, JSON text as `JSON`, `bool` as `Bit` and `Bool` into `BIT(1)`, `ulong` as `UInt64` and as `Bit` into `BIT(64)`, `decimal` as `Decimal` and `NewDecimal`, and `DBNull` under seven of those types.  Session `time_zone` `SYSTEM` (UTC); the client's local offset -05:00.  `ReadOnlyMemory<float>` into `VECTOR` is in [`VECTOR`](#vector): it binds by value from 2.5.0.  Last, a `Guid` by value alone into a table `b_guidbind` of `BINARY(16)`, `CHAR(36)`, `VARBINARY(16)` and, on MariaDB, `UUID`, on a command, unprepared and with `Prepare()`, a fresh connection each, under the default connection string, each `GuidFormat` and `OldGuids=true`; read back on a fresh connection under the same string with `HEX(col)`, `CAST(col AS CHAR)`, `GetFieldValue<Guid>` and `GetValue`.  The GUID is `00112233-4455-6677-8899-aabbccddeeff` (G below), and into `CHAR(36)` also `41424344-4546-4748-494a-4b4c4d4e4f50` (G2), whose 16 bytes are valid UTF-8, `ABCDEFGHIJKLMNOP`.

```text
all four, command and batch command alike, both drivers the same; unprepared and prepared the same unless said
by value, round-trips (read back equal to the value bound):
  bool -> TINYINT(1) and -> BIT(1); sbyte; byte; short; ushort; int -> MEDIUMINT, INT, YEAR; uint; long; ulong -> BIGINT UNSIGNED and -> BIT(64);
  decimal 12345678.91 -> DECIMAL(10,2); decimal 1.5 and 0.1234567890123456789012345679 -> DECIMAL(65,30);
  MySqlDecimal of 40 digits -> DECIMAL(65,30) (stored 1234567890123456789012345678901234.567890000..., read back equal);
  float 1.25, 0.1; double 2.5, 0.1, 1e300; DateOnly; TimeSpan 10:11:12.345, -01:02:03.5, 1.01:00:00 (stored 25:00:00.000000); TimeOnly;
  string with ' \ " é 😀 -> VARCHAR; string -> TEXT, ENUM, JSON; byte[] (00 27 5C 01 FF) -> VARBINARY, BLOB, BINARY(16);
  Guid -> CHAR(36); Guid -> UUID (Ma); DBNull -> INT
by value, changed on the way:
  DateTime(Unspecified) 03:04:05.1234567 -> DATETIME(6)   stored 03:04:05.123456, read 03:04:05.123456: the 7th digit dropped, not rounded
  DateTime(Utc), DateTime(Local) 03:04:05.678 -> DATETIME(6), TIMESTAMP(6)
                                    stored 2026-01-02 03:04:05.678000, the clock value whatever the Kind; read back Kind Unspecified
  DateTimeOffset 03:04:05.678+05:00 -> DATETIME(6), TIMESTAMP(6)
                                    stored 2026-01-01 22:04:05.678000 (the UTC clock); <DateTimeOffset> 2026-01-01T22:04:05.678+00:00
by value, refused:
  Guid -> BINARY(16)                MySqlException 1406/22001 "Data too long for column 'c_bin16' at row 1"
  double NaN -> DOUBLE              unprepared: MySqlException 1054/42S22 "Unknown column 'NaN' in 'field list'" (Ma: "in 'VALUES'")
                                    command prepared: MySqlException 1264/22003 "Out of range value for column 'c_d' at row 1"
a Guid by value on a command under each setting of the connection string, insert and read under it (UUID on Ma10.11, Ma12.3);
both drivers the same but for GetValue, last line:
  (default), Default, None, Char36, Char32:
    -> BINARY(16), VARBINARY(16)    MySqlException 1406/22001 "Data too long for column '<col>' at row 1"
    -> CHAR(36)                     G, G2 stored as text (Char32: no dashes); <Guid> reads each back equal
    -> UUID                         stored 00112233445566778899AABBCCDDEEFF; <Guid> reads it back equal
                                    None, prepared: MySqlException 1292/22007 "Incorrect uuid value: '00112233-4455-...'"
  Binary16, TimeSwapBinary16, LittleEndianBinary16, OldGuids=true:
    -> BINARY(16), VARBINARY(16)    G stored in the setting's byte order, below; <Guid> reads it back equal
    -> CHAR(36)                     G: MySqlException 1366 "Incorrect string value: '\x88\x99\xAA\xBB\xCC\xDD...' for column 'c_c36'" (My HY000, Ma 22007)
                                    G2: stored as 16 characters in the setting's byte order, below; <Guid> InvalidCastException
                                        "Can't convert String to Guid"
    -> UUID                         G stored in the setting's byte order, no error; <Guid> reads back the UUID those bytes spell
                                    stored HEX (G)                    UUID read back                        G2 in CHAR(36)
    Binary16                        00112233445566778899AABBCCDDEEFF  00112233-4455-6677-8899-aabbccddeeff  ABCDEFGHIJKLMNOP
    TimeSwapBinary16                66774455001122338899AABBCCDDEEFF  66774455-0011-2233-8899-aabbccddeeff  GHEFABCDIJKLMNOP
    LittleEndianBinary16, OldGuids  33221100554477668899AABBCCDDEEFF  33221100-5544-7766-8899-aabbccddeeff  DCBAFEHGIJKLMNOP
  GetValue: VARBINARY(16) under the four binary settings 2.5.0 Guid, 3.0.0 byte[]; UUID Guid under (default), Default, Char36, String otherwise
MySqlDbType set: every case stores and reads as by value, and refuses what by value refuses:
  Guid +Guid, +String -> CHAR(36), UUID      round-trip
  Guid +Guid, +Binary -> BINARY(16)          MySqlException 1406 "Data too long", as by value; +Binary under GuidFormat=Binary16 round-trips
  DateOnly +Date; TimeOnly +Time; TimeSpan +Time (all three values); string +JSON; bool +Bit, +Bool -> BIT(1);
  ulong +UInt64, +Bit; decimal +Decimal, +NewDecimal          round-trip
  DBNull +Guid, +Date, +Time, +UInt64, +NewDecimal            NULL stored
  DBNull +JSON    command prepared, Ma10.11, Ma12.3: MySqlException 1210/HY000 "Incorrect arguments to mysqld_stmt_execute"; otherwise NULL stored
  DBNull +Bit     command prepared, My8.4, My9.7: the same 1210; otherwise NULL stored
a batch command with Prepare() gave the unprepared result in each case where unprepared and prepared differ (NaN 1054, DBNull +JSON and +Bit stored)
```

**Did not hold.**  The research: untyped binding "works for most types", and "a typed binder (`MySqlDbType`) matters where the CLR value alone is ambiguous: a `Guid` stored as `CHAR(36)` or as `BINARY(16)`, `DateOnly`, JSON, and `bool` against `BIT`".  Under the default connection string every type of the map round-trips by value alone into its own column on both engines, `DateOnly`, JSON, `bool` into `BIT(1)`, `ulong` and `MySqlDecimal` included, and, unprepared, setting `MySqlDbType` changed nothing in any case measured: no value stored differently, no refusal went away (the text sent is the same, [The literal the driver writes](#the-literal-the-driver-writes)).  Prepared, it only did harm: a `NULL` with the type set to `JSON` (MariaDB) or `Bit` (MySQL) is refused (1210) on a command.  So a typed binder buys nothing for generated code, which runs unprepared.  The one ambiguity the research names is real, but `MySqlDbType` does not resolve it: a `Guid` into `BINARY(16)` or `VARBINARY(16)` is refused (1406) with or without the type under the default (`GuidFormat` unset or `Default`) and the text formats (`None`, `Char36`, `Char32`), and stores under each of the four binary settings, `Binary16`, `TimeSwapBinary16`, `LittleEndianBinary16` and `OldGuids=true`, each in its own byte order, reading back equal under the same string.  Each of those four refuses a `Guid` into `CHAR(36)` (1366) unless the GUID's 16 bytes are valid UTF-8, when it is stored as 16 characters that no longer read as a `Guid`.  A project with both kinds of column cannot bind both as `Guid` under one setting; a `BINARY(16)` key is bound as `byte[]` (or through a converter) under the default.  And three of the four change a `Guid` into MariaDB's `UUID` with no error: under `TimeSwapBinary16`, `LittleEndianBinary16` and `OldGuids=true` the column stores the bytes in the setting's order, a different UUID, and reads it back as that different `Guid`; under the default, the text formats and `Binary16` it round-trips.  Prepared, `GuidFormat=None` makes a `Guid` into `UUID` fail (1292).  Also: a `DateTime`'s `Kind` is ignored and its seventh fractional digit dropped, a `DateTimeOffset` is written as its UTC clock and read back at offset zero, and a `double` NaN is refused (1054 unprepared).  A batch command with `Prepare()` gives the unprepared result because its items reach the server as text ([A batch that runs prepared unasked](#a-batch-that-runs-prepared-unasked)).  This is the input of 3-2: the binder for both engines can bind by value alone; the `Guid` into `BINARY(16)` and into `UUID` cases need 3-2's decision and the manual's word, and the `DateTime` and `DateTimeOffset` behaviour concerns 3-6.

### Neutral emitted text (G18)

The forms the list methods emit, each on a fresh connection, unprepared and then prepared, on the seeded `customers` (ids 1, 2, 3): `SELECT 1 WHERE 1 IN (SELECT @p_0 WHERE 1 = 0)` with `@p_0` `DBNull` (and `int` 1), with `NOT IN`, and with `FROM DUAL` in both selects; `SELECT 1 WHERE 1 = 1` as the control; `... WHERE id IN (SELECT @ids_0 WHERE 1 = 0)` and `NOT IN`; the one-NULL form `id IN (@ids_0)` and `NOT IN` with `@ids_0` `DBNull`; the null test `(@ids IS NULL OR id IN (@ids_0, @ids_1))` with `@ids` `true` (a `bool` by value), and `(@ids IS NULL OR id IN (@ids_0))` with `@ids` `DBNull` or `true` and `@ids_0` `DBNull`; an empty list inside a `GROUP BY` expression (`SELECT id IN (SELECT @ids_0 WHERE 1 = 0) AS k, COUNT(*) ... GROUP BY id IN (SELECT @ids_0 WHERE 1 = 0)`, the same as a `CASE`), with the one-NULL form and a list of two, only in `GROUP BY`, and grouped by the alias `k`.  Then `SELECT COUNT(*) FROM customers WHERE id IN (@p_0, ..., @p_{n-1})`, `int` values, for n = 2, 1,000, 65,535, 65,536 and 300,000, unprepared and with `Prepare()`.

```text
all four unless said, both drivers the same, unprepared and prepared the same unless said
SELECT 1 WHERE 1 = 1                                         rows 1
SELECT 1 WHERE 1 IN (SELECT @p_0 WHERE 1 = 0)                rows 0 (p_0 DBNull or 1);  NOT IN: rows 1
  the same with FROM DUAL in both                            rows 0
id IN (SELECT @ids_0 WHERE 1 = 0)                            rows 0;  NOT IN: rows 3
id IN (@ids_0), ids_0 DBNull                                 rows 0;  NOT IN: rows 0
(@ids IS NULL OR id IN (@ids_0, @ids_1)), ids true, 1, 2     rows 2 [1; 2]
(@ids IS NULL OR id IN (@ids_0)), ids DBNull, ids_0 DBNull   rows 3
(@ids IS NULL OR id IN (@ids_0)), ids true, ids_0 DBNull     rows 0
(@ids IS NULL OR id IN (SELECT @ids_0 WHERE 1 = 0)), DBNull  rows 3
sql_mode   My8.4, My9.7: ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION
           Ma10.11, Ma12.3: STRICT_TRANS_TABLES,ERROR_FOR_DIVISION_BY_ZERO,NO_AUTO_CREATE_USER,NO_ENGINE_SUBSTITUTION
GROUP BY id IN (SELECT @ids_0 WHERE 1 = 0), and the CASE form
           My8.4, My9.7: MySqlException 1055/42000 "Expression #1 of SELECT list is not in GROUP BY clause and contains nonaggregated
                         column 'spike.customers.id' which is not functionally dependent on columns in GROUP BY clause; ..."
           Ma10.11, Ma12.3: rows 1 [0,3] (CASE: [out,3])
GROUP BY id IN (@ids_0), ids_0 DBNull
           unprepared: all four rows 1 [NULL,3];  prepared: My8.4, My9.7 1055; Ma rows 1 [NULL,3]
GROUP BY id IN (@ids_0, @ids_1), 1, 2
           unprepared: all four rows 2;  prepared: My8.4, My9.7 1055; Ma rows 2
GROUP BY only (not in the select list), empty-list form     rows 1 [3]
GROUP BY k (the alias), empty-list form                     rows 1 [0,3]
parameters  n        text chars  unprepared   prepared
            2        55          COUNT 2      COUNT 2
            1000     7,933       COUNT 3      COUNT 3
            65535    644,283     COUNT 3      COUNT 3
            65536    644,293     COUNT 3      Prepare() throws MySqlException 1390/HY000 "Prepared statement contains too many placeholders"
            300000   3,188,933   COUNT 3      Prepare() throws the same 1390
            the connection Open after each unprepared run
max_allowed_packet   My8.4, My9.7: 67108864;  Ma10.11, Ma12.3: 16777216
```

**Held with a difference.**  The emitted text is valid on both engines without `FROM DUAL`: `SELECT ... WHERE` with no `FROM` parses on all four, in the outer statement and in the empty-list subquery, and the null test gives every row for a null list and the listed rows otherwise.  The two empty forms differ under `NOT IN`: `NOT IN (SELECT @ids_0 WHERE 1 = 0)` keeps every row, `NOT IN (@ids_0)` with its `NULL` keeps none, so the one-NULL form is right only where the use is null-tolerant, as `ListSqlWriter` writes it.  As the review found, an empty list inside a `GROUP BY` expression fails on MySQL alone (1055), the `CASE` form too, while the same expression only in `GROUP BY`, or grouped by its alias, runs.  New: prepared, MySQL refuses the one-NULL form and a list of two in a `GROUP BY` expression too (1055), where unprepared they run, so on MySQL the failure is of any parameter there once prepared, and of the empty-list subquery in either mode.  65,535 is the limit of a prepared statement alone: `Prepare()` itself throws 1390 at 65,536; unprepared, 300,000 parameters (3.2 million characters of text) ran on every server, the bound being `max_allowed_packet`, 64 MiB on MySQL and 16 MiB on MariaDB ([Batch size](#batch-size)).  For 3-2: a `ListWriter.LimitOf` of 65,535 is safe, and stricter than the driver needs for generated code, which runs unprepared.  For the `GROUP BY` case three measured ways remain, 3-2's and the owner's to choose: refuse it at build, state it as a limit of MySQL, or write the one-NULL form there, as `ListSqlWriter` already does for an `EmptyIsNull` use; that form runs unprepared on all four (`[NULL,3]`), at the cost of an empty list's value in the select list being `NULL`, where the empty-list form gives 0 on MariaDB (`[0,3]`).

### The literal the driver writes

`SELECT @v AS lit_probe`, unprepared, a fresh connection for each value, with the general log turned on for the run (`SET GLOBAL log_output = 'TABLE'; SET GLOBAL general_log = 1`, put back to `0` and `FILE` in `finally`) and the text the server received read from `mysql.general_log` by the connection's thread id; then the value the query returned.  Each type of the map, the edge values the spec names, `GuidFormat=Binary16` and `Char32`, and the `MySqlDbType` settings of [Binding](#binding).

```text
all four, both drivers the same; the text between SELECT and AS lit_probe
bool                    true / false                      read back My Int64 1, Ma Int32 1
sbyte, byte, short, ushort, int, uint, long, ulong
                        -5, 250, -30000, 65000, 42, 4000000000, -9000000000000000000, 18000000000000000000
decimal                 12345678.91   1.5   1.0   5   -0.000001   0.1234567890123456789012345679   (the value's own scale)
float                   1.25   0.1   3E+38
double                  2.5   0.1   0.3333333333333333   1E+300   5
                        read back: 1.25, 0.1, 2.5, 1/3 as Decimal; 3E+38, 1E+300 as Double; 5 as My Int64, Ma Int32
double NaN, float NaN   NaN       -> MySqlException 1054/42S22 "Unknown column 'NaN' in 'field list'" (Ma: "in 'SELECT'")
double +Infinity        Infinity  -> MySqlException 1054 "Unknown column 'Infinity' ..."
DateOnly                timestamp('2026-01-02')                     read back DateTime 2026-01-02T00:00:00
DateTime, every Kind    timestamp('2026-01-02 03:04:05.678000')     no conversion for Utc or Local
DateTime .1234567       timestamp('2026-01-02 03:04:05.123456')     always six digits: 03:04:05 -> '03:04:05.000000'
DateTimeOffset          03:04:05.678+05:00 -> timestamp('2026-01-01 22:04:05.678000')   the UTC clock
TimeSpan                time '10:11:12.345000'   time '-1:02:03.500000'   time '25:00:00.000000'   time '838:59:59.000000'
TimeOnly                time '10:11:12.345000'                      read back TimeSpan
string                  'it''s a \\ back"slash é😀'   ''           (' doubled, \ doubled)
byte[] 00 27 5C 01 FF   _binary'\0''\\<0x01><0xFF>'                (NUL as \0, ' doubled, \ doubled, other bytes raw)
Guid (default)          '00112233-4455-6677-8899-aabbccddeeff'      read back String
Guid, GuidFormat=Char32 '00112233445566778899aabbccddeeff'
Guid, GuidFormat=Binary16  _binary'<the 16 bytes 00112233445566778899AABBCCDDEEFF, raw, NUL as \0>'
                        read back 3.0.0 Byte[16] 0x00112233...; 2.5.0 Guid 00112233-4455-... (2.5.0's VARBINARY reading)
ReadOnlyMemory<float>   _binary'<12 bytes 0000C03F0000004000004040>'
DBNull, null            NULL
MySqlDbType set: the same text as by value in every case
  Guid +Guid, +Binary -> '00112233-4455-...';  DateOnly +Date -> timestamp('2026-01-02');  TimeOnly, TimeSpan +Time -> time '10:11:12.345000';
  string +JSON -> '{"a": 1}';  bool +Bit -> true;  ulong +UInt64, +Bit -> 18000000000000000000;  decimal +Decimal, +NewDecimal -> 12345678.91;
  int +String -> 42
(Ma's log shows 😀 as the text \xF0\x9F\x98\x80, its log column being utf8mb3; the value read back is the same on all four)
```

**Held, with new findings.**  The research: unprepared commands have their values "interpolated client-side as literals".  They are, and the forms are new: numbers as invariant text with no type marker, so `1.25` and `0.1` from a `float` or a `double` are exact-decimal literals the server types `DECIMAL`, and only an exponent (`3E+38`) makes a `DOUBLE`; a `decimal` keeps its scale (`1.0`, `5`); `bool` as `true` and `false`; `DateOnly` and `DateTime` inside `timestamp(...)`, which the server types `DATETIME`, every `Kind` written as its clock value, the fraction cut to six digits; a `DateTimeOffset` converted to its UTC clock; `TimeSpan` and `TimeOnly` as `time '...'` in hours past 24; a `Guid` as its 36-character text under the default `GuidFormat`, which is why it cannot go into `BINARY(16)`; and `MySqlDbType` never changes the text.  `NaN` and `Infinity` are written bare and refused as unknown columns (1054), so a `double` or `float` NaN cannot be sent.  For 2-5, the type of a column computed from a parameter follows these literals ([A column computed from a parameter](#a-column-computed-from-a-parameter)); for 3-2 and 3-6, the `Guid`, `DateTime` and NaN cases above.

### `TIMESTAMP` and time zones

A table `b_tszone (id INT PRIMARY KEY, ts TIMESTAMP(3) NULL)`.  On a fresh connection, `SET time_zone` to `'+00:00'`, `'+05:00'` or `'America/New_York'`, then `INSERT INTO b_tszone (id, ts) VALUES (<id>, @v)`: a `DateTime` 2026-01-15 12:00:00.123 of each `Kind` (`Utc`, `Local`, `Unspecified`), a `DateTimeOffset` of the same instant at `+00:00` and at `+05:00` (17:00:00.123+05:00), a `DateTime` (`Utc`) and a `DateTimeOffset` (`+00:00`) of 2026-03-08 02:30:00, whose clock falls in New York's spring-forward gap (02:00 to 03:00 that day), and a `DateTime` (`Utc`) of 2026-11-01 01:30:00, a clock New York has twice.  Then, in the same session, `UNIX_TIMESTAMP(ts)`, `CAST(ts AS CHAR)`, and `ts` by `GetFieldValue<DateTime>` and `<DateTimeOffset>`; and `CAST(ts AS CHAR)` on a second connection with `time_zone` `'+00:00'` (the stored instant in UTC).  Unprepared; the three `DateTime` (`Utc`) values again with `Prepare()`; all values again under `DateTimeKind=Utc`.  The client's zone is America/New_York (-05:00 in January).  Every image has its zone tables loaded by the image (`mysql.time_zone_name`: My8.4 and My9.7 1,795 rows, Ma10.11 1,793, Ma12.3 498; `CONVERT_TZ('2026-03-08 12:00:00','America/New_York','+00:00')` gives 16:00:00 on all four), so none was loaded by hand.  Server `time_zone` `SYSTEM`, `system_time_zone` `UTC`.

```text
all four the same, both drivers the same; unprepared and prepared the same
intended instant: 2026-01-15 12:00:00.123 UTC = unix 1768478400.123 (Local 12:00 = 17:00 UTC = 1768496400.123)
                                   stored UNIX_TIMESTAMP / as UTC
time_zone '+00:00'
  DateTime Utc, Unspecified        1768478400.123  12:00:00.123     right
  DateTime Local                   1768478400.123  12:00:00.123     5 h off (the clock 12:00 taken as UTC, not 17:00)
  DateTimeOffset +00:00, +05:00    1768478400.123  12:00:00.123     right
  gap clock 03-08 02:30 (DT, DTO)  1772937000      02:30:00         right
time_zone '+05:00'
  every value of 01-15             1768460400.123  07:00:00.123     5 h early (the clock 12:00 read as +05:00); Local, DTO +05:00 alike
  gap clock 03-08 02:30            1772919000      03-07 21:30:00   5 h early
time_zone 'America/New_York'
  every value of 01-15             1768496400.123  17:00:00.123     5 h late (12:00 read as EST)
  gap clock 03-08 02:30, DateTime and DateTimeOffset, unprepared and prepared:
        MySqlException 1292/22007 "Incorrect datetime value: '2026-03-08 02:30:00.000' for column 'ts' at row 1"
        (Ma: "'2026-03-08 02:30:00' for column `spike`.`b_tszone`.`ts` at row 1")
  overlap clock 11-01 01:30        1793511000      05:30:00         the first 01:30 (EDT, -04:00); 4 h late
read back, in the session that wrote it, every zone:
  CAST(ts AS CHAR)                 the clock written ("2026-01-15 12:00:00.123"), whatever the zone
  <DateTime>                       DateTime(Unspecified) 2026-01-15T12:00:00.123: the session's clock
  <DateTimeOffset>                 DateTimeOffset 2026-01-15T12:00:00.123+00:00: the session's clock labelled +00:00,
                                   so under '+05:00' or New York it names a different instant from the one stored
DateTimeKind=Utc in the connection string
  DateTime Local                   MySqlException[0/ None] "DateTime.Kind must not be Local when DateTimeKind setting is Utc (parameter name: @v)"
  every other value                stored as above for each zone (the same instants, the same 1292 in the gap)
  <DateTime>                       DateTime(Utc) of the session's clock
```

**Held.**  The review: the driver writes a bare clock literal, so under `+05:00` the stored instant is five hours off, and inside a gap the write fails with 1292.  On all four, both drivers, prepared or not: a `TIMESTAMP` stores the parameter's clock as a time in the session's `time_zone`, so the stored instant is right only when that zone is UTC.  A `DateTimeOffset` is no escape: the driver turns it into its UTC clock ([The literal the driver writes](#the-literal-the-driver-writes)), which the session then reads in its own zone, so under `'+05:00'` it is five hours off too, and inside New York's gap it fails with 1292 as a `DateTime` does.  New: a `DateTime` of `Kind` `Local` is written as its clock even in a UTC session, so it is off by the client's offset (five hours here) whatever the server; an ambiguous clock at the autumn change is stored as its first (daylight) instant with no error; reading as `DateTimeOffset` gives the session's clock labelled `+00:00`, a wrong instant outside a UTC session; and `DateTimeKind=Utc` only labels what is read `Utc` and refuses a `Local` value, without changing what is stored.  For 3-6: an `Instant` for `TIMESTAMP` is right, both ways, only in a session whose `time_zone` is UTC (`'+00:00'`, or `SYSTEM` on a UTC server), as its brief says; nothing the generated code binds or reads can see the session's zone, so the limit is the manual's to state.

### `TIME` beyond a day

A table `b_time (id INT, t TIME(3))` with `'12:00:00'`, `'-01:02:03.5'`, `'25:00:00'`, `'838:59:59'`, `'-838:59:59'`, `'00:00:00'` and `'23:59:59.999'`, read by `GetValue`, `<TimeSpan>` and `<TimeOnly>`, unprepared and prepared.

```text
all four, unprepared and prepared the same, both drivers the same; FieldType TimeSpan
stored          <TimeSpan>       <TimeOnly>
12:00:00        12:00:00         12:00:00
00:00:00        00:00:00         00:00:00
23:59:59.999    23:59:59.999     23:59:59.999
-01:02:03.5     -01:02:03.5      ArgumentOutOfRangeException "Ticks must be between 0 and and TimeOnly.MaxValue.Ticks. (Parameter 'ticks')"
25:00:00        1.01:00:00       ArgumentOutOfRangeException (the same)
838:59:59       34.22:59:59      ArgumentOutOfRangeException (the same)
-838:59:59      -34.22:59:59     ArgumentOutOfRangeException (the same)
```

**Held.**  The research: `TimeOnly` reads, "but `TIME` ranges over ±838 hours, so `TimeSpan` is the safe map".  `TimeSpan` reads every value of the range; `TimeOnly` reads a value inside a day and throws `ArgumentOutOfRangeException`, not `InvalidCastException`, for a negative one or one past 24 hours.  For 3-6, a `LocalTime` built from `TimeOnly` has the same limit, and a `Duration` from `TimeSpan` covers the range.

### Reading a C# enum

A table `b_enum` with `e ENUM('new','active','closed')` = `'active'`, `n INT` = 2, `tn TINYINT` = 2, `v VARCHAR(10)` = `'Active'`, and a row of `NULL`s; `SELECT e, n, tn, v, e + 0`.  C# `enum ProbeStatus { New = 1, Active = 2, Closed = 3 }` (over `int`) and `ProbeStatusSByte` (the same over `sbyte`).  Read by `GetFieldValue<TEnum>`, by `Enum.Parse<ProbeStatus>(GetFieldValue<string>(i), ignoreCase)` and without `ignoreCase`, and by `(ProbeStatus)GetFieldValue<int>(i)`; unprepared and prepared.

```text
all four, unprepared and prepared the same, both drivers the same but for the text of InvalidCastException
e ENUM        <ProbeStatus> InvalidCastException "Unable to cast object of type 'System.String' to type 'Probe.ProbeStatus'."
              <int> InvalidCastException "Can't convert Enum to Int32"
              Enum.Parse(<string>, ignoreCase) Active;  Enum.Parse(<string>) ArgumentException "Requested value 'active' was not found."
n INT         <ProbeStatus> Active;  (ProbeStatus)<int> Active;  <ProbeStatusSByte> InvalidCastException
tn TINYINT    <ProbeStatus> InvalidCastException;  <ProbeStatusSByte> Active;  (ProbeStatus)<sbyte> Active
v VARCHAR     <ProbeStatus> InvalidCastException;  Enum.Parse(<string>) Active
e + 0         My8.4, My9.7: FieldType Double; <ProbeStatus> InvalidCastException
              Ma10.11, Ma12.3: FieldType Int32; <ProbeStatus> Active
NULL          every read InvalidCastException
```

**New.**  `GetFieldValue<TEnum>` reads only an integer column whose CLR type is the enum's underlying type: `INT` into an `int` enum, `TINYINT` into an `sbyte` enum.  An `ENUM` column never reads as a C# enum directly, nor as its index; a converter from `string` reads it, and needs `ignoreCase` when the labels are lower case and the members are not.  An integer column read through a converter from `int` (or the column's own type) and a cast works whatever the enum's underlying type.  `e + 0`, the usual way to get an `ENUM`'s index, is `DOUBLE` on MySQL and `INT` on MariaDB.  For 3-8's recipe: a converter from `string` for `ENUM` labels, and a converter from the column's integer type for an integer column, not `GetFieldValue<TEnum>`.

### Reading a NULL as object

`SELECT CAST(NULL AS SIGNED) AS i, CAST(NULL AS CHAR) AS s` read by a throwaway console program (`net8.0`, not kept) built once over `MySqlConnector` 3.0.0 and once over 2.5.0, on My9.7, My8.4, Ma12.3 and Ma10.11, each unprepared and then prepared (`IgnorePrepare=false`, `cmd.Prepare()`), on a fresh connection.  For each column: `IsDBNull`, `GetValue` and `GetFieldValue<object>`, the value and its type or the exception.

```text
all four, both drivers, unprepared and prepared the same, columns i and s the same
IsDBNull                  True
GetValue                  <DBNull> DBNull.Value
GetFieldValue<object>     <DBNull> DBNull.Value
```

**New.**  `GetFieldValue<object>` of a `NULL` gives `DBNull.Value`, as `GetValue` does, on every image and both drivers, unprepared and prepared; it is the one `T` that does not throw `InvalidCastException` ([Reads](#reads) measured the others).  This concerns `RowReaderWriter.NullValuesOf` of 1-2: its family arm can read a column of an unknown type as `object` without testing `IsDBNull` first.

### User variables at run time

Each statement on a fresh connection, unprepared and prepared, under the default connection string and `AllowUserVariables=true`: `SELECT @v := 5 AS a, @v AS b`; `SET @v = 1; SELECT @v AS v` as one command; `SELECT @v AS v`; `SELECT 1 INTO @v`; `SELECT @v := @p AS a, @v AS b` with `@p` bound to 7; `SELECT @v AS v` with a parameter `@v` bound to 9; `` @`v` `` and `@'v'` quoted; and on one connection `SET @w = 3` then `SELECT @w` as two commands.

```text
all four, both drivers the same; My returns Int64 where Ma returns Int32
(default), unprepared, every statement that names a variable, quoted ones too:
    MySqlException, Number 0, no SqlState: "Parameter '@v' must be defined. To use this as a variable, set 'Allow User Variables=true'
    in the connection string."  (the driver's, before the server; '@`v`' and '@'v'' named as such)
(default), prepared: := and SET, INTO forms MySqlException 1064/42000 near ':= 5 AS a, ? AS b', '? = 1', '?'; SELECT @v "Parameter '@v' must be defined."
AllowUserVariables=true, unprepared:
    SELECT @v := 5 AS a, @v AS b       a 5, b String "5"
    SET @v = 1; SELECT @v AS v         v Int64 1
    SELECT @v AS v (fresh session)     DBNull
    SELECT 1 INTO @v                   no result set
    SELECT @v := @p AS a, @v AS b, p=7 a 7, b String "7"
    @`v`, @'v'                         as @v
    SET @w = 3; SELECT @w (two commands, one connection)   0 rows affected; 3
AllowUserVariables=true, prepared: the same 1064 and "must be defined" as the default; the driver turns @v into ? either way
a parameter named @v bound to 9:    SELECT @v -> 9 under both settings, unprepared and prepared (the parameter wins)
```

**Held.**  The default refuses any statement that names a user variable, with the driver's own `MySqlException` (`Number` 0), before anything is sent; with `AllowUserVariables=true` the unprepared statement runs and the variable lives for the session, across commands.  New: prepared, `AllowUserVariables=true` does not help, since the driver rewrites `@v` to `?` (1064), as part 1's [User variables](#user-variables) found at prepare; and a bound parameter whose name matches a variable takes its place silently under either setting.  A variable read in the statement that assigns it comes back as `String` ("5", "7" for the integers assigned).  For generated code, which runs unprepared, a file with a `-- variable:` marker needs `AllowUserVariables=true` in the user's connection string at run time, and must not also have a parameter of the variable's name; this concerns the generator's diagnostic for the marker and the manual.

### Rows affected

A table `b_rows (id INT PRIMARY KEY, v INT NOT NULL)` seeded with `(1, 10)`.  On one connection, under the default connection string and then under `UseAffectedRows=true`, `ExecuteNonQuery` of each statement in turn: `UPDATE` matching one row and changing nothing (`SET v = 10`), changing it, matching none; `INSERT ... ON DUPLICATE KEY UPDATE v = VALUES(v)` of a new row, of an existing row with a new value, of an existing row with the same value, and of two rows (one new, one changed); an `UPDATE` matching two rows that changes one; `INSERT IGNORE` of an existing key; `REPLACE` of an existing row; `DELETE` matching none and one; `SELECT` of two rows and of none; `DO 1`.

```text
all four the same, both drivers the same
                                                 default   UseAffectedRows=true
UPDATE, matches 1, changes nothing               1         0
UPDATE, matches 1, changes it                    1         1
UPDATE, matches none                             0         0
UPDATE, matches 2, changes 1                     2         1
INSERT ... ON DUPLICATE KEY UPDATE, new row      1         1
  existing row, changed                          2         2
  existing row, unchanged                        1         0
  two rows: one new, one changed                 3         3
INSERT IGNORE, existing key                      0         0
REPLACE, existing row                            2         2
DELETE, matches none / one                       0 / 1     0 / 1
SELECT, 2 rows / none                            -1 / -1   -1 / -1
DO 1                                             0         0
```

**Held.**  The brief of 3-3: `MySqlConnector` may count matched rows unless `UseAffectedRows=true`, and an upsert as 1 or 2.  Under the default an `UPDATE` returns the rows it matched, changed or not, and under `UseAffectedRows=true` the rows it changed.  An upsert returns 1 for a row inserted and 2 for a row updated under both settings, and for a row that matched and kept its values 1 under the default and 0 under `UseAffectedRows=true`; a statement of several rows adds them up (3 for one new and one changed), and `REPLACE` of an existing row counts its delete and its insert (2).  So a `rowcount` method's result is not "the rows inserted, updated or deleted" on either setting once an upsert or `REPLACE` is involved, and for an `UPDATE` it depends on the connection string, which generated code cannot see.  A `SELECT` gives -1.  For 3-3, which decides what the family's methods return and how the manual words it.

### Cancellation and timeouts

A command on a fresh connection, run four ways: `ExecuteScalarAsync` with a token that cancels after 1 s; `ExecuteScalarAsync` with a token cancelled before the call; `ExecuteScalar` with `command.Cancel()` called from another thread after 1 s; and `CommandTimeout = 1` with `ExecuteScalar` and with `ExecuteScalarAsync`.  Two texts: `SELECT SLEEP(10)`, and a query that does work, `SELECT SUM(a.n * b.n + c.n) FROM b_cbig a, b_cbig b, b_cbig c` over 900 rows (still running when a 4 s `CommandTimeout` expired, on all four).  After each: the exception and its inner exceptions, the time taken, `State`, a next `SELECT 1` and `CONNECTION_ID()` against the one before.  Then each again inside `BeginTransaction()`: an `INSERT` before, the cancelled command, an `INSERT` after with the same transaction, `Commit()`, and the rows that exist.

```text
both drivers the same; each cancelled or timed-out command returned after ~1000-1100 ms
the query that does work (cross join), all four:
  token cancelled after 1 s      OperationCanceledException "Query execution was interrupted"
                                   inner MySqlException[1317/70100 QueryInterrupted] "Query execution was interrupted"
  Cancel() from another thread   MySqlException[1317/70100 QueryInterrupted] (no OperationCanceledException)
  CommandTimeout = 1, sync and async
                                 MySqlException[-1/ CommandTimeoutExpired] "The Command Timeout expired before the operation completed."
                                   inner MySqlException[1317/70100 QueryInterrupted]
token cancelled before the call, all four: OperationCanceledException "The operation was canceled." after ~0 ms, no inner
SELECT SLEEP(10):
  My8.4, My9.7                   every way returns Int64 1 after ~1000 ms, no exception (SLEEP reports its interruption as 1)
  Ma10.11, Ma12.3                as the cross join: OperationCanceledException <- 1317; 1317; CommandTimeoutExpired <- 1317
after every case, all four:      State Open; SELECT 1 returns 1; the same CONNECTION_ID
inside a transaction, every case, all four:
                                 the INSERT after succeeds, Commit() succeeds, both rows exist (the one before and the one after)
```

**New.**  The research names no exception for these.  On both engines a cancelled or timed-out statement is killed by the driver's `KILL QUERY`, the server reports 1317, and the connection and its transaction are left as they were: open, the same session, still usable, the transaction's earlier and later writes committed.  What the caller catches differs by the way it was cancelled: a token gives `OperationCanceledException` (inner 1317, or none when the token was cancelled before the call); `Cancel()` gives `MySqlException` 1317 itself; a `CommandTimeout` gives `MySqlException` with `ErrorCode` `CommandTimeoutExpired` (`Number` -1, no SQLSTATE) and inner 1317.  On MySQL, `SLEEP()` interrupted returns 1 instead of failing, so a probe or a test written with `SLEEP` sees no exception there; a statement that does work fails as on MariaDB.  For 3-3, which states what cancellation and a passed command timeout throw: no special handling of the connection or transaction is needed after either.

### A column with no alias

`GetName` of each column, on a fresh connection, unprepared and prepared: `SELECT 1`; `SELECT id + 1 FROM customers WHERE id = 1` and `id+1`; `SELECT COUNT(*) FROM customers` and `count( * )`; `SELECT 'abc', NULL, 1.5, id`; `customers.id` and `c2.name` of a self-join; `SELECT @p + 1` with `@p` = 5 and `SELECT @p` with `@p` = `"it's"`; a `CONCAT` whose text is past 300 characters; `SELECT /* a comment */ id   +   1`.

```text
all four, both drivers the same
SELECT 1                          "1"
id + 1 / id+1                     "id + 1" / "id+1"      (the text as written, spaces kept)
COUNT(*) / count( * )             "COUNT(*)" / "count( * )"
'abc', NULL, 1.5, id              "abc", "NULL", "1.5", "id"
customers.id, c2.name             "id", "name"
/* a comment */ id   +   1        "id   +   1"           (the comment before it not included)
CONCAT(name, '<300 x>')           255 characters, cut silently
SELECT @p + 1, @p = 5             unprepared "5 + 1";   prepared "? + 1"
SELECT @p, @p = 'it''s'           unprepared "it's";    prepared "?"
```

**Held with a difference.**  The name is the expression's text as the user wrote it, case and spacing kept, cut at 255 characters, on both engines.  The difference: in an unprepared command the driver's literal is part of the text, so a column computed from a parameter is named by the value bound (`5 + 1`), and the name changes from call to call; prepared it is `? + 1`, so a name taken from a prepare is not the name the unprepared run reports.  An unnamed column computed from a parameter can be read only by ordinal; this concerns 3-8's decision on unnamed columns.

### Names

On each engine, unprepared and prepared, names of 64, 65, 256 and 257 characters: a column alias (bare and quoted, `SELECT 1 AS <n>`), a parameter name (`SELECT @<n> AS x` with it bound), a table alias (`FROM customers AS <n>`), a derived table's alias and a CTE's name; and as controls, `CREATE TABLE` with a table name and a column name of that length, and a user variable of that length under `AllowUserVariables=true`.

```text
both drivers the same; unprepared and prepared the same
                      64     65                         256                         257
column alias          ok     ok, name 65 chars          My 256, Ma 255 (cut)        My 256, Ma 255 (cut)    (no error at any length)
parameter name        ok     ok                         ok                          ok
table alias           ok     ok                         ok                          ok
derived-table alias   ok     ok                         ok                          ok
CTE name              ok     My 1059/42000 "Identifier name 'www...' is too long"; Ma 1103/42000 "Incorrect table name 'www...'"
                             at 256, 257: 1103 on all four
CREATE TABLE name     ok     My 1059; Ma 1103           1103 on all four
CREATE TABLE column   ok     1059 "Identifier name 'ccc...' is too long" on all four
user variable         ok     My 3061/42000 "User variable name 'vvv...' is illegal"; Ma ok (and at 256, 257)
```

**Did not hold.**  The research read that identifiers hold 64 characters on both engines, and `ListNames` and 1-1b use it.  At 65 characters a column alias, a parameter name, a table alias and a derived table's alias are accepted on every server, prepared or not; an alias past the engine's own limit (256 on MySQL, 255 on MariaDB) is cut without an error, and a parameter's name never reaches the server, since the driver replaces it with the literal or with `?`.  The 64-character limit is real for the names of objects: a CTE, a table and a column (1059 or 1103 at 65), and on MySQL a user variable (3061).  So the list parameters `ListNames` makes are not bounded by 64 on this driver; a name 1-1b checks against 64 is safe but stricter than the engines.  As the spec says, 1-1b writes the limit from the research and 3-2 corrects it from this section.

### `DbBatch`

A table `b_batch (id INT NOT NULL PRIMARY KEY AUTO_INCREMENT, v INT NOT NULL)`, emptied (`TRUNCATE`) before each combination.  A fresh connection each; the batch built as generated code builds it: `DbConnection.CreateBatch()`, three items from `CreateBatchCommand()`, each parameter from `CreateParameter()` on the item, `batch.Transaction` set when there is one (`BeginTransaction()`), `ExecuteNonQuery` or `ExecuteReader`, sync and async (`...Async` for every call, `ReadAsync` and `NextResultAsync` included).  Items: `INSERT INTO b_batch (v) VALUES (@v)` with `@v` 1, 2, 3 and `DBNull` (1048) at the failing place, through `ExecuteNonQuery` and through `ExecuteReader`; `UPDATE b_batch SET v = @v WHERE id = @id` on rows 1, 2, 3 setting 10, 20, 30, `DBNull` failing; `SELECT v, v + @x AS w FROM b_batch WHERE v = @v` on rows 1, 2, 3 with `@x` 0, and `long.MaxValue` at the failing place, a run-time failure both engines raise (1690, `BIGINT value is out of range`); on MariaDB `INSERT INTO b_batch (v) VALUES (@v) RETURNING id, v`; and the first choice of the outline's open decision 7 tried: each `INSERT` item followed by an item `SELECT @k AS item, ROW_COUNT() AS n` (six items).  Failing at no item, the first, the middle and the last; unprepared and with `batch.Prepare()`; without a transaction and inside one.  After each: the exception's type, number, `SqlState` and `BatchCommand` (compared by reference with the items), each item's `RecordsAffected`, `ExecuteNonQuery`'s return, the rows on the connection inside the transaction and, after `Rollback()`, on a fresh connection, or on a fresh connection without a transaction; through `ExecuteReader`, each result's `FieldCount`, the reader's `RecordsAffected` and rows as each result ends, and each `NextResult` return, until the exception.  `sql_mode` is each image's default (strict on all four), autocommit on.

```text
all four, both drivers the same, sync and async the same (each line below stands for one sync and one async line of the
output, with the error message dropped; a script checked that every server, driver and mode gives the same line); returning: Ma10.11, Ma12.3
CanCreateBatch True on all four; the connection Open after every combination; no exception has an InnerException
exceptions: 1048/23000 "Column 'v' cannot be null"; 1690/22003 "BIGINT value is out of range in '`spike`.`b_batch`.`v` + 9223372036854775807'"
  (My: the expression in parentheses), MySqlException each, Data keys "Server Error Code", "SqlState"
fields: ret = ExecuteNonQuery's return (it threw where absent); ex = number/SqlState and bc = the exception's BatchCommand;
  ra = each item's RecordsAffected after; rows = id:v in b_batch after (no tx, fresh connection); in tx = on the connection
  inside the tx after the exception; rollback -> = on a fresh connection after tx.Rollback(), which succeeded every time;
  then the reader: rN = Nth result: fc = FieldCount, ra = reader.RecordsAffected, rows = what Read gave; Read!!,
  NextResult!!, ExecuteReader!! = the call that threw
kind                 mode     tx   fail   | ...
insert/nonquery      unprep   notx none | ret=3 | ex none | ra [0,0,0] | rows [1:1,2:2,3:3]
insert/nonquery      unprep   notx first | ex 1048/23000 bc=null | ra [0,0,0] | rows []
insert/nonquery      unprep   notx middle | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:1]
insert/nonquery      unprep   notx last | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:1,2:2]
insert/nonquery      unprep   tx   none | ret=3 | ex none | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[]
insert/nonquery      unprep   tx   first | ex 1048/23000 bc=null | ra [0,0,0] | in tx [] | rollback ->[]
insert/nonquery      unprep   tx   middle | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:1] | rollback ->[]
insert/nonquery      unprep   tx   last | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:1,2:2] | rollback ->[]
insert/nonquery      prepared notx none | ret=3 | ex none | ra [0,0,0] | rows [1:1,2:2,3:3]
insert/nonquery      prepared notx first | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:2,2:3]
insert/nonquery      prepared notx middle | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:1,2:3]
insert/nonquery      prepared notx last | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:1,2:2]
insert/nonquery      prepared tx   none | ret=3 | ex none | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[]
insert/nonquery      prepared tx   first | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:2,2:3] | rollback ->[]
insert/nonquery      prepared tx   middle | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:1,2:3] | rollback ->[]
insert/nonquery      prepared tx   last | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:1,2:2] | rollback ->[]
insert/reader        unprep   notx none | ex none | ra [0,0,0] | rows [1:1,2:2,3:3] | r1:fc=0,ra 3,rows [] NextResult=False
insert/reader        unprep   notx first | ex 1048/23000 bc=null | ra [0,0,0] | rows [] | ExecuteReader!!
insert/reader        unprep   notx middle | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:1] | ExecuteReader!!
insert/reader        unprep   notx last | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:1,2:2] | ExecuteReader!!
insert/reader        unprep   tx   none | ex none | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[] | r1:fc=0,ra 3,rows [] NextResult=False
insert/reader        unprep   tx   first | ex 1048/23000 bc=null | ra [0,0,0] | in tx [] | rollback ->[] | ExecuteReader!!
insert/reader        unprep   tx   middle | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:1] | rollback ->[] | ExecuteReader!!
insert/reader        unprep   tx   last | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:1,2:2] | rollback ->[] | ExecuteReader!!
insert/reader        prepared notx none | ex none | ra [0,0,0] | rows [1:1,2:2,3:3] | r1:fc=0,ra 3,rows [] NextResult=False
insert/reader        prepared notx first | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:2,2:3] | ExecuteReader!!
insert/reader        prepared notx middle | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:1,2:3] | ExecuteReader!!
insert/reader        prepared notx last | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:1,2:2] | ExecuteReader!!
insert/reader        prepared tx   none | ex none | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[] | r1:fc=0,ra 3,rows [] NextResult=False
insert/reader        prepared tx   first | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:2,2:3] | rollback ->[] | ExecuteReader!!
insert/reader        prepared tx   middle | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:1,2:3] | rollback ->[] | ExecuteReader!!
insert/reader        prepared tx   last | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:1,2:2] | rollback ->[] | ExecuteReader!!
update/reader        unprep   notx none | ex none | ra [0,0,0] | rows [1:10,2:20,3:30] | r1:fc=0,ra 3,rows [] NextResult=False
update/reader        unprep   notx first | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:1,2:2,3:3] | ExecuteReader!!
update/reader        unprep   notx middle | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:10,2:2,3:3] | ExecuteReader!!
update/reader        unprep   notx last | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:10,2:20,3:3] | ExecuteReader!!
update/reader        unprep   tx   none | ex none | ra [0,0,0] | in tx [1:10,2:20,3:30] | rollback ->[1:1,2:2,3:3] | r1:fc=0,ra 3,rows [] NextResult=False
update/reader        unprep   tx   first | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[1:1,2:2,3:3] | ExecuteReader!!
update/reader        unprep   tx   middle | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:10,2:2,3:3] | rollback ->[1:1,2:2,3:3] | ExecuteReader!!
update/reader        unprep   tx   last | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:10,2:20,3:3] | rollback ->[1:1,2:2,3:3] | ExecuteReader!!
update/reader        prepared notx none | ex none | ra [0,0,0] | rows [1:10,2:20,3:30] | r1:fc=0,ra 3,rows [] NextResult=False
update/reader        prepared notx first | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:1,2:20,3:30] | ExecuteReader!!
update/reader        prepared notx middle | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:10,2:2,3:30] | ExecuteReader!!
update/reader        prepared notx last | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:10,2:20,3:3] | ExecuteReader!!
update/reader        prepared tx   none | ex none | ra [0,0,0] | in tx [1:10,2:20,3:30] | rollback ->[1:1,2:2,3:3] | r1:fc=0,ra 3,rows [] NextResult=False
update/reader        prepared tx   first | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:1,2:20,3:30] | rollback ->[1:1,2:2,3:3] | ExecuteReader!!
update/reader        prepared tx   middle | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:10,2:2,3:30] | rollback ->[1:1,2:2,3:3] | ExecuteReader!!
update/reader        prepared tx   last | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:10,2:20,3:3] | rollback ->[1:1,2:2,3:3] | ExecuteReader!!
insert+marker/reader unprep   notx none | ex none | ra [0,0,0,0,0,0] | rows [1:1,2:2,3:3] | r1:fc=2,ra 1,rows [0,1] NextResult=True r2:fc=2,ra 2,rows [1,1] NextResult=True r3:fc=2,ra 3,rows [2,1] NextResult=False
insert+marker/reader unprep   notx first | ex 1048/23000 bc=null | ra [0,0,0,0,0,0] | rows [] | ExecuteReader!!
insert+marker/reader unprep   notx middle | ex 1048/23000 bc=null | ra [0,0,0,0,0,0] | rows [1:1] | r1:fc=2,ra 1,rows [0,1] NextResult!!
insert+marker/reader unprep   notx last | ex 1048/23000 bc=null | ra [0,0,0,0,0,0] | rows [1:1,2:2] | r1:fc=2,ra 1,rows [0,1] NextResult=True r2:fc=2,ra 2,rows [1,1] NextResult!!
insert+marker/reader unprep   tx   none | ex none | ra [0,0,0,0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[] | r1:fc=2,ra 1,rows [0,1] NextResult=True r2:fc=2,ra 2,rows [1,1] NextResult=True r3:fc=2,ra 3,rows [2,1] NextResult=False
insert+marker/reader unprep   tx   first | ex 1048/23000 bc=null | ra [0,0,0,0,0,0] | in tx [] | rollback ->[] | ExecuteReader!!
insert+marker/reader unprep   tx   middle | ex 1048/23000 bc=null | ra [0,0,0,0,0,0] | in tx [1:1] | rollback ->[] | r1:fc=2,ra 1,rows [0,1] NextResult!!
insert+marker/reader unprep   tx   last | ex 1048/23000 bc=null | ra [0,0,0,0,0,0] | in tx [1:1,2:2] | rollback ->[] | r1:fc=2,ra 1,rows [0,1] NextResult=True r2:fc=2,ra 2,rows [1,1] NextResult!!
insert+marker/reader prepared notx none | ex none | ra [0,0,0,0,0,0] | rows [1:1,2:2,3:3] | r1:fc=2,ra 1,rows [0,1] NextResult=True r2:fc=0,ra 2,rows [] NextResult=True r3:fc=2,ra 2,rows [1,1] NextResult=True r4:fc=0,ra 3,rows [] NextResult=True r5:fc=2,ra 3,rows [2,1] NextResult=False
insert+marker/reader prepared notx first | ex 1048/23000 bc=null | ra [0,0,0,0,0,0] | rows [1:2,2:3] | ExecuteReader!!
insert+marker/reader prepared notx middle | ex 1048/23000 bc=null | ra [0,0,0,0,0,0] | rows [1:1,2:3] | r1:fc=2,ra 1,rows [0,1] NextResult!!
insert+marker/reader prepared notx last | ex 1048/23000 bc=null | ra [0,0,0,0,0,0] | rows [1:1,2:2] | r1:fc=2,ra 1,rows [0,1] NextResult=True r2:fc=0,ra 2,rows [] NextResult=True r3:fc=2,ra 2,rows [1,1] NextResult!!
insert+marker/reader prepared tx   none | ex none | ra [0,0,0,0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[] | r1:fc=2,ra 1,rows [0,1] NextResult=True r2:fc=0,ra 2,rows [] NextResult=True r3:fc=2,ra 2,rows [1,1] NextResult=True r4:fc=0,ra 3,rows [] NextResult=True r5:fc=2,ra 3,rows [2,1] NextResult=False
insert+marker/reader prepared tx   first | ex 1048/23000 bc=null | ra [0,0,0,0,0,0] | in tx [1:2,2:3] | rollback ->[] | ExecuteReader!!
insert+marker/reader prepared tx   middle | ex 1048/23000 bc=null | ra [0,0,0,0,0,0] | in tx [1:1,2:3] | rollback ->[] | r1:fc=2,ra 1,rows [0,1] NextResult!!
insert+marker/reader prepared tx   last | ex 1048/23000 bc=null | ra [0,0,0,0,0,0] | in tx [1:1,2:2] | rollback ->[] | r1:fc=2,ra 1,rows [0,1] NextResult=True r2:fc=0,ra 2,rows [] NextResult=True r3:fc=2,ra 2,rows [1,1] NextResult!!
select/reader        unprep   notx none | ex none | ra [0,0,0] | rows [1:1,2:2,3:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [3,3] NextResult=False
select/reader        unprep   notx first | ex 1690/22003 bc=null | ra [0,0,0] | rows [1:1,2:2,3:3] | r1:fc=2,ra -1,rows [],Read!!
select/reader        unprep   notx middle | ex 1690/22003 bc=null | ra [0,0,0] | rows [1:1,2:2,3:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [],Read!!
select/reader        unprep   notx last | ex 1690/22003 bc=null | ra [0,0,0] | rows [1:1,2:2,3:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [],Read!!
select/reader        unprep   tx   none | ex none | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[1:1,2:2,3:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [3,3] NextResult=False
select/reader        unprep   tx   first | ex 1690/22003 bc=null | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[1:1,2:2,3:3] | r1:fc=2,ra -1,rows [],Read!!
select/reader        unprep   tx   middle | ex 1690/22003 bc=null | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[1:1,2:2,3:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [],Read!!
select/reader        unprep   tx   last | ex 1690/22003 bc=null | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[1:1,2:2,3:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [],Read!!
select/reader        prepared notx none | ex none | ra [0,0,0] | rows [1:1,2:2,3:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [3,3] NextResult=False
select/reader        prepared notx first | ex 1690/22003 bc=null | ra [0,0,0] | rows [1:1,2:2,3:3] | r1:fc=2,ra -1,rows [],Read!!
select/reader        prepared notx middle | ex 1690/22003 bc=null | ra [0,0,0] | rows [1:1,2:2,3:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [],Read!!
select/reader        prepared notx last | ex 1690/22003 bc=null | ra [0,0,0] | rows [1:1,2:2,3:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [],Read!!
select/reader        prepared tx   none | ex none | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[1:1,2:2,3:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [3,3] NextResult=False
select/reader        prepared tx   first | ex 1690/22003 bc=null | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[1:1,2:2,3:3] | r1:fc=2,ra -1,rows [],Read!!
select/reader        prepared tx   middle | ex 1690/22003 bc=null | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[1:1,2:2,3:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [],Read!!
select/reader        prepared tx   last | ex 1690/22003 bc=null | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[1:1,2:2,3:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [],Read!!
returning/reader     unprep   notx none | ex none | ra [0,0,0] | rows [1:1,2:2,3:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [3,3] NextResult=False
returning/reader     unprep   notx first | ex 1048/23000 bc=null | ra [0,0,0] | rows [] | r1:fc=2,ra -1,rows [],Read!!
returning/reader     unprep   notx middle | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:1] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [],Read!!
returning/reader     unprep   notx last | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:1,2:2] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [],Read!!
returning/reader     unprep   tx   none | ex none | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [3,3] NextResult=False
returning/reader     unprep   tx   first | ex 1048/23000 bc=null | ra [0,0,0] | in tx [] | rollback ->[] | r1:fc=2,ra -1,rows [],Read!!
returning/reader     unprep   tx   middle | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:1] | rollback ->[] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [],Read!!
returning/reader     unprep   tx   last | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:1,2:2] | rollback ->[] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [],Read!!
returning/reader     prepared notx none | ex none | ra [0,0,0] | rows [1:1,2:2,3:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [3,3] NextResult=False
returning/reader     prepared notx first | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:2,2:3] | r1:fc=2,ra -1,rows [],Read!!
returning/reader     prepared notx middle | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:1,2:3] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [],Read!!
returning/reader     prepared notx last | ex 1048/23000 bc=null | ra [0,0,0] | rows [1:1,2:2] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [],Read!!
returning/reader     prepared tx   none | ex none | ra [0,0,0] | in tx [1:1,2:2,3:3] | rollback ->[] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [3,3] NextResult=False
returning/reader     prepared tx   first | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:2,2:3] | rollback ->[] | r1:fc=2,ra -1,rows [],Read!!
returning/reader     prepared tx   middle | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:1,2:3] | rollback ->[] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [],Read!!
returning/reader     prepared tx   last | ex 1048/23000 bc=null | ra [0,0,0] | in tx [1:1,2:2] | rollback ->[] | r1:fc=2,ra -1,rows [1,1] NextResult=True r2:fc=2,ra -1,rows [2,2] NextResult=True r3:fc=2,ra -1,rows [],Read!!
```

**Held.**  The research: `CanCreateBatch` true, an unprepared batch stops at the first error with the earlier items committed under autocommit, `BatchCommand` null, and a prepared batch goes on after a failure (rows 1 and 3 after item 2 fails).  The review: three `INSERT`s merge into one result (`FieldCount` 0, `RecordsAffected` 3, one `NextResult`) and every item's `RecordsAffected` is 0, so counting finds the failed item only for `SELECT` and `RETURNING` items.  All of it holds on all four, both drivers, sync and async, with and without a transaction, and for `UPDATE` items as for `INSERT`s.  **The failed item cannot be found for statements that return no rows from anything the driver returns:** `BatchCommand` is null in every case, prepared or not; every item's `RecordsAffected` is 0 in every case, a success included; `ExecuteNonQuery` throws, so there is no partial count; and `ExecuteReader` throws before giving any result, because the completed items' results are never surfaced on their own.  The rows the earlier items wrote are the only trace, committed under autocommit or held in the caller's transaction (which stays open and rolls back cleanly).  Counting does find it for `SELECT` and MariaDB `RETURNING` items: the failing item's result is returned (`NextResult` true, `FieldCount` 2) and its first `Read` throws, so the item is the number of results begun less one.  New: the outline's first choice works.  With a `SELECT` marker after each `INSERT`, unprepared, each completed item's marker is a result of its own (its `ROW_COUNT()` 1), and the call that throws comes after exactly as many markers as items completed (`ExecuteReader` for the first, the `NextResult` after marker k for item k+1), on all four, both drivers, sync and async, in a transaction or not; prepared, the markers' results are interleaved with empty results (`FieldCount` 0) and the count would need another rule.  Also new: unprepared, a failing `RETURNING` item leaves the later items unrun (rows `[1:1]` when the middle one fails); with `batch.Prepare()` the later items run even though the call at the failing item threw, through `ExecuteNonQuery` and `ExecuteReader` alike (rows `[1:2,2:3]` when the first fails).  For 3-4, and the input of open decision 7.

### A batch that runs prepared unasked

A table `b_unasked (id INT NOT NULL PRIMARY KEY AUTO_INCREMENT, v INT NOT NULL, d DOUBLE NULL)`, emptied before each case.  The general log turned on for the section (`SET GLOBAL log_output = 'TABLE'`, `SET GLOBAL general_log = 1`; put back to `0` and `FILE` in `finally`, read back) and each connection's entries read from `mysql.general_log` by its `ServerThread`.  The batch: three items `INSERT INTO b_unasked (v) VALUES (@v)`, `@v` 1, `DBNull`, 3, built as in [`DbBatch`](#dbbatch), `ExecuteNonQuery`, no `Prepare()` unless said.  The prepared command: a `MySqlCommand` of the same text with `@v` 100, `cmd.Prepare()`.  Cases A to K below, each on one fresh connection (`Pooling=false`), but J, which uses `Pooling=true` with a pool of its own and reopens the same server thread, and K, which uses one fresh connection for each of its two runs.  K checks the last line of [Binding](#binding), that a batch item with `Prepare()` gave the unprepared result: a `double` NaN into `DOUBLE` through a batch with `batch.Prepare()` and through a command with `cmd.Prepare()`.

```text
all four, both drivers the same; every batch threw MySqlException 1048/23000 with BatchCommand=null, ra [0,0,0], connection Open
general log of the connection, after Connect (and SET NAMES on all but Ma12.3); "one multi" means the batch's text as one COM_QUERY:
  Ma: one entry  Query: INSERT INTO b_unasked (v) VALUES (1);INSERT INTO b_unasked (v) VALUES (NULL);INSERT INTO b_unasked (v) VALUES (3)
  My: one entry per statement run, each with its ";":  Query: INSERT ... VALUES (1);   Query: INSERT ... VALUES (NULL);   (none for 3)
"item by item" means:  Query: INSERT ... VALUES (1)   Query: INSERT ... VALUES (NULL)   Query: INSERT ... VALUES (3)   (no ";", three entries
  on both engines, values written into the text, no Execute)
case                                                           log                                          rows after
A fresh connection, the batch only (control)                   one multi                                    [1:1]
B fresh connection, batch.Prepare()                            Prepare: INSERT ... VALUES (?); item by item [1:1,2:3]
C cmd.Prepare() of the same text, not executed; the batch      Prepare: ... (?); item by item               [1:1,2:3]
D cmd.Prepare(), cmd.ExecuteNonQuery() (1); the batch          Prepare; Execute: ... VALUES (100);           [1:100,2:1,3:3]
                                                               item by item
E as C, async (PrepareAsync, ExecuteNonQueryAsync)             Prepare; item by item                        [1:1,2:3]
F as C, the command disposed before the batch                  Prepare; item by item                        [1:1,2:3]
G cmd.Prepare() of the text with a trailing space; the batch   Prepare; one multi                           [1:1]
H the batch; then cmd.Prepare() and ExecuteNonQuery;           one multi; Prepare; Execute (100);           first batch as A;
  then the batch again (table emptied between)                 item by item                                 second [1:1,2:3]
I as C, the batch in a transaction                             Prepare; set session transaction isolation   in tx [1:1,2:3];
                                                               level repeatable read; start transaction;    after rollback []
                                                               item by item; SELECT ...; rollback
J pooled, ConnectionReset=true: open, cmd.Prepare(), close;    Prepare; (SET NAMES on reopen); one multi     [1:1]
  reopen (same server thread); the batch
J pooled, ConnectionReset=false: the same                      Prepare; item by item                        [1:1,2:3]
K NaN into DOUBLE, batch with batch.Prepare()                  Prepare: ... (7, ?); Query: ... (7, NaN)      MySqlException 1054/42S22
                                                                                                            "Unknown column 'NaN' in 'field list'" (Ma: "in 'VALUES'")
K NaN into DOUBLE, command with cmd.Prepare()                  Prepare: ... (7, ?); Execute: ... (7, 0)     MySqlException 1264/22003
                                                                                                            "Out of range value for column 'd' at row 1"
```

**Held with a difference.**  The review: after a command of the same text is prepared on the session, a batch that never calls `Prepare()` runs prepared and goes on after a failure.  It goes on after the failure on all four, both drivers, sync and async, in a transaction too (rows 1 and 3 after item 2 fails), whether the command was executed or only prepared, and after it was disposed.  But it does not run prepared: the general log shows that neither this batch nor one with `batch.Prepare()` ever executes the prepared statement; the driver sends each item as a text query of its own, with the values written into it as for an unprepared command, instead of one multi-statement query.  The multi-statement query is what stops at the first error; sending the items one by one is what goes on.  This is also why a batch with `Prepare()` gives the unprepared result (K, and [Binding](#binding)): its item reaches the server as text, so NaN is refused as an unknown column (1054), not as out of range (1264) as from a prepared command.  It is triggered only by the exact text (a trailing space is enough to keep the multi-statement form), only after the prepare (H), and it survives on the session: a pooled reopen keeps it under `ConnectionReset=false` and loses it under the default `ConnectionReset=true`.  Also: the unprepared batch is one `COM_QUERY` (MariaDB logs it as one entry; MySQL logs each statement it ran as its own entry, each with its `;`, and none for the statement after the failure).  For 3-4: a test that a batch after a prepared command of its text still stops at its first error would fail on every engine and driver, so either the limit is stated or no query method of the family is ever prepared; this also bears on open decision 1.

### Batch size

`max_allowed_packet` read per server: `GLOBAL` and a new connection's `SESSION` 67108864 on My8.4 and My9.7, 16777216 on every MariaDB.  For the first part `SET GLOBAL max_allowed_packet = 1048576` (1 MiB; a new connection's `SESSION` value read back 1048576), put back in `finally` and read back (67108864, 16777216).  A table `b_size (id INT NOT NULL PRIMARY KEY AUTO_INCREMENT, v INT NULL, s LONGTEXT NULL)`, emptied before each run.  Under 1 MiB: a batch of 37,865 items `INSERT INTO b_size (v) VALUES (@v)` (`@v` 0 to 37,864; about 1,427,760 chars of text, each item about 38); a batch of 12 items `INSERT INTO b_size (s) VALUES (@s)` with a 100,000-char string (1,200,420 chars); a command `SELECT COUNT(*) FROM b_size WHERE id IN (@p_0, ..., @p_149999)` (`int` values, 1,088,930 chars sent); a command `INSERT INTO b_size (s) VALUES (@s)` with one 1,258,291-char string.  Controls, once each: 17,476 small items (652,978 chars), 8 wide items (800,280), an `IN` of 100,000 (688,930), all succeeding; and the 12 wide items again with `batch.Prepare()`.  At the server's default: a batch of 1 MiB strings, 66 items on MySQL (69,208,326 chars), 18 on MariaDB (18,874,998).  Each oversized case five times sync (`ExecuteNonQuery`, `ExecuteScalar`) and five times async, a fresh connection each; after each: the exception and its inner exceptions, the connection's `State`, a `SELECT 1` on the same connection and the `State` then, and `COUNT(*)` of `b_size` on a fresh connection.  The outcome differed between Ma10.11 and Ma12.3, so Ma11.4 and Ma11.8 were run too.  The probe's connection is TLS on every server but Ma10.11 (`Ssl_cipher` empty there).

```text
outcomes of an oversized run (counts of 10 runs per server and driver, 5 sync and 5 async; sync and async alike):
  1153  MySqlException 1153/08S01 "Got a packet bigger than 'max_allowed_packet' bytes"; State after Open; the next command fails with
        MySqlException 0 "Failed to read the result set." or IOException "Unable to write data to the transport connection: Broken pipe."
        (Ma10.11: SocketException "Broken pipe"); State then Broken
  IO    IOException "Unable to write data to the transport connection: Broken pipe." (pipe) or ": Connection reset by peer." (reset),
        inner SocketException Shutdown or ConnectionReset; State Broken; the next command InvalidOperationException
        "Connection must be Open; current state is Broken"
  SE    Ma10.11 (no TLS): the same as a bare SocketException, no IOException around it
  EOS   MySqlException 0/None "Failed to read the result set.", inner MySqlEndOfStreamException "An incomplete response was received
        from the server"; State Broken; the next command InvalidOperationException as IO
  SUB   MySqlException 0/None "Error submitting 18MB packet; ensure 'max_allowed_packet' is greater than 18MB." (My8.4: 69MB), inner
        IOException, inner SocketException Shutdown "Broken pipe"; State Broken; the next command InvalidOperationException as IO
every oversized run, every server, both drivers: rows in b_size 0, and the next command on the connection never ran
every control, and the 12 wide items with batch.Prepare() (12 rows inserted): ok, the connection Open, the next command ran
                3.0.0                                 2.5.0
batch 37,865 x INSERT (v), under 1 MiB
  My8.4    1153 1, IO-pipe 9                     1153 8, EOS 1, IO-pipe 1
  My9.7    1153 5, EOS 1, IO-pipe 4              1153 9, IO-reset 1
  Ma10.11  1153 3, SE-pipe 5, SE-reset 2         1153 8, SE-pipe 2
  Ma11.4   1153 3, EOS 1, IO-pipe 4, IO-reset 2  1153 2, IO-pipe 6, IO-reset 2
  Ma11.8   1153 3, EOS 1, IO-pipe 4, IO-reset 2  IO-pipe 8, IO-reset 2
  Ma12.3   1153 2, IO-pipe 6, IO-reset 2         1153 1, EOS 2, IO-pipe 6, IO-reset 1
batch 12 x INSERT (s) of 100,000 chars, under 1 MiB
  My8.4    1153 1, IO-pipe 9                     1153 2, IO-pipe 7, IO-reset 1
  My9.7    IO-pipe 10                            1153 5, EOS 1, IO-pipe 2, IO-reset 2
  Ma10.11  1153 7, EOS 1, SE-pipe 1, SE-reset 1  1153 6, SE-pipe 3, SE-reset 1
  Ma11.4   1153 4, EOS 1, IO-pipe 5              1153 1, IO-pipe 8, IO-reset 1
  Ma11.8   1153 5, IO-pipe 3, IO-reset 2         IO-pipe 9, IO-reset 1
  Ma12.3   IO-pipe 8, IO-reset 2                 1153 1, IO-pipe 7, IO-reset 2
command SELECT COUNT(*) ... IN (150,000 parameters), under 1 MiB
  My8.4    1153 5, IO-pipe 5                     1153 7, EOS 1, IO-pipe 2
  My9.7    1153 7, EOS 3                         1153 9, EOS 1
  Ma10.11  1153 9, SE-reset 1                    1153 10
  Ma11.4   1153 2, EOS 5, IO-pipe 2, IO-reset 1  1153 7, IO-pipe 2, IO-reset 1
  Ma11.8   1153 5, EOS 1, IO-pipe 4              1153 4, IO-pipe 6
  Ma12.3   1153 6, EOS 1, IO-pipe 3              1153 7, EOS 2, IO-pipe 1
command INSERT (s) of one 1,258,291-char value, under 1 MiB
  My8.4    EOS 1, IO-pipe 8, IO-reset 1          1153 6, IO-pipe 4
  My9.7    1153 4, EOS 1, IO-pipe 5              1153 6, IO-pipe 4
  Ma10.11  1153 3, SE-pipe 5, SE-reset 2         1153 1, SE-pipe 6, SE-reset 3
  Ma11.4   1153 3, IO-pipe 7                     IO-pipe 5, IO-reset 5
  Ma11.8   1153 2, IO-pipe 6, IO-reset 2         IO-pipe 10
  Ma12.3   IO-pipe 8, IO-reset 2                 IO-pipe 8, IO-reset 2
batch of 1 MiB strings at the server's default (My 66 items over 64 MiB, Ma 18 over 16 MiB)
  My8.4    1153 10                               1153 9, SUB 1
  My9.7    1153 10                               1153 10
  Ma10.11  1153 10                               1153 10
  Ma11.4   1153 9, SUB 1                         1153 10
  Ma11.8   1153 10                               1153 10
  Ma12.3   1153 10                               1153 9, SUB 1
```

**Held with a difference.**  The review: an `IOException` or `SocketException` "Broken pipe", sometimes error 1153, never reliably a `DbException`, the connection left broken and nothing inserted.  On every server and both drivers, sync and async, a batch or a single command past `max_allowed_packet` fails in one of five ways at random from run to run, and the drivers differ only in how often each came up: error 1153; an `IOException` (broken pipe or reset) around a `SocketException`, a bare `SocketException` on Ma10.11, whose connection is not TLS; or a `MySqlException` with `Number` 0, "Failed to read the result set" or, past the default limit only and rarely, "Error submitting 18MB packet".  So a `DbException` comes some of the time, and a `MySqlException` with the server's number only some of the time.  Nothing was ever inserted, not even the items before the limit was reached, and the connection never ran another command.  The difference: after error 1153 the connection's `State` is still `Open`; it turns `Broken` only when the next command on it fails, so a caller cannot tell from `State` that the connection is dead.  The limit applies to the whole unprepared batch: 37,865 items of 38 characters each, and 66 items of 1 MiB each under 64 MiB, fail as one, since the unprepared batch is one `COM_QUERY` ([A batch that runs prepared unasked](#a-batch-that-runs-prepared-unasked)); the same 12 wide items with `batch.Prepare()` succeed, because those items go one by one.  For 3-4: a chunk must stay under the server's `max_allowed_packet`, counted on the text the driver sends, since what a breach throws cannot be relied on to identify it; for 3-2, the same bound governs a long list in a single command.

### Isolation

The server's default set to READ COMMITTED for the probe (`SET GLOBAL transaction_isolation` on MySQL, `SET GLOBAL tx_isolation` on MariaDB; put back to REPEATABLE-READ in `finally`, and read back).  On a fresh connection, which takes the global as its session level, `BeginTransaction()` with no level, and with each `System.Data.IsolationLevel`; inside the transaction, `@@transaction_isolation` and `@@tx_isolation`, and the level InnoDB runs it at (`information_schema.innodb_trx.trx_isolation_level` after an `UPDATE`, read 250 ms later since that table is a cache refreshed every 0.1 s).  For reference, a raw `START TRANSACTION` on the fresh connection.  Then each `BeginTransaction` with the general log on (`log_output` `TABLE`, put back in `finally`), and the statements logged for that connection.  Because the variables differ between Ma10.11 and Ma12.3, also on Ma11.4 and Ma11.8.

```text
both drivers the same; My8.4, My9.7, Ma10.11, Ma11.4, Ma11.8, Ma12.3 the same in every level and statement
variables (SHOW GLOBAL VARIABLES LIKE '%isolation%'):
  My8.4, My9.7               transaction_isolation                 (@@tx_isolation: MySqlException 1193 "Unknown system variable 'tx_isolation'")
  Ma10.11                    tx_isolation, innodb_snapshot_isolation=OFF   (@@transaction_isolation: 1193)
  Ma11.4                     transaction_isolation, tx_isolation, innodb_snapshot_isolation=OFF
  Ma11.8, Ma12.3             transaction_isolation, tx_isolation, innodb_snapshot_isolation=ON
fresh connection, global READ-COMMITTED:  session READ-COMMITTED; raw START TRANSACTION runs READ COMMITTED
                       accepted?  innodb_trx level    variable in tx     driver sends
BeginTransaction()     yes        REPEATABLE READ     REPEATABLE-READ    set session transaction isolation level repeatable read; start transaction
Unspecified            yes        REPEATABLE READ     REPEATABLE-READ    set session ... repeatable read; start transaction
Chaos                  NotSupportedException "IsolationLevel.Chaos is not supported."  (nothing sent)
ReadUncommitted        yes        READ UNCOMMITTED    READ-UNCOMMITTED   set session ... read uncommitted; start transaction
ReadCommitted          yes        READ COMMITTED      READ-COMMITTED     set session ... read committed; start transaction
RepeatableRead         yes        REPEATABLE READ     REPEATABLE-READ    set session ... repeatable read; start transaction
Serializable           yes        SERIALIZABLE        SERIALIZABLE       set session ... serializable; start transaction
Snapshot               yes        REPEATABLE READ     REPEATABLE-READ    set session ... repeatable read; start transaction with consistent snapshot
```

**Held.**  The review: no level means REPEATABLE READ whatever the server's default, `Snapshot` is accepted and `Chaos` throws.  All three hold on every image and both drivers, and the general log shows why: the driver turns every level, `Unspecified` and no level included, into `set session transaction isolation level <level>` before `start transaction`, so no level is REPEATABLE READ, `Snapshot` is REPEATABLE READ with a consistent snapshot, and `Chaos` is refused before anything is sent.  The statement is `set session`, so the level outlives the transaction ([The session after a transaction](#the-session-after-a-transaction)).  The variable to read: `transaction_isolation` on MySQL, `tx_isolation` alone on Ma10.11, both from Ma11.4; `@@tx_isolation` is the one name every MariaDB measured has, and MySQL has only `@@transaction_isolation`, so a method that reads the session's level needs the engine's name (3-3's brief names them).  Also seen: `innodb_snapshot_isolation` is ON from Ma11.8, so MariaDB's REPEATABLE READ is not the same on every supported image; its effect was not measured here.  For 3-3.

### The session after a transaction

Global level READ COMMITTED as in [Isolation](#isolation), put back in `finally`.  On one open connection (`Pooling=false`): the session's level (`@@transaction_isolation`, `@@tx_isolation`) and the level a raw `START TRANSACTION` then runs at (`innodb_trx`); `BeginTransaction(IsolationLevel.Serializable)`, the level inside; `Commit()`; the same two readings; then a `BeginTransaction()` with no level.  The same with `Rollback()`.  Then a pool (`Pooling=true;Maximum Pool Size=1`): open, the level, `BeginTransaction(Serializable)`, a `SELECT 1`, `Commit()`, the level, close; open again, the level, the raw `START TRANSACTION`'s level and `CONNECTION_ID()` against the first; with the default `ConnectionReset` and with `ConnectionReset=false`.  Also on Ma11.4 and Ma11.8.

```text
both drivers the same; My8.4, My9.7, Ma10.11, Ma11.4, Ma11.8, Ma12.3 the same (the variable each has, as in Isolation)
global READ-COMMITTED                    session variable    raw START TRANSACTION runs
same open connection
  before                                 READ-COMMITTED      READ COMMITTED
  inside BeginTransaction(Serializable)  SERIALIZABLE        (innodb_trx SERIALIZABLE)
  after Commit()                         SERIALIZABLE        SERIALIZABLE
  after Rollback() instead               SERIALIZABLE        SERIALIZABLE
  then BeginTransaction()                                    (innodb_trx REPEATABLE READ)
pooled, Maximum Pool Size=1, the same CONNECTION_ID before and after the reopen
  ConnectionReset default: before READ-COMMITTED; after Commit() SERIALIZABLE; after reopen READ-COMMITTED, raw START TRANSACTION READ COMMITTED
  ConnectionReset=false:   before READ-COMMITTED; after Commit() SERIALIZABLE; after reopen SERIALIZABLE, raw START TRANSACTION SERIALIZABLE
```

**Held.**  The review: the session stays at the transaction's level on the same open connection, and only a pooled reopen under the default `ConnectionReset` resets it.  On every image and both drivers, after a commit and after a rollback alike, the session keeps the level the driver set with `set session` ([Isolation](#isolation)), and a raw `START TRANSACTION` or any later statement outside `BeginTransaction` runs at it; the default `ConnectionReset` puts it back on the next open from the pool, and with `ConnectionReset=false` the next user of the pooled session gets SERIALIZABLE.  A later `BeginTransaction()` is not affected, since the driver sets its level again.  So a generated method that begins a transaction at a level on a caller's open connection leaves that connection changed, as 3-3's brief says; restoring the session's level afterwards is the method's own work.  For 3-3.

### After an error

A table `b_err (id INT PRIMARY KEY, v INT NOT NULL)`, a fresh connection each time.  Inside `BeginTransaction()`: `INSERT (1, 1)`; a failing command with the same transaction (`INSERT (2, NULL)`, a `NOT NULL` violation; `INSERT (1, 5)`, a duplicate key; `INSERT INTO b_err (id, v) VALUES (`, a syntax error; and an unknown column); then `SELECT COUNT(*)`, `INSERT (3, 3)` and `Commit()`; the rows that exist after.  Then a lock-wait timeout: connection A holds row 1 (`UPDATE` in a transaction); connection B, with `SET SESSION innodb_lock_wait_timeout = 1`, in a transaction inserts 30, updates row 1 (fails after 1 s), inserts 31 and commits; A rolls back.  Then a deadlock: A inserts five rows and updates row 1; B inserts 40 and updates row 2; A updates row 2 (waits, on another thread); B updates row 1.  B then reads row 40, inserts 41 with its transaction, and a second connection counts row 41 before B's `Commit()`; A rolls back.  Then the lock-wait case again on two throwaway servers, My8.4 and Ma12.3 started with `--innodb-rollback-on-timeout=ON`, and on the default My8.4 and Ma12.3 as a control, B also reading row 30, whether it is still in an InnoDB transaction, and whether a second connection sees row 31 before its `Commit()`, as in the deadlock.

```text
all four the same but for the messages' text, both drivers the same
failing command in the transaction       exception                                          then                                       rows after
INSERT (2, NULL)                         MySqlException[1048/23000 ColumnCannotBeNull]      State Open; COUNT 1; INSERT 3 ok; Commit ok [1,3]
INSERT (1, 5)                            MySqlException[1062/23000 DuplicateKeyEntry]       the same                                   [1,3]
                                           (My: "for key 'b_err.PRIMARY'", Ma: "for key 'PRIMARY'")
INSERT ... VALUES (                      MySqlException[1064/42000 ParseError]              the same                                   [1,3]
INSERT ... (id, nope)                    MySqlException[1054/42S22 BadFieldError]           the same                                   [1,3]
                                           (My: "in 'field list'", Ma: "in 'INSERT INTO'")
lock wait, innodb_rollback_on_timeout 0 on all four:
  B UPDATE row 1                         MySqlException[1205/HY000 LockWaitTimeout] after ~1000 ms
  B after                                State Open; INSERT 31 ok; Commit ok                                                   [1,2,30,31]
deadlock:
  A UPDATE row 2                         succeeds once B is chosen
  B UPDATE row 1                         MySqlException[1213/40001 LockDeadlock] "Deadlock found when trying to get lock; try restarting transaction"
  B after                                State Open; row 40 gone (COUNT 0); INSERT 41 with B's transaction: no error;
                                         B has no InnoDB transaction; row 41 already seen by another connection before B's Commit(); Commit() ok
  rows after (A rolled back)                                                                                               [1,2,41]
lock wait again, on My8.4 and Ma12.3 started with --innodb-rollback-on-timeout=ON (innodb_rollback_on_timeout 1), both drivers:
  B UPDATE row 1                         MySqlException[1205/HY000 LockWaitTimeout] after ~1000 ms, as with the option off
  B after                                State Open; row 30 gone (COUNT 0); INSERT 31 with B's transaction: no error;
                                         B has no InnoDB transaction; row 31 already seen by another connection before B's Commit(); Commit() ok
  rows after                                                                                                                   [1,2,31]
  the same probe on the default My8.4 and Ma12.3 (option 0), 3.0.0: row 30 visible to B (COUNT 1); B in an InnoDB transaction;
                                         row 31 not seen before Commit(); Commit() ok                                          [1,2,30,31]
```

**New.**  The spec records only whether the transaction is still usable, and both engines answer alike.  After a statement's own error (1048, 1062, 1064, 1054) and after a lock-wait timeout (1205, with `innodb_rollback_on_timeout` off, the default on all four), only the failed statement is undone: the transaction goes on, and the writes before and after it commit.  A deadlock (1213) rolls back the whole transaction on the server, but `MySqlTransaction` does not know it: the next command given that transaction runs outside any transaction and commits at once (row 41 was visible to another connection before `Commit()`), and `Commit()` then succeeds with nothing to commit, so a caller that goes on after 1213 writes half its work with no error.  A lock-wait timeout does the same on a server run with `innodb_rollback_on_timeout` ON, on both engines and both drivers: the same 1205, then row 30 gone, row 31 committed at once and seen by another connection before `Commit()`, and `Commit()` ok.  For 3-3: generated code that catches an exception inside a transaction cannot treat every `MySqlException` alike; after 1213, and after 1205 on a server with `innodb_rollback_on_timeout` ON, the transaction is gone and must be restarted, not continued, and the exception of 1205 is the same under either setting.  How the manual states this, and whether the family's methods do anything on 1213 and on 1205, is 3-3's to decide.

### Spatial

First, which column attribute declares a SRID: `CREATE TABLE b_spatial_syn (p <form>)` for `POINT SRID 4326`, `POINT REF_SYSTEM_ID=4326`, `POINT NOT NULL SRID 4326`, `POINT NOT NULL REF_SYSTEM_ID=4326` and `POINT REF_SYSTEM_ID=4326 NOT NULL`, with `SHOW CREATE TABLE` and the catalog (`information_schema.ST_GEOMETRY_COLUMNS` on MySQL, `information_schema.GEOMETRY_COLUMNS` on MariaDB).  Then three tables, each `id INT` and the eight columns `pt POINT`, `ls LINESTRING`, `pg POLYGON`, `g GEOMETRY`, `mpt MULTIPOINT`, `mls MULTILINESTRING`, `mpg MULTIPOLYGON`, `gc GEOMETRYCOLLECTION`, all `NULL`: `b_spatial_4326` with each column's SRID 4326 in the engine's form, `b_spatial_0` with SRID 0, and `b_spatial_any` with none.  Row 1 is seeded by `ST_GeomFromText(<wkt>, <srid>)` (4326, 0, and 4326 into the column with none; `pt` is `POINT(1 2)`, `g` is `LINESTRING(5 6,7 8)`), row 2 all `NULL`.  Row 1 read by `SELECT pt, ls, ... FROM <t> WHERE id = 1` on a fresh connection, unprepared and prepared: `GetFieldType`, `GetDataTypeName`, `GetValue`, `GetFieldValue<byte[]>`, the first four bytes as a little-endian `Int32`, and bytes 4 onward through NetTopologySuite 2.6.0's `WKBReader`.  The reverse: each column's geometry parsed by NetTopologySuite's `WKTReader`, written as four bytes of SRID, little-endian, then `new WKBWriter(ByteOrder.LittleEndian, handleSRID: false, emitZ: false, emitM: false).Write(g)`, bound by value as `byte[]` into `INSERT INTO <t> (id, <col>) VALUES (@id, @v)`, unprepared and prepared, and read back the same way.  Last, other forms bound into `pt`: a SRID that is not the column's, WKB with no SRID prefix, NetTopologySuite's EWKB (`handleSRID: true`), another geometry type, and `ST_GeomFromWKB(@v, 4326)`, `ST_GeomFromWKB(@v)` around the bound bytes.

```text
My8.4 and My9.7 the same, Ma10.11 and Ma12.3 the same; unprepared and prepared the same; both drivers the same
SRID attribute
  My   POINT SRID 4326, POINT NOT NULL SRID 4326: ok; SHOW CREATE `p` point /*!80003 SRID 4326 */; catalog SRS_ID 4326
       any REF_SYSTEM_ID=4326 form: MySqlException 1064 ParseError
  Ma   POINT REF_SYSTEM_ID=4326, POINT REF_SYSTEM_ID=4326 NOT NULL: ok; SHOW CREATE `p` point DEFAULT NULL (no SRID shown);
         catalog GEOMETRY_COLUMNS SRID 4326
       POINT SRID 4326, POINT NOT NULL SRID 4326, POINT NOT NULL REF_SYSTEM_ID=4326: MySqlException 1064 ParseError
SRID enforced on insert (SQL text ST_GeomFromText(.., 0 / 4326 / 3857) into a column of another SRID)
  My   MySqlException 3643/HY000 "The SRID of the geometry does not match the SRID of the column 'pt'. .."
  Ma   ok, stored with the value's SRID (no check)
reads, every column of the eight types, all three tables, all four
  GetFieldType Byte[]; GetDataTypeName GEOMETRY; GetValue Byte[]; <byte[]> SRID(4, LE) + WKB
  WKB: byte order 0x01 (little-endian), type 1..7 = Point, LineString, Polygon, Point/LineString (GEOMETRY holds what was put),
       MultiPoint, MultiLineString, MultiPolygon, GeometryCollection; 2D; sizes 25, 45, 97, 45, 55, 95, 106, 75
  pt, SRID 4326 (b_spatial_4326 and b_spatial_any), seeded ST_GeomFromText('POINT(1 2)', 4326):
    My  0xE6100000 0101000000 0000000000000040 000000000000F03F -> NTS POINT (2 1); server ST_AsText POINT(1 2)
    Ma  0xE6100000 0101000000 000000000000F03F 0000000000000040 -> NTS POINT (1 2); server ST_AsText POINT(1 2)
    (every type the same: on My every coordinate pair of a SRID 4326 value is swapped against ST_AsText, on Ma none is)
  pt, SRID 0 (b_spatial_0): all four 0x00000000 0101000000 ..F03F ..0040 -> NTS POINT (1 2); ST_AsText POINT(1 2)
  WKBReader's Geometry.SRID after reading the WKB part: -1 (the converter sets it from the prefix)
  NULL: IsDBNull True; GetValue DBNull; <byte[]> InvalidCastException "Unable to cast object of type 'System.DBNull' to type 'System.Byte[]'." (both drivers)
writes, SRID + LE WKB bound as byte[] by value, 8 types x 3 tables x unprepared/prepared = 48 each server
  all four: rows 1; the stored bytes equal the bound bytes; WKBReader + SRID prefix EqualsExact the NTS geometry, SRID 4326/0 kept
  (My shows each 4326 value swapped in ST_AsText, e.g. bound X=1 Y=2 -> POINT(2 1); Ma POINT(1 2))
other forms bound into pt, unprepared and prepared the same
                                         My                                        Ma
  SRID 0 bytes, column SRID 4326          3643                                      rows 1, stored SRID 0
  SRID 4326 bytes, column SRID 0          3643                                      rows 1, stored SRID 4326
  SRID 3857 bytes, column SRID 4326       3643                                      rows 1, stored SRID 3857
  SRID 3857 bytes, column with no SRID    rows 1, ST_SRID 3857                      rows 1, ST_SRID 3857
  plain WKB (no SRID prefix)              1416/22003 "Cannot get geometry object from data you send to the GEOMETRY field"   (both)
  NTS EWKB (handleSRID: true)             1416                                      1416
  LINESTRING bytes into POINT             1416                                      1366/22007 "Incorrect POINT value: 'LINESTRING(1 2,3 4)' for column .."
  POINT bytes into GEOMETRYCOLLECTION     1416                                      rows 1, stored a POINT
  ST_GeomFromWKB(@v, 4326), plain WKB     rows 1, SRID 4326, X and Y swapped        rows 1, SRID 4326, as given
  ST_GeomFromWKB(@v), plain WKB           3643 (SRID 0 into a 4326 column)          rows 1, SRID 0
  ST_GeomFromWKB(@v, 4326), SRID+WKB      3037/22023 "Invalid GIS data provided to function st_geomfromwkb."
                                                                                    rows 1, stored NULL (no error)
aside, SQL text: ST_GeomFromText('MULTIPOINT ((1 2), (3 4))', 4326), the form NetTopologySuite's WKTWriter writes
  My  MULTIPOINT((1 2),(3 4));  Ma  NULL (no error);  'MULTIPOINT (1 2, 3 4)' reads on both
```

**Held with a difference.**  A spatial value arrives on both engines, both drivers and both protocols as `byte[]`, `GetFieldType` `Byte[]` and `GetDataTypeName` `GEOMETRY` for every one of the eight types, laid out as four bytes of SRID, little-endian, then little-endian 2D WKB; `WKBReader` reads the WKB part of every type, and the SRID is the prefix's, not `WKBReader`'s (-1).  The same form bound as `byte[]` by value, unprepared or prepared, is stored byte for byte and reads back to an equal geometry with its SRID, for SRID 4326, SRID 0, and SRID 4326 in a column with none, so the converter needs no `ST_GeomFromWKB`: plain WKB and EWKB are refused (1416), and `ST_GeomFromWKB(@v, 4326)` with plain WKB stores it but swaps the axes on MySQL ([Spatial axis order and edge cases](#spatial-axis-order-and-edge-cases)).  The differences: MySQL refuses a value whose SRID is not the column's (3643), while MariaDB keeps the value's SRID whatever the column declares, and MariaDB stores a `POINT` in a `GEOMETRYCOLLECTION` column and refuses another type with 1366 where MySQL gives 1416.  The column attribute is `SRID 4326` on MySQL and `REF_SYSTEM_ID=4326`, before `NOT NULL`, on MariaDB; each refuses the other's (1064), and MariaDB's `SHOW CREATE TABLE` does not show it though its catalog does.  This concerns 3-7: the converter reads and writes the measured form on both engines, a test of a SRID mismatch differs by engine, and the end-to-end tables declare the SRID in each engine's form (`spatial_4326` in [`probes/schema.md`](probes/schema.md), one table per engine).

### Spatial axis order and edge cases

A table `b_spatial_axis (id INT, pt POINT <SRID 4326>, g GEOMETRY <SRID 4326>, u GEOMETRY)`, the SRID in each engine's form.  A NetTopologySuite `Point(X = -73.98, Y = 40.75)`, longitude then latitude, SRID 4326, bound as SRID + little-endian WKB (`0xE6100000 0101000000 1F85EB51B87E52C0 0000000000604440`) by value into `pt`, unprepared and prepared, into `g`, into `u`, and with SRID 0 into `u`; then by SQL text `ST_GeomFromText('POINT(40.75 -73.98)', 4326)`, `ST_GeomFromText('POINT(-73.98 40.75)', 4326)`, on MySQL `ST_GeomFromText(.., 4326, 'axis-order=long-lat')`, and `ST_SRID(POINT(-73.98, 40.75), 4326)`; then the plain WKB through `ST_GeomFromWKB(@v, 4326)` and with `'axis-order=long-lat'` and `'axis-order=lat-long'`; and `ST_AsBinary(pt)` (and on MySQL `ST_AsBinary(pt, 'axis-order=long-lat')`) through `WKBReader`.  Each stored value read back as raw bytes through `WKBReader` and with `ST_AsText`, `ST_SRID`, `ST_X`, `ST_Y`, and on MySQL `ST_Longitude`, `ST_Latitude`.  A point with a value outside [-90, 90]: `Point(-120.5, 40.75)` and `Point(40.75, -120.5)` bound the same way, and both by `ST_GeomFromText`.  Empty geometries: NetTopologySuite's `POINT EMPTY` (`CreatePoint((Coordinate)null)`) bound into `pt` (also prepared), `g`, `u` with SRID 0, and through `ST_GeomFromWKB(@v, 4326)`; `ST_GeomFromText('POINT EMPTY', 4326)`; `GEOMETRYCOLLECTION EMPTY`, `LINESTRING EMPTY` and `MULTIPOINT EMPTY` bound into `g`; each with `ST_IsEmpty` and `ST_AsBinary` through `WKBReader`.  Big-endian: `WKBWriter(ByteOrder.BigEndian, ..)` after a little-endian SRID into `pt` (also prepared) and `u`, with SRID 0 into `u`, with a big-endian SRID too, and the plain big-endian WKB through `ST_GeomFromWKB(@v, 4326)`.

```text
My8.4 and My9.7 the same, Ma10.11 and Ma12.3 the same; unprepared and prepared the same; both drivers the same
                                     raw bytes -> NTS          ST_AsText            ST_X    ST_Y    ST_Longitude ST_Latitude
NTS Point(-73.98, 40.75) bound as SRID 4326 + WKB, into pt, g, or u (no SRID)
  My                                 POINT (-73.98 40.75)      POINT(40.75 -73.98)  40.75   -73.98  -73.98       40.75
  Ma                                 POINT (-73.98 40.75)      POINT(-73.98 40.75)  -73.98  40.75   -
the same with SRID 0, into u
  My                                 POINT (-73.98 40.75)      POINT(-73.98 40.75)  -73.98  40.75   3726 "only defined for geographic spatial reference systems"
ST_GeomFromText('POINT(40.75 -73.98)', 4326)
  My                                 POINT (-73.98 40.75)      POINT(40.75 -73.98)  40.75   -73.98  -73.98       40.75
  Ma                                 POINT (40.75 -73.98)      POINT(40.75 -73.98)  40.75   -73.98  -
ST_GeomFromText('POINT(-73.98 40.75)', 4326)
  My                                 POINT (40.75 -73.98)      POINT(-73.98 40.75)  -73.98  40.75   40.75        -73.98
  Ma                                 POINT (-73.98 40.75)      POINT(-73.98 40.75)  -73.98  40.75   -
My: ST_GeomFromText('POINT(-73.98 40.75)', 4326, 'axis-order=long-lat') and ST_SRID(POINT(-73.98, 40.75), 4326)
                                     POINT (-73.98 40.75)      POINT(40.75 -73.98)  40.75   -73.98  -73.98       40.75
  Ma ST_SRID(geom, srid): 1582 "Incorrect parameter count in the call to native function 'ST_SRID'"
plain WKB of the NTS point through ST_GeomFromWKB
  My (@v, 4326) and (@v, 4326, 'axis-order=lat-long')
                                     POINT (40.75 -73.98)      POINT(-73.98 40.75)  -73.98  40.75   40.75        -73.98
  My (@v, 4326, 'axis-order=long-lat')
                                     POINT (-73.98 40.75)      POINT(40.75 -73.98)  40.75   -73.98  -73.98       40.75
  Ma (@v, 4326)                      POINT (-73.98 40.75)      POINT(-73.98 40.75)  -73.98  40.75   -
  Ma (@v, 4326, 'axis-order=..')     1582 "Incorrect parameter count in the call to native function 'ST_GeomFromWKB'"
ST_AsBinary(pt) of the bound point through WKBReader
  My POINT (40.75 -73.98); with 'axis-order=long-lat' POINT (-73.98 40.75);  Ma POINT (-73.98 40.75)
a value outside [-90, 90]
  My  bytes Point(-120.5, 40.75) into pt or u: rows 1; ST_AsText POINT(40.75 -120.5); ST_Longitude -120.5; ST_Latitude 40.75
      bytes Point(40.75, -120.5) into pt: rows 1 (no error); every function on it: 3732/22S03 "A parameter of function st_x
        contains a geometry with latitude -120.500000, which is out of range. .."  (ST_AsText POINT(-120.5 40.75))
      ST_GeomFromText('POINT(-120.5 40.75)', 4326): 3617/22S03 "Latitude -120.500000 is out of range in function st_geomfromtext. .."
      ST_GeomFromText('POINT(40.75 -120.5)', 4326): ok, raw POINT (-120.5 40.75)
  Ma  all five stored as given, no error
empty geometries; NTS POINT EMPTY as SRID + WKB: 0xE6100000 0101000000 000000000000F8FF 000000000000F8FF (NaN, NaN)
  POINT EMPTY bound into pt, g (SRID 4326), u (SRID 0), and plain WKB through ST_GeomFromWKB(@v, 4326)
    My  rows 1; stored bytes the same NaN, NaN; raw -> NTS POINT EMPTY; ST_AsBinary -> NTS POINT EMPTY; ST_IsEmpty 0;
        ST_AsText NULL; ST_SRID, ST_X, ST_Y, ST_Longitude, ST_Latitude 3037/22023 "Invalid GIS data provided to function st_x."
    Ma  rows 1; stored bytes the same NaN, NaN; raw -> NTS POINT EMPTY; ST_AsBinary -> NTS POINT EMPTY; ST_IsEmpty 0;
        ST_AsText POINT(0 0); ST_X 0; ST_Y 0; ST_SRID 4326 (0 for u)
  ST_GeomFromText('POINT EMPTY', 4326)
    My  3037 "Invalid GIS data provided to function st_geomfromtext."    Ma  ok, stored NULL
  GEOMETRYCOLLECTION EMPTY bytes into g
    My  rows 1; 0xE6100000 0107000000 00000000; NTS GEOMETRYCOLLECTION EMPTY; ST_AsText GEOMETRYCOLLECTION EMPTY; ST_IsEmpty 1
    Ma  rows 1; the same bytes and NTS reading; ST_AsText GEOMETRYCOLLECTION EMPTY; ST_IsEmpty 0
  LINESTRING EMPTY, MULTIPOINT EMPTY bytes into g
    My  1416
    Ma  rows 1; NTS LINESTRING EMPTY / MULTIPOINT EMPTY; ST_AsText NULL / "MULTIPOINT)"; ST_IsEmpty 0
big-endian WKB: 0xE6100000 00 00000001 C0527EB851EB851F 4044600000000000
  after a LE SRID, into pt (unprepared and prepared) or u; with SRID 0 into u; after a BE SRID into pt
    all four  MySqlException 1416/22003 "Cannot get geometry object from data you send to the GEOMETRY field"
  plain BE WKB through ST_GeomFromWKB(@v, 4326)
    all four  rows 1, stored little-endian (order byte 0x01); My raw POINT (40.75 -73.98) (swapped, as LE plain WKB); Ma raw POINT (-73.98 40.75)
```

**Held with a difference.**  The review's three measurements hold.  On MySQL, for a SRID 4326 value, the raw bytes keep longitude first: a NetTopologySuite point with X the longitude, bound as SRID + WKB, reads back from the raw bytes with the same X, while `ST_AsText` and `ST_X` show the latitude first and `ST_Longitude` gives X; a point written in SQL text in MySQL's own order, `POINT(40.75 -73.98)`, arrives with X the longitude, -73.98.  So on MySQL a user's `Point.X` is the longitude for SRID 4326 (and for any SRID the value carries, in a column with none), and for SRID 0 it is the first coordinate as `ST_AsText` shows it.  On MariaDB every coordinate is stored and shown as given, so `Point.X` is whatever the SQL text or the user put first.  A `POINT EMPTY` is stored with no error, but not as the review put it: on both engines the bytes keep NetTopologySuite's NaN, NaN and read back as `POINT EMPTY` through the raw bytes and through `ST_AsBinary`; it is MariaDB's functions that show it as `POINT(0 0)`, and MySQL's that refuse it (3037, `ST_AsText` NULL).  Big-endian WKB after the SRID is refused with 1416 on all four, prepared too; only `ST_GeomFromWKB` accepts it.  New: MySQL does not check the range of coordinates bound as raw bytes, so a point with the latitude outside [-90, 90] is stored and every function then refuses it (3732), where `ST_GeomFromText` refuses it at insert (3617); MariaDB checks no range.  `ST_GeomFromWKB(@v, 4326)` reads plain WKB as latitude first on MySQL unless given `'axis-order=long-lat'`, an argument MariaDB refuses (1582), so no one SQL form of it serves both engines, which the raw SRID + WKB form avoids.  This concerns 3-7: the converter writes little-endian and binds the raw form, the manual states that on MySQL `Point.X` of a SRID 4326 value is the longitude, the reverse of `ST_AsText` and `ST_X`, and on MariaDB the first coordinate as written, and an empty point is refused by the converter or stated as a limit, since MySQL stores what its functions then refuse and MariaDB stores what its functions read as `POINT(0 0)`.

### JSON

Reads: a table `b_json (id INT, doc JSON)` with `'{"a": 1, "b": [true, null]}'` and `NULL`; `SELECT doc, JSON_OBJECT('k', id), JSON_EXTRACT(doc, '$.b')`, unprepared and prepared: `GetFieldType`, `GetDataTypeName`, `GetValue`, `<string>`, `GetString`; and the column's `COLUMN_TYPE` and MariaDB's check constraint from `information_schema`.  Binding: a table `b_jbind (id INT, doc JSON)`, MySQL's `json` and MariaDB's `longtext ... CHECK (json_valid(doc))` (`SHOW CREATE TABLE`); a `string` bound into `INSERT INTO b_jbind (id, doc) VALUES (<id>, @doc)` by value and with `MySqlDbType.JSON`, on a command and a batch command, unprepared and prepared: an object with a quote, a backslash and `é`, the scalar `"text"`, `42`, the text `not json`, and `DBNull`; read back with `GetFieldValue<string>`, `JSON_TYPE` and `JSON_VALID`.  And `SELECT JSON_EXTRACT(@j, '$.a'), JSON_TYPE(@j)` with the text bound both ways.

```text
both drivers the same but for the text of InvalidCastException on NULL; unprepared and prepared the same unless said
reads
  COLUMN_TYPE     My8.4, My9.7: json        Ma10.11, Ma12.3: longtext, CHECK json_valid(`doc`)
  doc, JSON_OBJECT, JSON_EXTRACT: FieldType String on all four; DataTypeName JSON on My, VARCHAR on Ma
    <string>, GetString  "{"a": 1, "b": [true, null]}", "{"k": 1}", "[true, null]"
  NULL            GetValue DBNull; <string>, GetString InvalidCastException
binding, by value and +JSON the same unless said
  object, "text", 42     all four, every mode: stored; <string> the text as bound; JSON_TYPE OBJECT, STRING, INTEGER; JSON_VALID 1
  not json               My8.4, My9.7: MySqlException 3140/22032 "Invalid JSON text: "Invalid value." at position 1 in value for column 'b_jbind.doc'."
                         Ma10.11, Ma12.3: MySqlException 4025/23000 "CONSTRAINT `b_jbind.doc` failed for `spike`.`b_jbind`"
  DBNull                 NULL stored; except +JSON on a prepared command on Ma10.11, Ma12.3: MySqlException 1210/HY000
                         "Incorrect arguments to mysqld_stmt_execute"
  JSON_EXTRACT(@j, '$.a'), JSON_TYPE(@j)   all four, both ways: "1", OBJECT
```

**Held.**  The research: `JSON` is `string`, MySQL's wire type `JSON` and MariaDB's `LONGTEXT`.  `GetFieldValue<string>` reads a `JSON` column and a JSON function's result on both engines, and `GetFieldType` is `String` on both; only `GetDataTypeName` differs.  A `string` binds into a JSON column by value on both engines, and MariaDB's `LONGTEXT` with its check constraint accepts the bound text; `MySqlDbType.JSON` changes nothing unprepared.  Text that is not JSON is refused by both, MySQL with 3140 and MariaDB through its constraint with 4025, a difference of number the manual can state.  Only prepared, on MariaDB, a `NULL` with the type set to `JSON` is refused (1210), so a binder that set the type would break nullable JSON parameters under `Prepare()`; by value it never arises.  For 3-2 and 3-6: JSON text binds as a plain `string`, and the converters read from `string` on both engines alike.

### `VECTOR`

My9.7 and Ma12.3 only; the other two have no `VECTOR`.  A table `b_vector (id INT, v VECTOR(3))` with `[1.5,2,3]` (`STRING_TO_VECTOR`, `VEC_FromText`) and `NULL`.  Reads: `GetFieldType`, `GetDataTypeName`, `GetValue`, `<ReadOnlyMemory<float>>`, `<float[]>`, `<byte[]>`, unprepared and prepared.  Binding: `INSERT INTO b_vector (id, v) VALUES (@id, @v)` with `@v` holding a `ReadOnlyMemory<float>`, a `float[]` and a `byte[]` of the twelve little-endian floats, by value, then the first two with `MySqlDbType.Vector` (2.5.0 and later), unprepared and prepared; what is stored read back with `HEX(v)`.  On 2.4.0, 2.5.0 and 3.0.0.

```text
2.5.0 and 3.0.0 the same; unprepared and prepared the same unless said
reads   My9.7   FieldType ReadOnlyMemory`1; DataTypeName VECTOR; <ReadOnlyMemory<float>> [1.5,2,3]
                <float[]>, <byte[]> InvalidCastException; NULL: IsDBNull True, <ReadOnlyMemory<float>> InvalidCastException
        Ma12.3  FieldType Byte[]; DataTypeName BLOB; <byte[]> 0x0000C03F0000004000004040 (three little-endian float32)
                <ReadOnlyMemory<float>>, <float[]> InvalidCastException
        2.4.0   My9.7: the query fails, NotImplementedException "Reading 242 not implemented"; Ma12.3: as 2.5.0
bind                                   My9.7               Ma12.3                                         2.4.0, both
ReadOnlyMemory<float> by value         stored              stored                                         NotSupportedException "Parameter type ReadOnlyMemory`1 is not supported; see https://mysqlconnector.net/param-type."
float[] by value                       stored              unprepared stored; prepared MySqlException     NotSupportedException "Parameter type Single[] is not supported; ..."
                                                           1292/22007 "Incorrect vector value: '..' for column `spike`.`b_vector`.`v` at row 1"
byte[] of 12 LE floats by value        stored              stored                                         stored
ReadOnlyMemory<float> + Vector         stored              stored                                         (no MySqlDbType.Vector)
float[] + Vector                       stored              stored
stored = HEX 0000C03F0000004000004040 on both engines, the seeded row's bytes
```

**Held, with new findings.**  The research: MySQL's `VECTOR` reads as `ReadOnlyMemory<float>` from 2.5, and MariaDB's as `byte[]`.  Both hold on 2.5.0 and 3.0.0, and on 2.4.0 a result with a MySQL `VECTOR` column cannot be read at all.  New: from 2.5.0 a `ReadOnlyMemory<float>` binds by value into a `VECTOR` on both engines, unprepared and prepared, and stores the same bytes as the type set to `MySqlDbType.Vector`; a `float[]` does too unprepared, but prepared on MariaDB it is refused (1292).  2.4.0 refuses both by value, and a `byte[]` of little-endian floats binds on every driver.  For 3-1a and 3-2: `VECTOR` is `ReadOnlyMemory<float>` on MySQL and `byte[]` on MariaDB, and needs 2.5.0 on MySQL; binding by value needs no `MySqlDbType` for generated code, which runs unprepared.

### `MySql.Data`

**Held**, not measured again, as the spec says: nothing was run.  The research's finding stands that `MySql.Data` is refused, and 3-5 needs only its namespace, `MySql.Data.MySqlClient`.

### The floor

What generated code needs of the driver, and the release that added it, from nuget.org's list of releases and their `.nuspec` target frameworks and from the driver's version history (`docs/content/overview/version-history.md` at `master`, read 2026-12-04).  Then, on five releases, a `DbBatch` whose item takes its four parameters from `DbBatchCommand.CreateParameter()` (an `INT`, a `DateOnly`, a `TimeOnly` and a `decimal`) and runs; `GetFieldValue<DateOnly>` of a `DATE`, `<TimeOnly>` of a `TIME(3)`, `<MySqlDecimal>` of a `DECIMAL(65,30)` holding 64 digits; whether `MySqlDbType.Vector` exists; and a `SELECT` of a `VECTOR(3)` column on My9.7 and Ma12.3.

```text
release  published   target frameworks (lib/)                                   adds what generated code needs
2.0.0    2021-11-09  net45 net461 net471 netcoreapp3.1 net5.0 net6.0 ns2.0 ns2.1   DbBatch (.NET 6 API), DateOnly, TimeOnly
2.1.0    2021-11-28  the same                                                    MySqlDecimal (#1070)
2.2.0    2022-11-08  net461 net471 netcoreapp3.1 net6.0 net7.0 ns2.0 ns2.1
2.3.0    2023-11-14  net462 net471 net48 net6.0 net7.0 net8.0 ns2.0 ns2.1         DbBatchCommand.CreateParameter (#1352)
2.4.0    2024-11-12  net462 net471 net48 net6.0 net8.0 net9.0 ns2.0 ns2.1
2.5.0    2025-11-12  net462 net471 net48 net6.0 net8.0 net9.0 net10.0 ns2.0 ns2.1  VECTOR (#1549); State Broken on a network error (#1599)
2.6.0    2026-06-02  the same as 2.5.0 (2.6.2 of 2026-08-11 likewise)
3.0.0    2026-11-12  net462 net471 net48 net8.0 net10.0 net11.0 ns2.0 ns2.1        VARBINARY(16) no longer a Guid under GuidFormat=Binary16 (#1691)
no patch release adds any of these

                         2.2.7               2.3.0, 2.4.0                      2.5.0, 3.0.0
batch item CreateParameter   NotSupportedException "Specified method is not supported."   1 row inserted   1 row inserted
DateOnly, TimeOnly, MySqlDecimal reads          all four: read, every release
MySqlDbType.Vector       absent              absent                            defined
My9.7 SELECT of a VECTOR column
                         MySqlException 0 "Failed to read the result set." at ExecuteReader
                                             NotImplementedException "Reading 242 not implemented" (scanning the row)
                                                                               GetFieldType ReadOnlyMemory<float>, VECTOR;
                                                                               <ReadOnlyMemory<float>> [1.5,2,3]
Ma12.3 VECTOR column     every release: GetFieldType Byte[], BLOB; <byte[]> 12 bytes, little-endian floats
```

**The candidate is 2.5.0**, the newest of the releases that add what the type map and generated code call: `DbBatch` and `DateOnly`/`TimeOnly` (2.0.0), `MySqlDecimal` (2.1.0), `CreateParameter()` on a batch command (2.3.0), `VECTOR` (2.5.0).  Each release below it is ruled out:

- **2.0.0 to 2.2.x**: a batch command's `CreateParameter()` throws `NotSupportedException`, and every generated collection method calls it.  2.0.0 also lacks `MySqlDecimal`, the override the manual offers for a wide `DECIMAL`.
- **2.3.x and 2.4.0**: on MySQL 9.7 any result that holds a `VECTOR` column throws `NotImplementedException` while the row is read, whatever the code asks of it; a `ReadOnlyMemory<float>` parameter throws `NotSupportedException` ([`VECTOR`](#vector)); and `MySqlDbType.Vector` does not exist.

**What a project on 2.4.0, just below the floor, gets.**  Generated code compiles on it unless it names `MySqlDbType.Vector`, which a binder need not, since a `ReadOnlyMemory<float>` binds by value from 2.5.0.  It fails at run time on MySQL 9.7: a query whose result holds a `VECTOR` column throws `NotImplementedException`, and binding a `ReadOnlyMemory<float>` throws `NotSupportedException`.  MariaDB's `VECTOR` reads as `byte[]` on every release, and MySQL 8.4 has no such type.  3-5 turns this into the floor's diagnostic.

**The read table on 2.5.0 and 3.0.0** (every section of this part ran on both): the drivers read, bind and run alike everywhere but in one place.  Under `GuidFormat=Binary16`, `TimeSwapBinary16`, `LittleEndianBinary16` or `OldGuids=true`, 2.5.0 reads a `VARBINARY(16)` column as a `Guid` and its `GetFieldValue<byte[]>` throws, as `BINARY(16)`'s does on both; 3.0.0 reads it as `byte[]` ([Booleans and GUIDs](#booleans-and-guids)).  Under the default connection string the two agree.  Otherwise only the wording of `InvalidCastException` differs.

**New.**  The research's version history holds: `DbBatch` and `DateOnly` from 2.0, `MySqlDecimal` from 2.1, `VECTOR` from 2.5.  It did not name `CreateParameter()` on a batch command (2.3.0), which moves the floor past 2.2, nor that 2.3 and 2.4 cannot read a result holding a MySQL `VECTOR`.  3.0.0 dropped `net9.0` as well as `net6.0` (`net7.0` went in 2.4.0); a `net9.0` project takes the `net8.0` build.

**Proposed: `MySqlConnector` 2.5.0**, with no probe column.  The one difference between 2.5.0 and 3.0.0, a `VARBINARY(16)` column under a `GuidFormat` that maps `BINARY(16)` to `Guid`, is a choice of the connection string like `BINARY(16)`'s own, which the outline already states as a limit; so it is proposed as a further sentence of that limit, for drivers before 3.0.0, and not as a column of the probe.  The alternatives: the floor at 3.0.0, released 2026-11-12, which would refuse every 2.x; or a probe column for it.

**Accepted:** not yet; the owner accepts the floor before 3-5 starts.

### A column computed from a parameter

Ten texts from the spec's row, `SELECT id * @p FROM customers` (Q1) to `SELECT CASE WHEN @p THEN 1 ELSE 0 END FROM customers` (Q8), with `CASE WHEN @p THEN name ELSE id END` (Q9), where the parameter picks the branch, and `CASE WHEN id > 1 THEN @p ELSE id END` (Q10), whose rows with an `id` above 1 take the parameter's branch; and twelve with the parameter inside a cast (C1 to C12).  For each, on a fresh connection: `Prepare()` with `?`, the first result column read from the prepared statement the driver keeps (`MySqlConnection.Session` -> `ServerSession.TryGetPreparedStatement` -> `PreparedStatement.Columns`, by reflection, as in part 1's [Reflection](#reflection)); `Prepare()` of the text with the driver's literal in place of `@p`, read the same way; then the text run unprepared and run prepared with `@p` bound, each value on its own connection, the column read from the reader's own column definitions (`ResultSet.m_columnDefinitions`, by reflection), with `GetDataTypeName` and `GetFieldType`, and every row read, the row the parameter reaches (the second, `id` 2, for Q10 and C12, the first elsewhere) with `GetValue` and with `GetFieldValue<T>` for the C# type the prepare with `?` gives (`LONGLONG` `long`, `LONG` `int` and also `long`, `NEWDECIMAL` `decimal`, `DOUBLE` `double`, a text type `string`, `DATETIME` `DateTime`; MariaDB's `NULL` none, so `GetValue`'s type).  Values: `int` 7, `long` 7, `decimal` 2.5m and 2m, `double` 2.5, `string` "3" and "abc", `bool` true, `DateTime` 2026-01-02 03:04:05, `DBNull`, and to try magnitude and scale `int.MaxValue`, `long` 9000000000, `decimal` 2.50m and `double` 1e300 (literals `7`, `2.5`, `2`, `2.50`, `1E+300`, `'3'`, `true`, `timestamp('2026-01-02 03:04:05.000000')`, `NULL`, as [The literal the driver writes](#the-literal-the-driver-writes) gives them).  On the four default and floor images with both drivers, and on Ma11.4 and Ma11.8 with 3.0.0.

```text
2.5.0 and 3.0.0 the same: every type, value and exception type (3.0.0's InvalidCastException says
  "Can't convert X to Y for column ..", 2.5.0's often "Unable to cast object of type ..").
MariaDB: Ma10.11, Ma11.4, Ma11.8, Ma12.3 the same, but for the collation id of a text column (Ma10.11 45, the others 224).
MySQL: My8.4 and My9.7 the same, but for Q7's prepared DateTime column and the text C6 and C9 read prepared for DateTime (shown).
Prepare of the text with the literal: on all six, the same column as the unprepared run, in type, length,
  decimals and flags, for every text and value; where the run fails (C3 with 1e300d, and C1's second row with it, error 1690)
  the prepare succeeds.
Column: TYPE(length,decimals); NN the NOT_NULL flag; text = a character set other than binary.  No column had UNSIGNED.
Get: <T> GetFieldValue<T> on the row the parameter reaches: row 2 (id 2) for Q10 and C12, row 1 elsewhere.  Every row is
  read.  ok = the value GetValue gives; lossy: value=read, where the read differs; xFoo = InvalidCastException
  "Can't convert Foo"; overflow = OverflowException; xNULL = the row's value is NULL; row N error = the run fails at
  row N, after the row read.  No row takes the parameter for COALESCE with null, nor for GREATEST with 'abc', 0 as a
  number (MariaDB's Q4, C5 on both), or true, 1 as id 1 is: the value read is row 1's id.

values in order: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d

Q1  SELECT id * @p FROM customers
 MySQL
  prepare ?    LONGLONG(31,0) -> long
  unprepared   LONGLONG(12,0) NN: int long 2m true | NEWDECIMAL(14,1) NN: 2.5m 2.5d | DOUBLE(23,31) NN: '3' 'abc' 1e300d | NEWDECIMAL(32,6): DateTime | DOUBLE(11,0): null | LONGLONG(21,0) NN: intMax 9e9L | NEWDECIMAL(15,2) NN: 2.50m
  prepared     LONGLONG(31,0): int long '3' 'abc' true null intMax 9e9L | NEWDECIMAL(67,30): 2.5m 2m 2.50m | DOUBLE(23,31): 2.5d 1e300d | NEWDECIMAL(32,6): DateTime
  Get unprep   <long> ok: int long 2m true DateTime intMax 9e9L | lossy: 2.5m=2 2.5d=2 2.50m=2 | xDouble: '3' 'abc' 1e300d | xNULL: null
  Get prepared <long> ok: int long 2m '3' 'abc' true DateTime intMax 9e9L | lossy: 2.5m=2 2.50m=2 | xDouble: 2.5d 1e300d | xNULL: null
 MariaDB
  prepare ?    DOUBLE(17,0) -> double
  unprepared   LONGLONG(12,0) NN: int long 2m | NEWDECIMAL(14,1) NN: 2.5m 2.5d | DOUBLE(23,31) NN: '3' 'abc' 1e300d | LONGLONG(16,0) NN: true | NEWDECIMAL(32,6): DateTime | DOUBLE(17,0): null | LONGLONG(21,0) NN: intMax 9e9L | NEWDECIMAL(15,2) NN: 2.50m
  prepared     LONGLONG(21,0): int intMax | LONGLONG(31,0): long 9e9L | NEWDECIMAL(14,1): 2.5m | NEWDECIMAL(12,0): 2m | DOUBLE(23,31): 2.5d '3' 'abc' 1e300d | LONGLONG(14,0): true | LONGLONG(25,0): DateTime | DOUBLE(17,0): null | NEWDECIMAL(15,2): 2.50m
  Get unprep   <double> xInt64: int long 2m true intMax 9e9L | ok: 2.5m 2.5d '3' 'abc' DateTime 2.50m 1e300d | xNULL: null
  Get prepared <double> xInt64: int long true DateTime intMax 9e9L | ok: 2.5m 2m 2.5d '3' 'abc' 2.50m 1e300d | xNULL: null

Q2  SELECT total * @p FROM orders
 MySQL
  prepare ?    NEWDECIMAL(67,30) -> decimal
  unprepared   NEWDECIMAL(13,2) NN: int long 2m true | NEWDECIMAL(14,3) NN: 2.5m 2.5d | DOUBLE(23,31) NN: '3' 'abc' 1e300d | NEWDECIMAL(32,8): DateTime | DOUBLE(12,2): null | NEWDECIMAL(22,2) NN: intMax 9e9L | NEWDECIMAL(15,4) NN: 2.50m
  prepared     NEWDECIMAL(67,30): int long 2.5m 2m '3' 'abc' true null intMax 9e9L 2.50m | DOUBLE(23,31): 2.5d 1e300d | NEWDECIMAL(32,8): DateTime
  Get unprep   <decimal> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m | xNULL: null | overflow: 1e300d
  Get prepared <decimal> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m | xNULL: null | overflow: 1e300d
 MariaDB
  prepare ?    DOUBLE(19,2) -> double
  unprepared   NEWDECIMAL(13,2) NN: int long 2m | NEWDECIMAL(14,3) NN: 2.5m 2.5d | DOUBLE(23,31) NN: '3' 'abc' 1e300d | NEWDECIMAL(17,2) NN: true | NEWDECIMAL(32,8): DateTime | DOUBLE(19,2): null | NEWDECIMAL(22,2) NN: intMax 9e9L | NEWDECIMAL(15,4) NN: 2.50m
  prepared     NEWDECIMAL(22,2): int intMax | NEWDECIMAL(32,2): long 9e9L | NEWDECIMAL(14,3): 2.5m | NEWDECIMAL(13,2): 2m | DOUBLE(23,31): 2.5d '3' 'abc' 1e300d | NEWDECIMAL(15,2): true | NEWDECIMAL(26,2): DateTime | DOUBLE(19,2): null | NEWDECIMAL(15,4): 2.50m
  Get unprep   <double> ok: int long 2.5m 2m 2.5d '3' 'abc' true intMax 9e9L 2.50m 1e300d | lossy: DateTime=101300510152025.02 | xNULL: null
  Get prepared <double> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null

Q3  SELECT @p + 1
 MySQL
  prepare ?    LONGLONG(22,0) -> long
  unprepared   LONGLONG(3,0) NN: int long 2m true | NEWDECIMAL(5,1) NN: 2.5m 2.5d | DOUBLE(23,31) NN: '3' 'abc' 1e300d | NEWDECIMAL(23,6): DateTime | DOUBLE(2,0): null | LONGLONG(12,0) NN: intMax 9e9L | NEWDECIMAL(6,2) NN: 2.50m
  prepared     LONGLONG(22,0): int long '3' 'abc' true null intMax 9e9L | NEWDECIMAL(68,30): 2.5m 2m 2.50m | DOUBLE(23,31): 2.5d 1e300d | NEWDECIMAL(23,6): DateTime
  Get unprep   <long> ok: int long 2m true DateTime intMax 9e9L | lossy: 2.5m=3 2.5d=3 2.50m=3 | xDouble: '3' 'abc' 1e300d | xNULL: null
  Get prepared <long> ok: int long 2m '3' 'abc' true DateTime intMax 9e9L | lossy: 2.5m=3 2.50m=3 | xDouble: 2.5d 1e300d | xNULL: null
 MariaDB
  prepare ?    DOUBLE(17,0) -> double
  unprepared   LONG(3,0) NN: int long 2m | NEWDECIMAL(5,1) NN: 2.5m 2.5d | DOUBLE(23,31) NN: '3' 'abc' 1e300d | LONG(7,0) NN: true | NEWDECIMAL(23,6): DateTime | DOUBLE(17,0): null | LONGLONG(12,0) NN: intMax 9e9L | NEWDECIMAL(6,2) NN: 2.50m
  prepared     LONGLONG(12,0): int intMax | LONGLONG(22,0): long 9e9L | NEWDECIMAL(5,1): 2.5m | NEWDECIMAL(3,0): 2m | DOUBLE(23,31): 2.5d '3' 'abc' 1e300d | LONG(5,0): true | LONGLONG(16,0): DateTime | DOUBLE(17,0): null | NEWDECIMAL(6,2): 2.50m
  Get unprep   <double> xInt32: int long 2m true | ok: 2.5m 2.5d '3' 'abc' DateTime 2.50m 1e300d | xNULL: null | xInt64: intMax 9e9L
  Get prepared <double> xInt64: int long DateTime intMax 9e9L | ok: 2.5m 2m 2.5d '3' 'abc' 2.50m 1e300d | xInt32: true | xNULL: null

Q4  SELECT GREATEST(id, @p) FROM customers
 MySQL
  prepare ?    LONGLONG(21,0) -> long
  unprepared   LONGLONG(11,0) NN: int long 2m true intMax 9e9L | NEWDECIMAL(13,1) NN: 2.5m 2.5d | VAR_STRING(44,31) NN text: '3' 'abc' | VAR_STRING(104,31) text: DateTime | LONG(11,0): null | NEWDECIMAL(14,2) NN: 2.50m | DOUBLE(23,31) NN: 1e300d
  prepared     LONGLONG(21,0): int long '3' 'abc' true null intMax 9e9L | NEWDECIMAL(67,30): 2.5m 2m 2.50m | DOUBLE(23,31): 2.5d 1e300d | VAR_STRING(104,31) text: DateTime
  Get unprep   <long> ok: int long 2m true intMax 9e9L | lossy: 2.5m=2 2.5d=2 2.50m=2 | xVarChar: '3' 'abc' DateTime | xNULL: null | xDouble: 1e300d
  Get prepared <long> ok: int long 2m '3' 'abc' true intMax 9e9L | lossy: 2.5m=2 2.50m=2 | xDouble: 2.5d 1e300d | xVarChar: DateTime | xNULL: null
 MariaDB
  prepare ?    DOUBLE(17,0) -> double
  unprepared   LONG(11,0) NN: int long 2m true | NEWDECIMAL(13,1) NN: 2.5m 2.5d | DOUBLE(23,31) NN: '3' 'abc' 1e300d | DATETIME(26,6): DateTime | DOUBLE(17,0): null | LONGLONG(11,0) NN: intMax 9e9L | NEWDECIMAL(14,2) NN: 2.50m
  prepared     LONG(11,0): int true intMax | LONGLONG(21,0): long 9e9L | NEWDECIMAL(13,1): 2.5m | NEWDECIMAL(11,0): 2m | DOUBLE(23,31): 2.5d '3' 'abc' 1e300d | DATETIME(19,0): DateTime | DOUBLE(17,0): null | NEWDECIMAL(14,2): 2.50m
  Get unprep   <double> xInt32: int long 2m true | ok: 2.5m 2.5d '3' 'abc' 2.50m 1e300d | xDateTime: DateTime | xNULL: null | xInt64: intMax 9e9L
  Get prepared <double> xInt32: int true intMax | xInt64: long 9e9L | ok: 2.5m 2m 2.5d '3' 'abc' 2.50m 1e300d | xDateTime: DateTime | xNULL: null

Q5  SELECT CONCAT(name, @p) FROM customers
 MySQL
  prepare ?    MEDIUM_BLOB(263728,31) text -> string
  unprepared   VAR_STRING(408,31) text: int long 2m | VAR_STRING(416,31) text: 2.5m 2.5d | VAR_STRING(404,31) text: '3' true | VAR_STRING(412,31) text: 'abc' | VAR_STRING(504,31) text: DateTime | VAR_STRING(400,31) text: null | VAR_STRING(444,31) text: intMax 9e9L | VAR_STRING(420,31) text: 2.50m | VAR_STRING(488,31) text: 1e300d
  prepared     VAR_STRING(484,31) text: int long true intMax 9e9L | VAR_STRING(668,31) text: 2.5m 2m 2.50m | VAR_STRING(488,31) text: 2.5d 1e300d | MEDIUM_BLOB(263728,31) text: '3' 'abc' null | VAR_STRING(504,31) text: DateTime
  Get unprep   <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
 MariaDB
  prepare ?    VAR_STRING(400,39) text -> string
  unprepared   VAR_STRING(404,39) text: int long 2m '3' | VAR_STRING(416,39) text: 2.5m 2.5d | VAR_STRING(412,39) text: 'abc' | VAR_STRING(420,39) text: true 2.50m | VAR_STRING(504,39) text: DateTime | VAR_STRING(400,39) text: null | VAR_STRING(440,39) text: intMax 9e9L | VAR_STRING(424,39) text: 1e300d
  prepared     VAR_STRING(444,39) text: int intMax | VAR_STRING(484,39) text: long 9e9L | VAR_STRING(416,39) text: 2.5m true | VAR_STRING(408,39) text: 2m | VAR_STRING(492,39) text: 2.5d 1e300d | VAR_STRING(404,39) text: '3' | VAR_STRING(412,39) text: 'abc' | VAR_STRING(476,39) text: DateTime | VAR_STRING(400,39) text: null | VAR_STRING(420,39) text: 2.50m
  Get unprep   <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null

Q6  SELECT COALESCE(@p, id) FROM customers
 MySQL
  prepare ?    LONGLONG(21,0) NN -> long
  unprepared   LONGLONG(11,0) NN: int long 2m true intMax 9e9L | NEWDECIMAL(13,1) NN: 2.5m 2.5d | VAR_STRING(44,31) NN text: '3' 'abc' | VAR_STRING(104,31) NN text: DateTime | LONG(11,0) NN: null | NEWDECIMAL(14,2) NN: 2.50m | DOUBLE(23,31) NN: 1e300d
  prepared     LONGLONG(21,0) NN: int long '3' 'abc' true null intMax 9e9L | NEWDECIMAL(67,30) NN: 2.5m 2m 2.50m | DOUBLE(23,31) NN: 2.5d 1e300d | VAR_STRING(104,31) NN text: DateTime
  Get unprep   <long> ok: int long 2m true null intMax 9e9L | lossy: 2.5m=2 2.5d=2 2.50m=2 | xVarChar: '3' 'abc' DateTime | xDouble: 1e300d
  Get prepared <long> ok: int long 2m '3' 'abc' true null intMax 9e9L | lossy: 2.5m=2 2.50m=2 | xDouble: 2.5d 1e300d | xVarChar: DateTime
 MariaDB
  prepare ?    LONG(11,0) NN -> int
  unprepared   LONG(11,0) NN: int long 2m true null | NEWDECIMAL(13,1) NN: 2.5m 2.5d | VAR_STRING(44,39) NN text: '3' 'abc' | VAR_STRING(104,39) NN text: DateTime | LONGLONG(11,0) NN: intMax 9e9L | NEWDECIMAL(14,2) NN: 2.50m | DOUBLE(11,31) NN: 1e300d
  prepared     LONG(11,0) NN: int true intMax | LONGLONG(21,0) NN: long 9e9L | NEWDECIMAL(13,1) NN: 2.5m | NEWDECIMAL(11,0) NN: 2m | DOUBLE(23,31) NN: 2.5d 1e300d | VAR_STRING(44,39) NN text: '3' 'abc' null | VAR_STRING(76,39) NN text: DateTime | NEWDECIMAL(14,2) NN: 2.50m
  Get unprep   <int> ok: int long 2m true null intMax | lossy: 2.5m=2 2.5d=2 2.50m=2 | xVarChar: '3' 'abc' DateTime | overflow: 9e9L | xDouble: 1e300d
  Get prepared <int> ok: int long 2m true intMax | lossy: 2.5m=2 2.50m=2 | xDouble: 2.5d 1e300d | xVarChar: '3' 'abc' DateTime null | overflow: 9e9L
  Get unprep   <long> ok: int long 2m true null intMax 9e9L | lossy: 2.5m=2 2.5d=2 2.50m=2 | xVarChar: '3' 'abc' DateTime | xDouble: 1e300d
  Get prepared <long> ok: int long 2m true intMax 9e9L | lossy: 2.5m=2 2.50m=2 | xDouble: 2.5d 1e300d | xVarChar: '3' 'abc' DateTime null

Q7  SELECT @p AS x
 MySQL
  prepare ?    VAR_STRING(65532,31) text -> string
  unprepared   LONGLONG(2,0) NN: int long 2m | NEWDECIMAL(4,1) NN: 2.5m 2.5d | VAR_STRING(4,31) NN text: '3' | VAR_STRING(12,31) NN text: 'abc' | LONGLONG(1,0) NN: true | DATETIME(26,6): DateTime | NULL(0,0): null | LONGLONG(11,0) NN: intMax 9e9L | NEWDECIMAL(5,2) NN: 2.50m | DOUBLE(6,31) NN: 1e300d
  prepared     [My8.4] LONGLONG(21,0): int long true intMax 9e9L | NEWDECIMAL(67,30): 2.5m 2m 2.50m | DOUBLE(23,31): 2.5d 1e300d | VAR_STRING(65532,31) text: '3' 'abc' null | DATETIME(104,6) text: DateTime
  prepared     [My9.7] LONGLONG(21,0): int long true intMax 9e9L | NEWDECIMAL(67,30): 2.5m 2m 2.50m | DOUBLE(23,31): 2.5d 1e300d | VAR_STRING(65532,31) text: '3' 'abc' null | DATETIME(26,6): DateTime
  Get unprep   <string> xInt64: int long 2m true intMax 9e9L | xNewDecimal: 2.5m 2.5d 2.50m | ok: '3' 'abc' | xDateTime: DateTime | xNULL: null | xDouble: 1e300d
  Get prepared <string> xInt64: int long true intMax 9e9L | xNewDecimal: 2.5m 2m 2.50m | xDouble: 2.5d 1e300d | ok: '3' 'abc' | xDateTime: DateTime | xNULL: null
 MariaDB
  prepare ?    NULL(0,0) -> (no C# type)
  unprepared   LONG(1,0) NN: int long 2m | NEWDECIMAL(4,1) NN: 2.5m 2.5d | VAR_STRING(4,39) NN text: '3' | VAR_STRING(12,39) NN text: 'abc' | LONG(5,0) NN: true | DATETIME(26,6): DateTime | NULL(0,0): null | LONGLONG(10,0) NN: intMax 9e9L | NEWDECIMAL(5,2) NN: 2.50m | DOUBLE(6,31) NN: 1e300d
  prepared     LONG(11,0) NN: int intMax | LONGLONG(21,0) NN: long 9e9L | NEWDECIMAL(4,1) NN: 2.5m | NEWDECIMAL(2,0) NN: 2m | DOUBLE(23,31) NN: 2.5d 1e300d | VAR_STRING(4,39) NN text: '3' | VAR_STRING(12,39) NN text: 'abc' | TINY(4,0) NN: true | DATETIME(19,0) NN: DateTime | VAR_STRING(0,0): null | NEWDECIMAL(5,2) NN: 2.50m
  Get unprep   GetValue Int32: int long 2m true | Decimal: 2.5m 2.5d 2.50m | String: '3' 'abc' | DateTime(Unspecified): DateTime | DBNull: null | Int64: intMax 9e9L | Double: 1e300d
  Get prepared GetValue Int32: int intMax | Int64: long 9e9L | Decimal: 2.5m 2m 2.50m | Double: 2.5d 1e300d | String: '3' 'abc' | SByte: true | DateTime(Unspecified): DateTime | DBNull: null

Q8  SELECT CASE WHEN @p THEN 1 ELSE 0 END FROM customers
 MySQL
  prepare ?    LONGLONG(2,0) NN -> long
  unprepared   LONGLONG(2,0) NN: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  prepared     LONGLONG(2,0) NN: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get prepared <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
 MariaDB
  prepare ?    LONG(2,0) -> int
  unprepared   LONG(2,0) NN: int long 2.5m 2m 2.5d '3' 'abc' true intMax 9e9L 2.50m 1e300d | LONG(2,0): DateTime null
  prepared     LONG(2,0): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <int> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get prepared <int> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get prepared <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d

Q9  SELECT CASE WHEN @p THEN name ELSE id END FROM customers
 MySQL
  prepare ?    VAR_STRING(400,31) NN text -> string
  unprepared   VAR_STRING(400,31) NN text: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  prepared     VAR_STRING(400,31) NN text: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get prepared <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
 MariaDB
  prepare ?    VAR_STRING(400,39) text -> string
  unprepared   VAR_STRING(400,39) NN text: int long 2.5m 2m 2.5d '3' 'abc' true intMax 9e9L 2.50m 1e300d | VAR_STRING(400,39) text: DateTime null
  prepared     VAR_STRING(400,39) text: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get prepared <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d

Q10  SELECT CASE WHEN id > 1 THEN @p ELSE id END FROM customers
 MySQL
  prepare ?    LONGLONG(21,0) -> long
  unprepared   LONGLONG(11,0) NN: int long 2m true intMax 9e9L | NEWDECIMAL(13,1) NN: 2.5m 2.5d | VAR_STRING(44,31) NN text: '3' 'abc' | VAR_STRING(104,31) text: DateTime | LONG(11,0): null | NEWDECIMAL(14,2) NN: 2.50m | DOUBLE(23,31) NN: 1e300d
  prepared     LONGLONG(21,0): int long '3' 'abc' true null intMax 9e9L | NEWDECIMAL(67,30): 2.5m 2m 2.50m | DOUBLE(23,31): 2.5d 1e300d | VAR_STRING(104,31) text: DateTime
  Get unprep   <long> ok: int long 2m true intMax 9e9L | lossy: 2.5m=2 2.5d=2 2.50m=2 | xVarChar: '3' 'abc' DateTime | xNULL: null | xDouble: 1e300d
  Get prepared <long> ok: int long 2m '3' 'abc' true intMax 9e9L | lossy: 2.5m=2 2.50m=2 | xDouble: 2.5d 1e300d | xVarChar: DateTime | xNULL: null
 MariaDB
  prepare ?    LONG(11,0) -> int
  unprepared   LONG(11,0) NN: int long 2m true | NEWDECIMAL(13,1) NN: 2.5m 2.5d | VAR_STRING(44,39) NN text: '3' 'abc' | VAR_STRING(104,39) text: DateTime | LONG(11,0): null | LONGLONG(11,0) NN: intMax 9e9L | NEWDECIMAL(14,2) NN: 2.50m | DOUBLE(11,31) NN: 1e300d
  prepared     LONG(11,0): int true intMax | LONGLONG(21,0): long 9e9L | NEWDECIMAL(13,1): 2.5m | NEWDECIMAL(11,0): 2m | DOUBLE(23,31): 2.5d 1e300d | VAR_STRING(44,39) text: '3' 'abc' null | VAR_STRING(76,39) text: DateTime | NEWDECIMAL(14,2): 2.50m
  Get unprep   <int> ok: int long 2m true intMax | lossy: 2.5m=2 2.5d=2 2.50m=2 | xVarChar: '3' 'abc' DateTime | xNULL: null | overflow: 9e9L | xDouble: 1e300d
  Get prepared <int> ok: int long 2m true intMax | lossy: 2.5m=2 2.50m=2 | xDouble: 2.5d 1e300d | xVarChar: '3' 'abc' DateTime | xNULL: null | overflow: 9e9L
  Get unprep   <long> ok: int long 2m true intMax 9e9L | lossy: 2.5m=2 2.5d=2 2.50m=2 | xVarChar: '3' 'abc' DateTime | xNULL: null | xDouble: 1e300d
  Get prepared <long> ok: int long 2m true intMax 9e9L | lossy: 2.5m=2 2.50m=2 | xDouble: 2.5d 1e300d | xVarChar: '3' 'abc' DateTime | xNULL: null

C1  SELECT id * CAST(@p AS SIGNED) FROM customers
 MySQL
  prepare ?    LONGLONG(31,0) -> long
  unprepared   LONGLONG(31,0) NN: int long 2.5m 2m 2.5d '3' 'abc' true intMax 9e9L 2.50m 1e300d | LONGLONG(31,0): DateTime null
  prepared     LONGLONG(31,0): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null | row 2 error 1690: 1e300d
  Get prepared <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null | row 2 error 1690: 1e300d
 MariaDB
  prepare ?    LONGLONG(12,0) -> long
  unprepared   LONGLONG(12,0) NN: int long 2m '3' | LONGLONG(13,0) NN: 2.5m 2.5d | LONGLONG(14,0) NN: 'abc' 2.50m | LONGLONG(16,0) NN: true | LONGLONG(31,0): DateTime | LONGLONG(12,0): null | LONGLONG(21,0) NN: intMax 9e9L | LONGLONG(17,0) NN: 1e300d
  prepared     LONGLONG(21,0): int intMax | LONGLONG(31,0): long 9e9L | LONGLONG(13,0): 2.5m | LONGLONG(12,0): 2m '3' null | LONGLONG(34,0): 2.5d 1e300d | LONGLONG(14,0): 'abc' true 2.50m | LONGLONG(25,0): DateTime
  Get unprep   <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null | row 2 error 1690: 1e300d
  Get prepared <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null | row 2 error 1690: 1e300d

C2  SELECT total * CAST(@p AS DECIMAL(10,2)) FROM orders
 MySQL
  prepare ?    NEWDECIMAL(22,4) -> decimal
  unprepared   NEWDECIMAL(22,4) NN: int long 2.5m 2m 2.5d '3' 'abc' true intMax 9e9L 2.50m 1e300d | NEWDECIMAL(22,4): DateTime null
  prepared     NEWDECIMAL(22,4): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <decimal> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <decimal> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
 MariaDB
  prepare ?    NEWDECIMAL(22,4) -> decimal
  unprepared   NEWDECIMAL(22,4) NN: int long 2.5m 2m 2.5d '3' 'abc' true intMax 9e9L 2.50m 1e300d | NEWDECIMAL(22,4): DateTime null
  prepared     NEWDECIMAL(22,4): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <decimal> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <decimal> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null

C3  SELECT CAST(@p AS SIGNED) + 1
 MySQL
  prepare ?    LONGLONG(22,0) -> long
  unprepared   LONGLONG(22,0) NN: int long 2.5m 2m 2.5d '3' 'abc' true intMax 9e9L 2.50m | LONGLONG(22,0): DateTime null | error 1690: 1e300d
  prepared     LONGLONG(22,0): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m | error 1690: 1e300d
  Get unprep   <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m | xNULL: null | run failed: 1e300d
  Get prepared <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m | xNULL: null | run failed: 1e300d
 MariaDB
  prepare ?    LONG(3,0) -> int
  unprepared   LONG(3,0) NN: int long 2m '3' | LONG(4,0) NN: 2.5m 2.5d | LONG(5,0) NN: 'abc' 2.50m | LONG(7,0) NN: true | LONGLONG(22,0): DateTime | LONG(3,0): null | LONGLONG(12,0) NN: intMax 9e9L | error 1690: 1e300d
  prepared     LONGLONG(12,0): int intMax | LONGLONG(22,0): long 9e9L | LONG(4,0): 2.5m | LONG(3,0): 2m '3' null | LONGLONG(25,0): 2.5d | LONG(5,0): 'abc' true 2.50m | LONGLONG(16,0): DateTime | error 1690: 1e300d
  Get unprep   <int> ok: int long 2.5m 2m 2.5d '3' 'abc' true 2.50m | overflow: DateTime intMax 9e9L | xNULL: null | run failed: 1e300d
  Get prepared <int> ok: int long 2.5m 2m 2.5d '3' 'abc' true 2.50m | overflow: DateTime intMax 9e9L | xNULL: null | run failed: 1e300d
  Get unprep   <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m | xNULL: null | run failed: 1e300d
  Get prepared <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m | xNULL: null | run failed: 1e300d

C4  SELECT CAST(@p AS DECIMAL(10,2)) + 1
 MySQL
  prepare ?    NEWDECIMAL(13,2) -> decimal
  unprepared   NEWDECIMAL(13,2) NN: int long 2.5m 2m 2.5d '3' 'abc' true intMax 9e9L 2.50m 1e300d | NEWDECIMAL(13,2): DateTime null
  prepared     NEWDECIMAL(13,2): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <decimal> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <decimal> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
 MariaDB
  prepare ?    NEWDECIMAL(13,2) -> decimal
  unprepared   NEWDECIMAL(13,2) NN: int long 2.5m 2m 2.5d '3' 'abc' true intMax 9e9L 2.50m 1e300d | NEWDECIMAL(13,2): DateTime null
  prepared     NEWDECIMAL(13,2): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <decimal> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <decimal> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null

C5  SELECT GREATEST(id, CAST(@p AS SIGNED)) FROM customers
 MySQL
  prepare ?    LONGLONG(21,0) -> long
  unprepared   LONGLONG(21,0) NN: int long 2.5m 2m 2.5d '3' 'abc' true intMax 9e9L 2.50m 1e300d | LONGLONG(21,0): DateTime null
  prepared     LONGLONG(21,0): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
 MariaDB
  prepare ?    LONG(11,0) -> int
  unprepared   LONG(11,0) NN: int long 2.5m 2m 2.5d '3' 'abc' true 2.50m | LONGLONG(21,0): DateTime | LONG(11,0): null | LONGLONG(11,0) NN: intMax 9e9L 1e300d
  prepared     LONGLONG(11,0): int intMax | LONGLONG(21,0): long 9e9L | LONG(11,0): 2.5m 2m '3' 'abc' true null 2.50m | LONGLONG(24,0): 2.5d 1e300d | LONGLONG(15,0): DateTime
  Get unprep   <int> ok: int long 2.5m 2m 2.5d '3' 'abc' true intMax 2.50m | overflow: DateTime 9e9L 1e300d | xNULL: null
  Get prepared <int> ok: int long 2.5m 2m 2.5d '3' 'abc' true intMax 2.50m | overflow: DateTime 9e9L 1e300d | xNULL: null
  Get unprep   <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null

C6  SELECT CONCAT(name, CAST(@p AS CHAR)) FROM customers
 MySQL
  prepare ?    MEDIUM_BLOB(263728,31) text -> string
  unprepared   VAR_STRING(408,31) text: int long 2m | VAR_STRING(416,31) text: 2.5m 2.5d | VAR_STRING(404,31) text: '3' true | VAR_STRING(412,31) text: 'abc' | VAR_STRING(504,31) text: DateTime | VAR_STRING(400,31) text: null | VAR_STRING(444,31) text: intMax 9e9L | VAR_STRING(420,31) text: 2.50m | VAR_STRING(488,31) text: 1e300d
  prepared     MEDIUM_BLOB(263728,31) text: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared [My8.4] <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null; DateTime read "Ada2026-01-02 03:04:05"
  Get prepared [My9.7] <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null; DateTime read "Ada2026-01-02 03:04:05.0000000000000000000000000000000"
 MariaDB
  prepare ?    VAR_STRING(400,39) text -> string
  unprepared   VAR_STRING(404,39) text: int long 2m '3' | VAR_STRING(416,39) text: 2.5m 2.5d | VAR_STRING(412,39) text: 'abc' | VAR_STRING(420,39) text: true 2.50m | VAR_STRING(504,39) text: DateTime | VAR_STRING(400,39) text: null | VAR_STRING(440,39) text: intMax 9e9L | VAR_STRING(424,39) text: 1e300d
  prepared     VAR_STRING(444,39) text: int intMax | VAR_STRING(484,39) text: long 9e9L | VAR_STRING(416,39) text: 2.5m true | VAR_STRING(408,39) text: 2m | VAR_STRING(492,39) text: 2.5d 1e300d | VAR_STRING(404,39) text: '3' | VAR_STRING(412,39) text: 'abc' | VAR_STRING(476,39) text: DateTime | VAR_STRING(400,39) text: null | VAR_STRING(420,39) text: 2.50m
  Get unprep   <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null

C7  SELECT COALESCE(CAST(@p AS SIGNED), id) FROM customers
 MySQL
  prepare ?    LONGLONG(21,0) NN -> long
  unprepared   LONGLONG(21,0) NN: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  prepared     LONGLONG(21,0) NN: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get prepared <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
 MariaDB
  prepare ?    LONG(11,0) NN -> int
  unprepared   LONG(11,0) NN: int long 2.5m 2m 2.5d '3' 'abc' true null 2.50m | LONGLONG(21,0) NN: DateTime | LONGLONG(11,0) NN: intMax 9e9L 1e300d
  prepared     LONGLONG(11,0) NN: int intMax | LONGLONG(21,0) NN: long 9e9L | LONG(11,0) NN: 2.5m 2m '3' 'abc' true null 2.50m | LONGLONG(24,0) NN: 2.5d 1e300d | LONGLONG(15,0) NN: DateTime
  Get unprep   <int> ok: int long 2.5m 2m 2.5d '3' 'abc' true null intMax 2.50m | overflow: DateTime 9e9L 1e300d
  Get prepared <int> ok: int long 2.5m 2m 2.5d '3' 'abc' true null intMax 2.50m | overflow: DateTime 9e9L 1e300d
  Get unprep   <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get prepared <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d

C8  SELECT CAST(@p AS SIGNED) AS x
 MySQL
  prepare ?    LONGLONG(21,0) -> long
  unprepared   LONGLONG(21,0) NN: int long 2.5m 2m 2.5d '3' 'abc' true intMax 9e9L 2.50m 1e300d | LONGLONG(21,0): DateTime null
  prepared     LONGLONG(21,0): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
 MariaDB
  prepare ?    LONG(2,0) -> int
  unprepared   LONG(2,0) NN: int long 2m '3' | LONG(4,0) NN: 2.5m 2.5d | LONG(3,0) NN: 'abc' | LONG(5,0) NN: true 2.50m | LONGLONG(21,0): DateTime | LONG(2,0): null | LONGLONG(10,0) NN: intMax 9e9L | LONGLONG(20,0) NN: 1e300d
  prepared     LONGLONG(11,0): int intMax | LONGLONG(21,0): long 9e9L | LONG(4,0): 2.5m true | LONG(2,0): 2m '3' null | LONGLONG(20,0): 2.5d 1e300d | LONG(3,0): 'abc' | LONGLONG(19,0): DateTime | LONG(5,0): 2.50m
  Get unprep   <int> ok: int long 2.5m 2m 2.5d '3' 'abc' true intMax 2.50m | overflow: DateTime 9e9L 1e300d | xNULL: null
  Get prepared <int> ok: int long 2.5m 2m 2.5d '3' 'abc' true intMax 2.50m | overflow: DateTime 9e9L 1e300d | xNULL: null
  Get unprep   <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null

C9  SELECT CAST(@p AS CHAR) AS x
 MySQL
  prepare ?    VAR_STRING(65532,31) text -> string
  unprepared   VAR_STRING(8,31) text: int long 2m | VAR_STRING(16,31) text: 2.5m 2.5d | VAR_STRING(4,31) text: '3' true | VAR_STRING(12,31) text: 'abc' | VAR_STRING(104,31) text: DateTime | VAR_STRING(0,31) text: null | VAR_STRING(44,31) text: intMax 9e9L | VAR_STRING(20,31) text: 2.50m | VAR_STRING(88,31) text: 1e300d
  prepared     VAR_STRING(65532,31) text: int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared [My8.4] <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null; DateTime read "2026-01-02 03:04:05"
  Get prepared [My9.7] <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null; DateTime read "2026-01-02 03:04:05.0000000000000000000000000000000"
 MariaDB
  prepare ?    VAR_STRING(0,0) text -> string
  unprepared   VAR_STRING(4,0) text: int long 2m '3' | VAR_STRING(16,0) text: 2.5m 2.5d | VAR_STRING(12,0) text: 'abc' | VAR_STRING(20,0) text: true 2.50m | VAR_STRING(104,0) text: DateTime | VAR_STRING(0,0) text: null | VAR_STRING(40,0) text: intMax 9e9L | VAR_STRING(24,0) text: 1e300d
  prepared     VAR_STRING(44,0) text: int intMax | VAR_STRING(84,0) text: long 9e9L | VAR_STRING(16,0) text: 2.5m true | VAR_STRING(8,0) text: 2m | VAR_STRING(92,0) text: 2.5d 1e300d | VAR_STRING(4,0) text: '3' | VAR_STRING(12,0) text: 'abc' | VAR_STRING(76,0) text: DateTime | VAR_STRING(0,0) text: null | VAR_STRING(20,0) text: 2.50m
  Get unprep   <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <string> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null

C10  SELECT CAST(@p AS DOUBLE) AS x
 MySQL
  prepare ?    DOUBLE(23,31) -> double
  unprepared   DOUBLE(23,31) NN: int long 2.5m 2m 2.5d '3' 'abc' true intMax 9e9L 2.50m 1e300d | DOUBLE(23,31): DateTime null
  prepared     DOUBLE(23,31): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <double> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <double> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
 MariaDB
  prepare ?    DOUBLE(22,31) -> double
  unprepared   DOUBLE(22,31): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  prepared     DOUBLE(22,31): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <double> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <double> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null

C11  SELECT CAST(@p AS DATETIME) AS x
 MySQL
  prepare ?    DATETIME(19,0) -> DateTime
  unprepared   DATETIME(19,0): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  prepared     DATETIME(19,0): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <DateTime> xNULL: int long 2.5m 2m 2.5d '3' 'abc' true null intMax 9e9L 2.50m 1e300d | ok: DateTime
  Get prepared <DateTime> xNULL: int long 2.5m 2m 2.5d '3' 'abc' true null intMax 9e9L 2.50m 1e300d | ok: DateTime
 MariaDB
  prepare ?    DATETIME(19,0) -> DateTime
  unprepared   DATETIME(19,0): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  prepared     DATETIME(19,0): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <DateTime> xNULL: int long 2.5m 2m 2.5d '3' 'abc' true null intMax 9e9L 2.50m 1e300d | ok: DateTime
  Get prepared <DateTime> xNULL: int long 2.5m 2m 2.5d '3' 'abc' true null intMax 9e9L 2.50m 1e300d | ok: DateTime

C12  SELECT CASE WHEN id > 1 THEN CAST(@p AS SIGNED) ELSE id END FROM customers
 MySQL
  prepare ?    LONGLONG(21,0) -> long
  unprepared   LONGLONG(21,0) NN: int long 2.5m 2m 2.5d '3' 'abc' true intMax 9e9L 2.50m 1e300d | LONGLONG(21,0): DateTime null
  prepared     LONGLONG(21,0): int long 2.5m 2m 2.5d '3' 'abc' true DateTime null intMax 9e9L 2.50m 1e300d
  Get unprep   <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
 MariaDB
  prepare ?    LONG(11,0) -> int
  unprepared   LONG(11,0) NN: int long 2.5m 2m 2.5d '3' 'abc' true 2.50m | LONGLONG(21,0): DateTime | LONG(11,0): null | LONGLONG(11,0) NN: intMax 9e9L 1e300d
  prepared     LONGLONG(11,0): int intMax | LONGLONG(21,0): long 9e9L | LONG(11,0): 2.5m 2m '3' 'abc' true null 2.50m | LONGLONG(24,0): 2.5d 1e300d | LONGLONG(15,0): DateTime
  Get unprep   <int> ok: int long 2.5m 2m 2.5d '3' 'abc' true intMax 2.50m | overflow: DateTime 9e9L 1e300d | xNULL: null
  Get prepared <int> ok: int long 2.5m 2m 2.5d '3' 'abc' true intMax 2.50m | overflow: DateTime 9e9L 1e300d | xNULL: null
  Get unprep   <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
  Get prepared <long> ok: int long 2.5m 2m 2.5d '3' 'abc' true DateTime intMax 9e9L 2.50m 1e300d | xNULL: null
```

**Held.**  The prepare's type and the run's differ, on the pins as the review measured: MariaDB types `id * ?` `DOUBLE` and runs it unprepared `LONGLONG` for an `int` and `NEWDECIMAL` for 2.5m; MySQL types it `LONGLONG` and runs it unprepared `NEWDECIMAL` for 2.5m.  New: MySQL also runs it `DOUBLE` for any `string` and `NEWDECIMAL(32,6)` for a `DateTime`; `@p AS x` is `VAR_STRING` at MySQL's prepare and `NULL` at MariaDB's; MariaDB's `@p + 1` and `GREATEST(id, @p)` run unprepared `LONG` or `LONGLONG` by the literal's digits (`7` against `2147483647`); and an unprepared run of a non-null value mostly carries `NOT_NULL`, which the prepare with `?` does not, but for `COALESCE` (Q6, C7) on both engines and MySQL's Q8 and Q9, where the parameter is only a condition.  The prepare with `?` gives a C# type that `GetFieldValue<T>` reads from every run only for Q5 (`CONCAT`, a text type throughout: MySQL's prepare `MEDIUM_BLOB`, its runs mostly `VAR_STRING`), Q8 and Q9 (the parameter only a condition), Q2 (`total * @p`: MySQL's `decimal` reads every run but 1e300's, which overflows a `decimal`, and MariaDB's `double` reads every run, an unprepared `DateTime`'s to a `double`'s precision), and the casts but MariaDB's `AS SIGNED`.  Elsewhere `GetFieldValue<T>` for the prepare's type throws `InvalidCastException` for many runs (`double` from `LONGLONG` or `LONG`, `long` from `DOUBLE` or `VAR_STRING`, `string` from any number), reads a `long` or an `int` from a `NEWDECIMAL` by cutting the fraction (3.5 as 3), and throws `OverflowException` for an `int` from a `LONGLONG` past its range (MariaDB's Q6 and Q10 with 9000000000).  The two drivers agree.  This is the table 2-5 decides from; nothing in it changes a unit of phase 3 by itself.

#### Which ways of describing such a column these measurements leave open

The four ways of the outline's open decision 1 and 2-5's brief, each with what the table says of it.  This unit recommends none; 2-5's spec chooses, with the owner (decision 12).

- **Describe from a prepare with literals of the parameters' types.**  A prepare of the text with the driver's literal gives the unprepared run's column exactly, on both engines.  The literal is the value's, not the type's: a `decimal` gives `LONGLONG` for 2m and `NEWDECIMAL(14,1)` or `(15,2)` for 2.5m or 2.50m (Q1); a `double` gives `NEWDECIMAL` for 2.5 and `DOUBLE` for 1e300; a null gives `DOUBLE`, `NULL` or `LONG` where a value gives `LONGLONG` (Q1, Q7, MySQL's Q10); and on MariaDB an `int` gives `LONG` for 7 and `LONGLONG` for `int.MaxValue` (Q3).  So one literal per C# type gives the run's type for every value only where the type does not move with the value.
- **Run such queries prepared.**  The prepared run's column is not the prepare's either.  MySQL's keeps the prepare's type for a `string` or a null (the string converted to it: `'abc'` as 0 in Q1) and for an `int`, `long` or `bool` where the prepare's type is a number, and gives `NEWDECIMAL(67,30)` for a `decimal`, `DOUBLE` for a `double`, a type of its own for a `DateTime`, and `LONGLONG` for an `int` in Q7, whose prepare is `VAR_STRING`.  MariaDB's execute returns columns typed from the bound value (`LONG`, `LONGLONG`, `NEWDECIMAL`, `DOUBLE`, `TINY` for a `bool`), and the driver replaces the prepared statement's columns with them; its prepare's `DOUBLE` (Q1 to Q4) matches only the runs of a `double`, a `string` or a null, and its `NULL` (Q7) none.  Running prepared also changes how a batch of the same text runs ([A batch that runs prepared unasked](#a-batch-that-runs-prepared-unasked)).
- **Require a cast around the parameter.**  `CAST(@p AS DECIMAL(10,2))`, `AS DOUBLE` and `AS DATETIME` give one type at the prepare, unprepared and prepared, for every value, on both engines, and `AS CHAR` a text type whose length moves (MySQL's `CONCAT(name, CAST(@p AS CHAR))`: `MEDIUM_BLOB` at the prepare and prepared, `VAR_STRING` unprepared); `NOT_NULL`, where set, only for a non-null value.  `CAST(@p AS SIGNED)` does on MySQL (`LONGLONG`), not on MariaDB, where it is `LONG` or `LONGLONG` by the value's digits, so `GetFieldValue<int>` overflows past `int`'s range (`int.MaxValue + 1` in C3, 9000000000, a `DateTime` as 20260102030405), and `GetFieldValue<long>` reads every value that runs.  A value whose product or sum passes `BIGINT`'s range fails the run at that row with 1690, prepared or not, on both engines: 1e300, cast to `BIGINT`'s largest, in `CAST(@p AS SIGNED) + 1` (C3) and on the second row of `id * CAST(@p AS SIGNED)` (C1), whose first row reads.
- **Keep the refusal.**  Of the ten texts without a cast, three keep one C# type at the prepare and in every run on both engines: Q8 and Q9, where the parameter is only a condition, and Q5, `CONCAT`, a text type throughout; and Q2's prepare gives a type that reads every run but 1e300's on MySQL, though the runs' types differ.  A refusal of every column computed from a parameter also refuses those.  For the other six (Q1, Q3, Q4, Q6, Q7, Q10) the prepare's type throws `InvalidCastException` on some value's run, on both engines, but for MariaDB's Q7, whose prepare gives `NULL` and so no type.

### Decisions the findings confirm or overturn

Against the outline's decisions, "My calls", "Limits the manual states" and "Open decisions", and the briefs that quote them.

- **`DECIMAL` is `decimal`, with an override to `MySqlDecimal`** ("My calls"; "Limits the manual states"): **confirmed with a difference.**  `MySqlDecimal` keeps every digit and an override to `string` never reads, so `MySqlDecimal` is the only override; but a wide value does not only overflow `decimal` (`FormatException`): one in range with more significant digits than `decimal` holds is rounded with no error ([Wide decimals](#wide-decimals), [The review's reads, again](#the-reviews-reads-again)).
- **`TINYINT(1)` is `bool`** ("Limits the manual states"): **confirmed.**  `GetFieldValue<bool>` reads it under either `TreatTinyAsBoolean`; an override to `sbyte` reads 2 as 1 under the default ([Booleans and GUIDs](#booleans-and-guids)).  `BIT(n)` is `ulong`, as the same limit says: **confirmed** ([Reads](#reads)).
- **`CHAR(36)` is `Guid`** (decision 11): **confirmed.**  `GetFieldValue<Guid>` reads it under every `GuidFormat` and `OldGuids`, every string reader throws under the default, and the limit's pairing holds: under `GuidFormat=None` the string readers read the column's text ([Booleans and GUIDs](#booleans-and-guids), [The review's reads, again](#the-reviews-reads-again)).  MariaDB's `UUID` column and `UUID()` expression as `Guid`, and `INET4` and `INET6` as `string` ("Limits the manual states"): **confirmed** as read ([Reads](#reads)); a `Guid` bound into `UUID` under three binary settings is stored changed (the next item).
- **`BINARY(16)` depends on the connection string's `GuidFormat`** ("Limits the manual states"): **confirmed with a difference.**  Read as `byte[]` it throws under four settings, not the two the review named, and read as `Guid` gives three values by setting; on drivers before 3.0.0 `VARBINARY(16)` does the same ([Booleans and GUIDs](#booleans-and-guids), [The floor](#the-floor)).  A `Guid` parameter into it is refused under the default `GuidFormat` and the text formats (1406) and stored under each of the four binary settings, in that setting's byte order; each of those refuses a `Guid` into `CHAR(36)` (1366) unless its bytes are valid UTF-8, when it stores 16 characters that no longer read as a `Guid`.  Three of them, `TimeSwapBinary16`, `LittleEndianBinary16` and `OldGuids=true`, store a `Guid` into MariaDB's `UUID` as a different UUID with no error ([Binding](#binding)).
- **`TIME` is `TimeSpan`** ("Limits the manual states"): **confirmed.**  `TimeSpan` reads the whole ±838-hour range; `TimeOnly` throws `ArgumentOutOfRangeException` outside a day ([`TIME` beyond a day](#time-beyond-a-day)).
- **The list limit of 65,535** (1-1b's provisional `ListWriter.LimitOf`; 3-2's brief): **overturned as the driver's limit, as 3-2's brief already says.**  65,535 is a prepared statement's limit (1390 at 65,536); unprepared, 300,000 parameters ran on every server, and the bound is `max_allowed_packet` ([Neutral emitted text (G18)](#neutral-emitted-text-g18), [Batch size](#batch-size)).  65,535 stays safe.  The 64-character limit on names, which `ListNames` and 1-1b use: **overturned** for aliases and parameter names, **confirmed** for the names of objects ([Names](#names)).
- **A method that runs its own transaction restores the session's isolation level, and runs at the session's level when none is given** ("Limits the manual states"; 3-3): **confirmed**, as a need.  The driver restores nothing: it sends `set session transaction isolation level` for every `BeginTransaction`, no level included (REPEATABLE READ), and the session keeps that level after a commit or a rollback on the same connection; only a pooled reopen under the default `ConnectionReset` resets it.  So reading, passing and restoring the session's level is the method's own work ([Isolation](#isolation), [The session after a transaction](#the-session-after-a-transaction)).
- **A zero date throws at read unless the connection string converts it** ("Limits the manual states"): **confirmed with a difference.**  Only `ConvertZeroDateTime=true` makes `DateOnly` and `DateTime` read (as `0001-01-01`); under `AllowZeroDateTime=true` they still throw, and only `MySqlDateTime` reads.  MySQL reads a zero date stored under a looser mode the same way ([Zero dates](#zero-dates)).
- **An `Instant` over `TIMESTAMP` is right only when the session's time zone is UTC** ("Limits the manual states"; open decision 9): **confirmed**, on every image and both drivers, prepared or not; a `DateTimeOffset` parameter does not avoid it, and inside a gap of the session's zone the write fails (1292).  Open decision 9 stays the owner's; the findings add that a `DateTime` of `Kind` `Local` is stored off by the client's offset even in a UTC session ([`TIMESTAMP` and time zones](#timestamp-and-time-zones)).
- **For SRID 4326, a point's X is longitude on MySQL as NetTopologySuite reads it; MariaDB stores as given** ("Limits the manual states"): **confirmed**, through the raw bytes both ways.  The differences that bear on 3-7: an empty point is stored as NaN, NaN on both engines, shown as `POINT(0 0)` by MariaDB's functions and refused by MySQL's; MySQL refuses a SRID that is not the column's (3643) and MariaDB keeps it ([Spatial](#spatial), [Spatial axis order and edge cases](#spatial-axis-order-and-edge-cases)).
- **A row count may count matched rows, by `UseAffectedRows`** ("Limits the manual states"; 3-3): **confirmed with a difference.**  An `UPDATE` counts matched rows under the default and changed rows under the option, but an upsert's updated row and a `REPLACE` count 2 under either, so a row count is not "the rows inserted, updated or deleted" on either setting ([Rows affected](#rows-affected)).
- **A failed collection method stops at its first error** ("Limits the manual states"): **confirmed with a difference.**  An unprepared batch stops at its first error, but after the session has prepared the batch's text, even without executing it, the batch sends its items one by one and goes on ([`DbBatch`](#dbbatch), [A batch that runs prepared unasked](#a-batch-that-runs-prepared-unasked)).  The review's claim that such a batch runs prepared **did not hold**; it runs as text.
- **Which item of a collection method failed** (open decision 7): its premise **confirmed**: for statements that return no rows nothing the driver returns names the item, prepared or not.  Its first choice, a marker result after each item, **measured to work** unprepared on all four and both drivers; prepared, the markers interleave with empty results ([`DbBatch`](#dbbatch)).
- **A list or a batch past `max_allowed_packet` fails with a broken connection, not a clean error** ("Limits the manual states"; 3-4): **confirmed with a difference.**  It fails in one of five ways at random, sometimes with 1153 and the connection's `State` still `Open` until its next command fails; nothing of it is written, and the bound counts the whole text of an unprepared batch ([Batch size](#batch-size)).
- **A file with a `-- variable:` marker needs `AllowUserVariables=true` at run time** ("Limits the manual states"): **confirmed**; a parameter of the variable's name takes its place with no error ([User variables at run time](#user-variables-at-run-time)).
- **A result column computed from a parameter is refused for now** (decision 12; open decision 1): its reason is **confirmed**: the prepare's type and the run's differ on both engines.  The choices stay open ([A column computed from a parameter](#a-column-computed-from-a-parameter)).
- **The generator's driver floor is the oldest `MySqlConnector` 2.x on which the whole type map reads on `net8.0`** ("My calls"), and "`MySqlConnector` has a lowest version" ("Limits the manual states"): **confirmed**: the floor is a 2.x, 2.5.0, proposed with no probe column ([The floor](#the-floor)).  `MySql.Data` refused ("My calls"): **confirmed**, not measured again ([`MySql.Data`](#mysqldata)).

### What changes

Each finding that did not hold or held with a difference, and each new finding a unit must act on, with the unit whose text it changes.  This pull request edits the briefs of `phase-3-generator.md`, 1-2's spec, 2-5's brief and the outline's open decisions 1, 7 and 9 to match.  The owner accepted the refined limits on 2026-12-04, so this pull request edits "Limits the manual states" too, but for the floor's number, which waits for the owner's acceptance of the floor, as "My calls" does.

- **The floor: 2.5.0 proposed, with no probe column** ([The floor](#the-floor)).  Changes **3-5** (the floor's number and the releases below it) and **3-1a** (no driver column on that floor), whose briefs this pull request edits, and **1-2**'s "Not built" list.  **5-9** names its projects for the floor the owner accepts, and the outline's "My calls" and limit take the number then.
- **Reads: `DATE`'s runtime type is `DateTime`; a `NULL` throws from every `GetFieldValue<T>`** ([Reads](#reads)).  Changes **3-1a**'s tests only.
- **Booleans and GUIDs: an override of `TINYINT(1)` to `sbyte` reads 2 as 1; `BINARY(16)` throws as `byte[]` under four settings; 2.5.0's `VARBINARY(16)`** ([Booleans and GUIDs](#booleans-and-guids), [The review's reads, again](#the-reviews-reads-again)).  Changes **3-8** and the **outline**'s limit; confirms **1-2**'s `char(36)` row.
- **Wide decimals: a value in range with more than 28 significant digits is rounded with no error** ([Wide decimals](#wide-decimals)).  Changes **3-8** and the **outline**'s limit.
- **Zero dates: only `ConvertZeroDateTime=true` makes the map's types read** ([Zero dates](#zero-dates)).  Changes **3-8** and the **outline**'s limit.
- **Binding: by value alone binds every type; `MySqlDbType` buys nothing and, prepared, breaks a `NULL` of `JSON` or `Bit`; a `Guid` into `BINARY(16)` is refused under the default string, and stored under each binary `GuidFormat`, three of which store a `Guid` into MariaDB's `UUID` as a different UUID; NaN cannot be sent** ([Binding](#binding), [The literal the driver writes](#the-literal-the-driver-writes), [`VECTOR`](#vector)).  Did not hold.  Changes **3-2**, **3-1a**'s and **3-8**'s word on `UUID`, and the **outline**'s limits; **1-2**'s by-value binder stands.
- **`DateTime` and `DateTimeOffset` parameters** ([Binding](#binding), [`TIMESTAMP` and time zones](#timestamp-and-time-zones)).  New.  Changes **3-6** and the **outline**'s limits.
- **Neutral emitted text: prepared, any parameter in a MySQL `GROUP BY` expression fails; 65,535 is a prepared statement's limit** ([Neutral emitted text (G18)](#neutral-emitted-text-g18)).  Changes **3-2**.
- **Names: 64 characters bound the names of objects, not aliases or parameters** ([Names](#names)).  Did not hold.  Changes **3-2**; **1-1b**'s rows are marked provisional and need no edit.
- **User variables: a parameter of the variable's name takes its place silently** ([User variables at run time](#user-variables-at-run-time)).  Changes **3-2** and the **outline**'s limit.
- **Rows affected: an upsert's updated row and `REPLACE` count 2 under either setting** ([Rows affected](#rows-affected)).  Changes **3-3** and the **outline**'s limit.
- **Cancellation and timeouts: what each way throws; the connection and transaction stay usable** ([Cancellation and timeouts](#cancellation-and-timeouts)).  New.  Changes **3-3**.
- **After an error: a deadlock (1213), and a lock-wait timeout (1205) under `innodb_rollback_on_timeout` ON, end the transaction without `MySqlTransaction` knowing** ([After an error](#after-an-error)).  New.  Changes **3-3**.
- **Isolation: `tx_isolation` is on every MariaDB; `innodb_snapshot_isolation` is ON from 11.8** ([Isolation](#isolation)).  Changes **3-3**, which measures the setting's effect on the family's transactions (the owner's decision of 2026-12-04).
- **A column with no alias: a parameter's literal is part of the name** ([A column with no alias](#a-column-with-no-alias)).  Changes **3-8**.
- **Reading a C# enum** ([Reading a C# enum](#reading-a-c-enum)).  New.  Changes **3-8**.
- **`TIME` beyond a day** ([`TIME` beyond a day](#time-beyond-a-day)).  Held; settles 3-6's wording.  Changes **3-6**.
- **`DbBatch`: the failed item is never named for statements that return no rows; a marker result after each item finds it, unprepared** ([`DbBatch`](#dbbatch)).  Held, with a new finding.  Changes **3-4** and the **outline**'s open decision 7.
- **A batch that runs prepared unasked: it runs item by item as text, not prepared** ([A batch that runs prepared unasked](#a-batch-that-runs-prepared-unasked)).  Held with a difference.  Changes **3-4**, the **outline**'s limit and open decision 1.
- **Batch size: five failures at random; after 1153 the connection still says `Open`; the whole unprepared batch counts** ([Batch size](#batch-size)).  Held with a difference.  Changes **3-4** and the **outline**'s limit.
- **Spatial: SRID checks and the column attribute differ by engine** ([Spatial](#spatial)).  Held with a difference.  Changes **3-7**.
- **Spatial axis order and edge cases: an empty point is NaN, NaN; MySQL stores an out-of-range latitude bound as bytes** ([Spatial axis order and edge cases](#spatial-axis-order-and-edge-cases)).  Held with a difference.  Changes **3-7**.
- **A column computed from a parameter: the table** ([A column computed from a parameter](#a-column-computed-from-a-parameter)).  Held.  Changes **2-5**'s brief and the **outline**'s open decision 1 (no choice made).
- **Not acted on, for the record.**  A prepared batch's failing `RETURNING` item lets the later items run, where unprepared they do not ([`DbBatch`](#dbbatch)): generated code never prepares a batch, so no unit changes.  JSON and `VECTOR` reads, the session after a transaction and the review's other reads held as the briefs already say.

## Part 4: The harness

**Measured on 2026-12-04** by 1-3a, on the machine of the head, through the harness's own containers: a throwaway .NET 10 console program, not kept, that subclassed `MySqlContainer` and `MariaDbContainer` with `MySqlConnector` 3.0.0's factory and one database, `probe`, and started each of the six pinned images in turn through Testcontainers 4.17.0.  For MySQL it then started the same image through `MySqlBuilder` alone, as `root` and without the harness's option.

### Starting a server

Each image started under the module's own wait, as `root`; the time is from the start of `InitializeAsync` to its end, pull excluded (the images were present), the database `probe` created by `CREATE DATABASE`.  Then `ImageProblems`, a `MySqlConnection` on the container's string with no key added, its `ServerVersion`, and `VERSION()`, `DATABASE()`, `CURRENT_USER()`, `@@log_bin`, `@@log_bin_trust_function_creators`, `@@have_ssl` and the session's `Ssl_cipher`.

```text
          ready    Version (VERSION())          Major Minor  ImageProblems  ServerVersion
My8.4     13.0 s   8.4.13                        8     4     none           8.4.13
My9.7     11.5 s   9.7.4                         9     7     none           9.7.4
Ma10.11   5.6 s    10.11.20-MariaDB-ubu2204     10    11     none           5.5.5-10.11.20-MariaDB-ubu2204
Ma11.4    6.5 s    11.4.14-MariaDB-ubu2404      11     4     none           11.4.14-MariaDB-ubu2404
Ma11.8    4.4 s    11.8.10-MariaDB-ubu2404      11     8     none           11.8.10-MariaDB-ubu2404
Ma12.3    5.4 s    12.3.4-MariaDB-ubu2404       12     3     none           12.3.4-MariaDB-ubu2404
the container's string: Server, Port, User ID, Password, Database; opens with the driver's defaults on all six
DATABASE(): probe; CURRENT_USER(): root@% (all six)
TLS: My8.4, My9.7, Ma11.4, Ma11.8, Ma12.3 negotiate a cipher; Ma10.11 have_ssl=DISABLED, none
```

A second start of the MariaDB images gave 6.9, 8.5, 4.3 and 5.4 s: a start varies by a few seconds.

### The server's settings under the modules

`@@character_set_server`, `@@collation_server`, `@@sql_mode`, `@@skip_name_resolve` and the default collation of the database the harness created, read through the harness's containers, first with each module's own settings, then with MariaDB's container given `--defaults-file=/etc/mysql/mariadb.cnf`.  Found by the branch review of 1-3a.

```text
MariaDB, the module alone: it writes a [client] file over /etc/mysql/my.cnf, the server's main file in these images
  Ma10.11   latin1 latin1_swedish_ci, skip_name_resolve 0; the created database latin1_swedish_ci
  Ma11.4    latin1 latin1_swedish_ci, skip_name_resolve 0 (the review's run)
  Ma11.8, Ma12.3   utf8mb4 utf8mb4_uca1400_ai_ci, skip_name_resolve 0
MariaDB, --defaults-file=/etc/mysql/mariadb.cnf, which my.cnf points to under docker run
  Ma10.11   utf8mb4 utf8mb4_general_ci        skip_name_resolve 1   TLS none (have_ssl DISABLED)
  Ma11.4    utf8mb4 utf8mb4_uca1400_ai_ci     skip_name_resolve 1   TLS ECDHE-RSA-AES256-GCM-SHA384
  Ma11.8    utf8mb4 utf8mb4_uca1400_ai_ci     skip_name_resolve 1   the same
  Ma12.3    utf8mb4 utf8mb4_uca1400_ai_ci     skip_name_resolve 1   the same
  sql_mode  STRICT_TRANS_TABLES,ERROR_FOR_DIVISION_BY_ZERO,NO_AUTO_CREATE_USER,NO_ENGINE_SUBSTITUTION (all four)
  ready in 3.3, 4.3, 4.3 and 6.3 s; ImageProblems none
MySQL, the harness's container (its my.cnf is /etc/my.cnf, which the module does not write)
  My8.4, My9.7   utf8mb4 utf8mb4_0900_ai_ci, skip_name_resolve 1, log_bin 1,
                 log_bin_trust_function_creators 1; the created database utf8mb4_0900_ai_ci
  sql_mode  ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION
```

**New.**  With the option, each server's character set, collation and `sql_mode` are those [Open](#open) measured through `docker run`, so the harness keeps the image's settings; without it MariaDB 10.11 and 11.4 do not.  `MariaDbContainer` gives the option.

**Held.**  Each module takes `root` and an image; the harness's lock file holds the four modules and their core and no driver; each image is ready under the module's wait; `VERSION()` is the registry's text on each, so `ImageProblems` is empty; no connection string needs `AllowPublicKeyRetrieval`, as [Setup](#setup) found through `docker run`.

### MySQL's hotfix

**Measured on 2026-12-05** by 1-3b, found by its branch review: `SELECT VERSION(), @@version_with_update` on each MySQL image, started by `docker run` with nothing but an empty root password.

```text
mysql:8.4.13.1   VERSION() 8.4.13   @@version_with_update 8.4.13.1
mysql:9.7.4.1    VERSION() 9.7.4    @@version_with_update 9.7.4.1
```

**New.**  `@@version_with_update` names the hotfix part as the tag does, where `VERSION()` and the handshake leave it out.  `EngineImage.MySql.VersionSql` reads it, and the registry records `8.4.13.1` and `9.7.4.1`, so the image check holds a MySQL server to its hotfix (owner's decision on 1-3b's R2-F3).  The table of [Starting a server](#starting-a-server) shows `VERSION()`, as 1-3a read it.

### `CREATE FUNCTION` with no characteristic

`CREATE FUNCTION f_probe() RETURNS INT RETURN 1` as `root`, on the harness's container and, for MySQL, on the module's container without the option.

```text
My8.4, My9.7   log_bin=1
  harness's container, --log-bin-trust-function-creators=1   log_bin_trust_function_creators=1   ok
  the module's alone                                           1418/HY000 BinLogUnsafeRoutine
Ma (all four)  log_bin=0, log_bin_trust_function_creators=0   ok
```

**Held.**  The option, given as a server option, is what lets a script create a function on MySQL; MariaDB needs none.

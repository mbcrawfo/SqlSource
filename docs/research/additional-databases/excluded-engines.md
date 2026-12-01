# Excluded engines

BigQuery and Snowflake were held to the same testing gate as the other engines of this research and both failed it, so neither was studied further.  The gate asks that a describer can be tested as PostgreSQL's and SQL Server's are: against the real engine at a pinned version, free, in a Docker image or in process, on Linux CI and on macOS arm64, and answering the questions a describer asks.  Both are services that update continuously, so no version of either can be pinned, and no free local stand-in answers as the service does.  This page records what was tried, what each service offers a describer as read in its documentation and driver sources, and what would have to change for either to be reconsidered, so that a later attempt starts from here.

The research is of 2026-11-29, on macOS arm64 with Docker 29.8.2 and the .NET SDK 11.0.100, the probes targeting `net11.0` (the repository itself builds with the SDK 10.0.401).  No cloud account of either service was used: everything said of the real services is read in documentation, driver sources and drivers' integration tests, and is marked so.  The probe programs were throwaway and are not kept; this page gives the queries and the answers.

| Engine | Candidate | Version tested | How |
|----|----|----|----|
| BigQuery | `ghcr.io/goccy/bigquery-emulator` | `0.8.1`, digest `sha256:f4e428d265a93dc5ce36c294e1c584c7c9b384117d47ab8ddbb63d8d50b7f393` | Run, through REST and through `Google.Cloud.BigQuery.V2` 3.12.0 |
| BigQuery | `ghcr.io/permutive-engineering/bigquery-emulator` | `v0.12.4`, digest `sha256:74d109531c50b7d4a9635e60e0977ad3e264c48bf5293f86b019af297c02b8f1` | Run, through REST and through `Google.Cloud.BigQuery.V2` 3.12.0 |
| BigQuery | `jjviscomi/bqemulator` | 1.4.0 | Source read, not run |
| Snowflake | `localstack/snowflake` | `2026.8.0` | Tags read and image pulled, never started |
| Snowflake | `ghcr.io/tekumara/fakesnow` | `0.13.1`, digest `sha256:acfab5141c39d6543254297c484fefdd4b6e400aa3e28eb628a18fbd219d6cf4` | Run, through `Snowflake.Data` 6.5.0 and raw REST |
| Snowflake | `ghcr.io/nnnkkk7/snowflake-emulator` | `0.0.9` | Run briefly, through `Snowflake.Data` 6.5.0 |

Neither dialect is read correctly by any delivered dialect today, as [D-0001](../../deferred/D-0001-dialects-not-delivered.md) lists.  BigQuery needs lexer machinery that no delivered dialect has.  Snowflake needs a combination of rules that no delivered dialect has, some new, such as `//` line comments that do not start in `://`, and some already built, such as the backslash reader for `'`.  Either engine would need its dialect in [`SqlDialectRules`](../../../src/SqlSource/Parsing/SqlDialectRules.cs) before anything here applies.

## The gate

The testing standard the gate stands for is rule 5 of the root [`AGENTS.md`](../../../AGENTS.md), "Pin every test database to its version", and the database tests of [`tests/DatabaseTests/`](../../../tests/DatabaseTests/README.md), which run each describer live against a floor image, a default image and the images of the nightly run between them.  [`DefaultImages`](../../../tests/DatabaseTests/TestHarness/DefaultImages.cs) names each engine's default image and PostgreSQL's floor; the SQL Server floor and the nightly images are named in [`build.yml`](../../../.github/workflows/build.yml) and [`nightly.yml`](../../../.github/workflows/nightly.yml).  What a live run proves, and a recording cannot, is that the engine still answers as the describer assumes, for queries no one recorded.

A candidate passes when it is:

- the real engine, or a build of it, and not a reimplementation of its interface over another engine;
- pinned to an exact version, by tag or digest;
- free to run, in CI and locally, with no account or token;
- runnable on Linux amd64 in CI and on macOS arm64;
- able to answer the describer's questions: result columns with types and nullability, parameter types, origin, and errors, without running the statement.

The project owner ruled that Snowflake is skipped unless there is a suitable alternative to LocalStack, because LocalStack's Snowflake image needs a paid subscription.

## BigQuery

**Verdict: fails the gate.**  Google publishes no BigQuery emulator, and every community emulator puts the GoogleSQL analyzer (ZetaSQL) or SQLGlot in front of a different engine.  The best maintained, `goccy/bigquery-emulator`, types a parameter from its JSON value rather than its declared type, so eight of nine non-trivial scalar types come back wrong, and its dry run executes the query.  The one with a real analyze-only dry run, Permutive's fork of `vantaboard/bigquery-emulator`, rejects every parameterized query in a dry run.  Neither returns the three fields of a dry run that a describer reads, `statistics.query.schema`, `referencedTables` and `undeclaredQueryParameters`, through the API the C# client exposes.  And BigQuery is a service with no version, so even a sandbox project cannot be pinned.

### Candidates

#### `goccy/bigquery-emulator` 0.8.1 (verified hands-on)

- **Image.**  Multi-arch, with native `linux/arm64` from 0.7.x onward (0.6.6 was amd64 only).  Its ghcr tags can be moved; pinning by digest works.  Testcontainers for .NET 4.17.0 still defaults to `:0.4`, in `Testcontainers.BigQuery`'s `BigQueryBuilder`.
- **Engine.**  googlesqlite v0.3.1: GoogleSQL compiled to WASM and then to Go, over SQLite.
- **Maintenance.**  A personal project with no Google support, revived in 2026: releases 0.7.0 to 0.8.1 from May to June 2026, the last commit on 2026-06-14, and 104 open issues.
- **Fixtures.**  Tables created through REST stored their `REQUIRED` modes correctly: `ds.t1` (`id INT64 REQUIRED`, `name STRING REQUIRED`, `note STRING`, `amount NUMERIC`, `created TIMESTAMP REQUIRED`, `tags ARRAY<STRING>`, `addr RECORD{city REQUIRED, zip}`) and `ds.t2` (`t1_id INT64 REQUIRED`, `label STRING REQUIRED`, `score FLOAT64`).
- **`jobs.insert` dry run returns no schema.**  Through `CreateQueryJob(..., new QueryOptions { DryRun = true })`, every case came back with `statistics.query.schema`, `referencedTables` and `undeclaredQueryParameters` null, and `statementType` `SELECT` even for an `INSERT`.  A raw `jobs.insert` dry run without a `jobReference` returns HTTP 500 (a nil pointer dereference).
- **`jobs.query` dry run executes the query.**  It returns the schema together with the rows.  `1/0` fails the dry run with "zero divided error", where real BigQuery, whose dry run validates without running, would accept it (inferred from its documentation).  DML and DDL in a dry run run inside a transaction that is rolled back: the count of `t2` was unchanged and a `CREATE TABLE` left no table.  The source agrees: both dry-run paths in `server/handler.go` run `contentRepo.Query` and skip `Commit` (PR #47, "Run rollback for dryRun query").
- **Every non-array result column is `NULLABLE`.**  `types/types.go`'s `TableFieldSchemaFromColumnType` hard-codes the mode, or `REPEATED` for arrays.  This matches real BigQuery only because BigQuery does the same (below).
- **Parameters are typed by value, not by declaration.**  `internal/contentdata/repository.go` binds parameters as Go values and coerces only INT64, FLOAT64, BOOL, TIMESTAMP and DATETIME, and array elements not at all.  The probes, each `SELECT @p AS p`:

  | Declared | Reported |
  |----|----|
  | `NUMERIC`, `BIGNUMERIC`, `BYTES`, `DATE`, `TIME`, `JSON`, `GEOGRAPHY` | `STRING` |
  | `DATETIME` | `TIMESTAMP` |
  | `TIMESTAMP` | `TIMESTAMP` |
  | `INT64`, `STRING` or `DATE` with a null value | `INTEGER` |
  | `ARRAY<INT64>` (the C# client sends `arrayType` `INTEGER` correctly) | `STRING` `REPEATED`; `id IN UNNEST(@ids)` fails with "No matching signature for operator IN UNNEST for argument types: INT64, ARRAY<STRING>" |
  | `STRUCT<x INT64, y STRING>` | `STRING` |
  | Positional `INT64`, `STRING` | Error: `strconv.ParseInt` of the second value |
  | Undeclared `@id` | Error: "not enough query arguments" |

- **Name resolution is looser than BigQuery's.**  `SELECT id FROM t1`, with no dataset and no default dataset, succeeds; real BigQuery requires one.
- **DDL is lossy.**  `CREATE TABLE ... (i INT64 NOT NULL ...)` stores `i` as `NULLABLE`; `STRUCT<x INT64 NOT NULL>` fails with "Nested column attributes are unsupported"; `RANGE<DATE>` is stored with no type; `CREATE OR REPLACE TABLE` failed with "duplicate".
- **What it reproduces.**  Result-column names and types of parameter-free `SELECT`s, and the mode.

The result types of the probe queries through `jobs.query`, all `NULLABLE` unless marked:

| Query | Columns |
|----|----|
| `SELECT id, name, note, amount, created, tags, addr FROM ds.t1` | `id INTEGER`, `name STRING`, `note STRING`, `amount NUMERIC`, `created TIMESTAMP`, `tags STRING REPEATED`, `addr RECORD{city STRING, zip STRING}` |
| `... FROM ds.t1 LEFT JOIN ds.t2 ...` | `id INTEGER`, `label_lj STRING`, `t1_id INTEGER` |
| `SELECT name, COUNT(*) AS n, SUM(amount) AS total, MAX(id) AS mx, ARRAY_AGG(id) AS ids ... GROUP BY name` | `name STRING`, `n INTEGER`, `total NUMERIC`, `mx INTEGER`, `ids INTEGER REPEATED` |
| `SELECT id + 1 AS idp1, 1 AS lit, COALESCE(note, '') AS nn, STRUCT(id, name) AS st, addr.city, CURRENT_TIMESTAMP() AS now, SAFE_DIVIDE(id, 2) AS d, CAST(id AS STRING) AS s ...` | `idp1 INTEGER`, `lit INTEGER`, `nn STRING`, `st RECORD{id INTEGER, name STRING}`, `city STRING`, `now TIMESTAMP`, `d FLOAT`, `s STRING` |

The `REQUIRED` columns `id`, `name`, `created` and `addr.city` all came back `NULLABLE`.

#### `permutive-engineering/bigquery-emulator` v0.12.4 (verified hands-on)

- **Image.**  `linux/amd64` and `linux/arm64`.  It is Permutive's fork of `vantaboard/bigquery-emulator`, whose own image is amd64 only and was not run.
- **Engine.**  A C++ engine that links GoogleSQL directly, behind a Go gateway, with DuckDB storage.
- **Maintenance.**  Upstream was created on 2026-05-25, released v0.10.0 on 2026-08-08, has 7 stars and calls itself "preview (v0.x)".  The fork released v0.12.4 on 2026-11-25 and has no stars.
- **Its dry run is a real analysis.**  `jobs.query` with `dryRun` runs `AnalyzeStatement` and nothing else: it returns no rows, and `1/0` passes, as it would on real BigQuery (inferred).  The column types match goccy's above, but `mode` is omitted except for `REPEATED`.
- **`jobs.insert` dry run returns only `totalBytesProcessed`**: no schema, `referencedTables` or `undeclaredQueryParameters`.  `gateway/jobs/registry.go`'s `ApplyDryRunStatistics` sets only the bytes.
- **Every parameterized dry run fails.**  Declared and typed named parameters fail with "Query parameter 'id' not found", positional ones with "Positional parameters are not supported", and undeclared ones as declared ones do.  The same query with the same parameters works when it is not a dry run.  `frontend/handlers/query.cc`'s `QueryService::DryRun` builds its `AnalyzerOptions` without `AddQueryParameter` and without undeclared-parameter support.
- **Name resolution matches BigQuery's.**  `SELECT id FROM t1` with no dataset fails with "Table not found: t1".
- **DDL.**  A top-level `NOT NULL` column is stored `REQUIRED` (correct); `STRUCT<x INT64 NOT NULL>` stores `x` as `NULLABLE`; `RANGE<DATE>` is stored as a record of `range_element_type`, and a dry run of `SELECT *` over it fails; an `INTERVAL` column fails with "unsupported GoogleSQL type for BigQuery reflection: INTERVAL".

#### Others (source read, not run)

- **`jjviscomi/bqemulator`** (Python, DuckDB with SQLGlot; v1.4.0 of 2026-06-28; 12 stars).  Its `SELECT` dry run executes through DuckDB and keeps the schema (`api/routes/jobs.py`'s `_dry_run_response`).  It has no `undeclaredQueryParameters` or `referencedTables`, and its types come from DuckDB through SQLGlot, further from BigQuery's than the GoogleSQL emulators'.  Its conformance corpus holds responses recorded from real BigQuery, and in it dry runs report `mode: NULLABLE` for computed columns; the only `REQUIRED` in its 1,213 fixtures is in a `CREATE TABLE` schema.
- **`glassmonkey` and `esilver`** are small forks of goccy, with 0 to 3 stars, that swap the analyzer or the backend.
- **Google.**  `gcloud beta emulators` covers Bigtable, Datastore, Firestore, Pub/Sub and Spanner, not BigQuery.
- **LocalStack** has no BigQuery.
- **In process.**  GoogleSQL is a C++ library with Go (WASM) and Java (JNI) bindings and no .NET binding.  Running it in process would test against GoogleSQL, not BigQuery: a different function catalog and language options, and still no nullability.

#### The candidates against the describer's needs

| Need | Real BigQuery (read) | goccy 0.8.1 | permutive v0.12.4 |
|----|----|----|----|
| Dry run runs nothing | Yes | No: runs and rolls back | Yes |
| `1/0` accepted by a dry run | Yes (inferred) | No | Yes |
| Schema from `jobs.insert` dry run | Yes | No | No |
| Schema from `jobs.query` dry run | Unverified | Yes, with rows | Yes, mode omitted |
| Declared parameter types | Kept | Typed by value | Every parameterized dry run fails |
| `undeclaredQueryParameters` | Yes | No: error | No: error |
| `referencedTables` | Yes | No | No |
| Unqualified table without a default dataset | Error | Accepted | Error |
| Version to pin | None | Digest | Digest |

### What BigQuery offers a describer (read in documentation and driver sources)

These were read, not run, so a future attempt starts from them and confirms them first.

- **A dry run runs nothing and costs nothing.**  The `dryRun` field of a job's configuration: "If set, don't actually run this job."  A dry run is free and uses no slots.
- **Result columns.**  `statistics.query.schema` is "Present only for successful dry run of non-legacy SQL queries".  Its type names are the legacy ones, `INTEGER`, `FLOAT`, `BOOLEAN` and `RECORD`, and it carries `mode`.
- **Every non-`REPEATED` result column is `NULLABLE`, by design.**  A Google maintainer on java-bigquery issue 3166 says that in the anonymous result table "all fields are set to be NULLABLE by default", and that this is intended; the reporter saw the same in a dry-run schema.  So a direct reference to a `REQUIRED` column comes back `NULLABLE`.  A describer that wants nullability must work it out itself, for example from GoogleSQL's resolved tree and the table's modes from `tables.get`, as the PostgreSQL describer works out what its catalog cannot say ([PostgreSQL nullability](../../architecture/postgres-nullability.md)).  That is a large, separate piece of work.
- **Origin is at table level only.**  `referencedTables` lists the tables a query reads; there is no column lineage.
- **Parameter types are inferred for undeclared parameters.**  Declared parameters must carry a type.  `undeclaredQueryParameters` is the "GoogleSQL only: list of undeclared query parameters detected during a dry run validation".  A published `bq --dry_run` example infers `@a` `BOOL`, `@b` `INT64` and `@c` `STRING` from their use.  google-cloud-java PR 14400 (merged 2026-09-29) infers the types of JDBC `?` parameters by a dry run in `POSITIONAL` mode.  A dry run with undeclared parameters is reported to fail for `LIMIT @n`.
- **The C# client's public dry run is `jobs.insert`.**  In `Google.Cloud.BigQuery.V2` 3.12.0, `QueryOptions.DryRun` with `CreateQueryJob` calls `jobs.insert`; its documentation says to use it "to determine the schema of the query without running it", and the resulting job has no job id.  `BigQueryJob.Resource.Statistics.Query` has `Schema`, `ReferencedTables` and `UndeclaredQueryParameters`; the probe compiled against them (verified hands-on).
- **The `jobs.query` dry run is not public in C#.**  `StatelessQueryOptions.DryRun` is internal in 3.12.0 (CS0122, verified hands-on), so `jobs.query` is reachable only through `client.Service.Jobs.Query`, the raw `BigqueryService`.
- **Connecting to an endpoint with no credentials works** (verified hands-on against both emulators).  `BigQueryClientBuilder` has no emulator detection, so the probe built the service itself:

  ```csharp
  var service = new BigqueryService(new BaseClientService.Initializer {
      BaseUri = $"http://127.0.0.1:{port}/bigquery/v2/", ApplicationName = "probe" });
  var client = new BigQueryClientImpl("test-project", service);
  ```

  `BigQueryClientBuilder` with a `BaseUri` was not tried.

Not verified, for want of an account:

- that `REQUIRED` never appears in a dry-run schema, for a direct column reference, `SELECT *` and `COUNT(*)`;
- `undeclaredQueryParameters` for positional parameters, and for a mix of declared and undeclared ones;
- whether a `jobs.query` dry run returns `schema`;
- the exact wire shape of `referencedTables`.

### Testing against the real service

- **A sandbox project in CI** needs a service account, or Workload Identity Federation from GitHub's OIDC token, held as a secret.  Pull requests from forks get no secrets, and runs depend on the network and on quotas, cannot be pinned and cannot run offline.
- **Record and replay** of real dry runs fits BigQuery well, since it is a REST API and dry runs are free; [record and replay is a lower level of testing](#record-and-replay-is-a-lower-level-of-testing) says why it does not meet the gate.
- **Both together**, replay in every pull request and a nightly or manual job that records again against a sandbox project and fails on a difference, is the only arrangement that reaches the real engine, and it still breaks the rule of a pinned version that runs locally.

### What would bring BigQuery back

- An emulator, from Google or a maintained project, whose dry run analyzes without running, keeps declared parameter types, reports `undeclaredQueryParameters` and `referencedTables`, returns the schema through `jobs.insert`, and is published as a pinned multi-arch image.  The C++ GoogleSQL emulator is the closest: it needs `AddQueryParameter` and undeclared-parameter support in its dry run, and the three fields in `ApplyDryRunStatistics`.
- Or a decision by the owner that a service with no version is tested by replay in pull requests and a scheduled recording against a sandbox project, with the cost of credentials and secrets that brings.

Either also needs a user asking for BigQuery, the trigger of [D-0001](../../deferred/D-0001-dialects-not-delivered.md), and its dialect.

## Snowflake

**Verdict: fails the gate, and is skipped by the owner's rule.**  It fails for two reasons.  The service updates every account continuously, so no version of it can be pinned, and Snowflake itself has no local option.  And LocalStack for Snowflake, the only emulator built to answer as Snowflake does, needs a paid plan, so the owner ruled it out.  The best free candidate, fakesnow, connects through the official `Snowflake.Data` driver and reaches its describe-only path, but its answers are DuckDB's translated, not Snowflake's: every column is nullable, no column has an origin, every `VARCHAR(n)` has length 16,777,216, and aggregates have DuckDB's types.  A describer tested against it would be tested against fakesnow, and its nullability, the most important answer, would not be tested at all.  The other free emulator fails before it describes anything.

### Candidates

#### LocalStack for Snowflake (ruled out by the owner)

- **Image (verified hands-on through the Docker Hub API).**  `localstack/snowflake`, with CalVer tags `2026.8.0`, `2026.08.0`, `2026.7.0` and earlier, `stable`, `latest` and `dev`; earlier tags were SemVer, `0.1.26` to `1.7.1`.  Tags are multi-arch, with `-arm64` and `-amd64` variants.  `2026.8.0`, `2026.08.0`, `2026.8`, `stable` and `latest` shared one digest; the newest release tag was published on 2026-09-02, and `dev` was updated on 2026-11-27.
- **Pulled, never started.**  `2026.8.0` on arm64 is about 1.6 GB unpacked and took 2 min 10 s to pull.  Its behaviour without a token, and its fidelity, are unverified.
- **It needs a paid token (read).**  The Docker Hub readme says that it "requires a valid LocalStack auth token, configured as environment variable `LOCALSTACK_AUTH_TOKEN`, to work".  The licence is proprietary.  The pricing page lists Snowflake only under the Base plan ($29 per licence per month billed annually, $35 monthly) and Enterprise, and says that LocalStack for Snowflake "does not have a community (open source) emulator".  The free Hobby plan covers only LocalStack for AWS.  Open-source projects can apply for a free licence.
- **It is built on PostgreSQL (read).**  Its changelog: 0.1.19 moved to PostgreSQL 15, and an experimental DuckDB backend was added in 0.1.3 and removed in 0.1.17.  So it too is a reimplementation over another engine (inferred from the changelog).
- **CI.**  A token is a secret, so pull requests from forks could not run against it, as with any service secret.

#### fakesnow 0.13.1 (verified hands-on)

- **Packaging.**  Apache-2.0, Python 3.11 or later, depending on `duckdb~=2.0.0`, `sqlglot~=30.35.0` and `snowflake-connector-python`.  Its `server` extra runs a Snowflake-protocol HTTP server, `fakesnow -s`.  `ghcr.io/tekumara/fakesnow` has one tag per release from `0.11.10` to `0.13.1`, and `latest`; `0.13.1` is an OCI index of `linux/amd64` and `linux/arm64`, 402 MB on arm64, pulled in 18.6 s.  Whether tags are ever pushed again is unverified, so a digest pin is the safe one.  0.13.1 was uploaded to PyPI on 2026-11-29 and 0.12.0 on 2026-10-22.
- **Running it.**  `docker run -d -p 127.0.0.1::64616 ghcr.io/tekumara/fakesnow:0.13.1` was serving within 3 s and used about 88 MiB.
- **Connecting.**  `Snowflake.Data` 6.5.0 connects with `account=fakesnow;host=127.0.0.1;port=<port>;scheme=http;user=probe;password=probe;db=DB1;schema=S1`.  fakesnow accepts any user and password, and needs no `insecuremode` over http.  It reports `ServerVersion` 10.0.0.
- **Describe-only is reached.**  `ExecuteReader(CommandBehavior.SchemaOnly)` sends `describeOnly`, and a describe-only `INSERT` was not executed: the table's count was unchanged.
- **Why its answers are not Snowflake's (read in its source).**  `fakesnow/rowtype.py`'s `columns_as_rowtype` maps DuckDB types to Snowflake's rowtype and hard-codes `"database": ""`, `"schema": ""`, `"table": ""` and `"nullable": True` under `# TODO` comments; every non-decimal integer becomes precision 38, scale 0, and all text length 16,777,216 (`# TODO: fetch actual varchar size`).  `cursor.py`'s `_describe_only` handles only `SELECT`, where it swaps placeholders for `NULL` and runs DuckDB's `DESCRIBE`, and DDL, DML and `MERGE`; everything else, a `UNION` included, is described by executing it.  The whole path is sqlglot's translation onto DuckDB, so types and errors are DuckDB's.  Its open issues 490 ("SHOW COLUMNS nullability … differ from Snowflake") and 199 ("Wrong numeric type returned") track part of this.

The tables of the probe:

```sql fragment
CREATE TABLE T (ID NUMBER(38,0) NOT NULL, NAME VARCHAR(50) NOT NULL, NOTE VARCHAR,
  AMOUNT NUMBER(10,2), SMALL INT, CREATED TIMESTAMP_NTZ NOT NULL, DATA VARIANT,
  FLAG BOOLEAN NOT NULL, F FLOAT);
CREATE TABLE U (ID INT NOT NULL, T_ID INT NOT NULL, LABEL VARCHAR(20));
```

What fakesnow gave, through `GetSchemaTable()` after `ExecuteReader(CommandBehavior.SchemaOnly)` or through the raw describe-only REST request, against what Snowflake gives.  The Snowflake column is read, not run.  Its nullability and size rows of `T` rest on the .NET driver's integration test against real Snowflake, where a `NOT NULL` column gives `AllowDBNull` false and `STRING(100)` gives size 100, applied to the other types of `T` (inferred).  Its return types are from Snowflake's function reference.

| Query and column | fakesnow | Snowflake |
|----|----|----|
| `SELECT * FROM T`: `ID` (`NOT NULL`) | `FIXED` 38,0, `Int64`, `AllowDBNull` true | `AllowDBNull` false |
| `NAME` (`VARCHAR(50) NOT NULL`) | `TEXT`, size 16,777,216, nullable | Size 50, not nullable |
| `AMOUNT` (`NUMBER(10,2)`) | `FIXED` 10,2, `Decimal` | The same (inferred) |
| `CREATED` (`TIMESTAMP_NTZ NOT NULL`) | `TIMESTAMP_NTZ`, scale 9, `DateTime`, nullable | Not nullable (inferred) |
| `FLAG` (`BOOLEAN NOT NULL`) | `BOOLEAN`, nullable | Not nullable (inferred) |
| `DATA` (`VARIANT`) | `VARIANT`, `String` | The same (inferred) |
| `COUNT(*) AS N` | `FIXED` 38, nullable | Not checked: the value is never null, but how the rowtype marks an aggregate is unknown |
| `SUM(AMOUNT) AS TOTAL` | `REAL`, `Double` | Not checked: the reference says only that numbers are summed "into an equivalent or larger data type" |
| `AVG(SMALL) AS AV` | `REAL`, `Double` | Not checked |
| `AMOUNT * 2` | `FIXED` 18,2 | Not checked |
| `CURRENT_TIMESTAMP()` | `TIMESTAMP_TZ` | `TIMESTAMP_LTZ` |
| `OBJECT_CONSTRUCT(1, 2)`, raw REST | `VARIANT` | `OBJECT` |
| `IFF(FLAG, 1, 2)` and `TRY_TO_NUMBER(NAME)`, each alone, raw REST | `FIXED` 38,0 | Not checked |
| `ARRAY_CONSTRUCT(1, 2)` in one query with `IFF`, `TRY_TO_NUMBER` and `OBJECT_CONSTRUCT`, raw REST | HTTP 500; the server's log: `NotImplementedError: for column type INTEGER[]` | Not checked |
| `TO_GEOGRAPHY(...)`, raw REST | Error 002003: "Type with name GEOGRAPHY does not exist!" | Not checked |
| `SELECT ? AS P` | `TEXT`, nullable | Not checked; binds themselves are reported as text (below) |
| `SELECT ID FROM T UNION ALL SELECT ID FROM U` | Executed: the reader returned rows | Not checked |
| `SELECT NOPE FROM T`, raw REST | Error 002043, DuckDB's "Binder Error: Referenced column "NOPE" not found in FROM clause!" | Not checked |

Every column of every query, the left join's included, had empty origin and `nullable: true` in the raw rowtype:

```text
{"name": "ID", "database": "", "schema": "", "table": "", "nullable": true, "type": "fixed", "scale": 0, "precision": 38, ...}
{"name": "NAME", "database": "", "schema": "", "table": "", "nullable": true, "type": "text", "byteLength": 16777216, "length": 16777216, ...}
```

The describe-only response of `SELECT ID, NAME FROM T WHERE ID = ?` held `numberOfBinds` 1 and no `metaDataOfBinds`.

Other probes:

- `DESCRIBE TABLE T` and `INFORMATION_SCHEMA.COLUMNS` were correct: `NUMBER(38,0)` not null, `VARCHAR(50)` not null, `TIMESTAMP_NTZ(9)` not null, and `CHARACTER_MAXIMUM_LENGTH` 50, `NUMERIC_PRECISION` and `NUMERIC_SCALE` as declared.  These are the catalog, which fakesnow keeps, not the describe.
- `DESCRIBE RESULT LAST_QUERY_ID()`, `SELECT * FROM TABLE(RESULT_SCAN(LAST_QUERY_ID()))` and `SYSTEM$TYPEOF(...)` each failed with a parser or catalog error.
- `EXPLAIN SELECT * FROM T` returned a DuckDB physical plan.
- Through raw REST, a CTE (`WITH C AS (SELECT ID FROM T) SELECT ID FROM C`), a `QUALIFY ROW_NUMBER() OVER (ORDER BY ID) = 1` and `SELECT :1 AS P` were described, each with the same empty origin and `nullable: true`, and the column `P` as `text` of length 16,777,216.

#### `nnnkkk7/snowflake-emulator` 0.0.9 (verified hands-on, briefly)

- Go over DuckDB, MIT, 59 stars, last push on 2026-10-17.  Git tags run to `v0.0.10`, but ghcr has only up to `0.0.9`.  The `0.0.9` image ran on arm64 and is 229 MB.
- `Snowflake.Data` logs in only with `db=TEST_DB;schema=PUBLIC`; with `db=DB1` the login failed with "Failed to initialize database".
- Every statement then failed: `CREATE DATABASE`, `CREATE SCHEMA`, `USE SCHEMA` and `CREATE OR REPLACE TABLE` with "statement execution failed", vendor code 1007, and every parameterized `SELECT` with "Parser Error: syntax error at or near ':'".
- Its README targets the Go driver and its own REST v2.  Its source has no describe-only handling, so a describe request is executed, and its rowtype nullability comes from DuckDB's `ColumnTypes().Nullable()`, which defaults to true (read).

#### Snowflake itself

- The Snowpark local testing framework does not support `Session.sql()`, so it cannot run SQL text (read).
- The service updates every account continuously, so no account can be pinned to a version.

### What Snowflake offers a describer (read in documentation and driver sources)

These were read, not run, so a future attempt starts from them and confirms them first.

- **Describe-only is in the driver protocol, not the public API.**  A client sends `describeOnly: true` in the body of `/queries/v1/query-request`.  `Snowflake.Data` sends it for `ExecuteReader(CommandBehavior.SchemaOnly)` since v6.2.0; its changelog says that before then "the `CommandBehavior` parameter was ignored", and the code is in `SnowflakeDbCommand` and `SFStatement`.  The public SQL API v2 has no describe-only field.
- **The rowtype's `nullable` reflects `NOT NULL`.**  In the .NET driver's integration test against real Snowflake, `SFDbDataReaderIT.TestResultSetMetadata`, a `c5 VARIANT not null` column gives `AllowDBNull` false, the others true, and `STRING(100)` gives `ColumnSize` 100.  How well Snowflake carries nullability through joins, outer joins, aggregates and expressions is unknown; no source showed it.
- **The rowtype carries origin, and `Snowflake.Data` drops it.**  Each rowtype entry has `database`, `schema` and `table`; JDBC's `SnowflakeColumnMetadata` reads them, and the SQL API's sample responses show them.  The .NET driver's `ExecResponseRowType`, in `RestResponse.cs`, has only `name`, `byteLength`, `length`, `type`, `scale`, `precision`, `nullable` and `fields`, and `GetSchemaTable()` exposes no base table or column.  So a describer on `Snowflake.Data` would have to make the REST request itself to get origin, even against real Snowflake.
- **Bind parameters are not typed.**  The describe response can carry `numberOfBinds` and `metaDataOfBinds`, but JDBC's `PreparedStatement1IT.testGetParameterMetaData` asserts that every bind is `text`, precision 0, scale 0, `parameterNoNulls`, even in an `UPDATE` or `INSERT` into typed columns; its comment says that all binding parameters are of type text.  A describer would get parameter types only from a user's declaration or its own inference from the SQL around each parameter.
- **Other questions a describer could ask.**  `DESCRIBE RESULT`, `RESULT_SCAN`, `SYSTEM$TYPEOF` and `INFORMATION_SCHEMA.COLUMNS` exist.  Whether `DESCRIBE RESULT` works on the id of a describe-only query is unknown, and `SYSTEM$TYPEOF` evaluates its argument, so it is no describe (inferred).
- **Cost.**  Each describe uses cloud-services or warehouse credits.

### What would bring Snowflake back

- A free, pinnable, multi-arch emulator whose describe-only answers carry Snowflake's nullability, origin and types; fakesnow closing its `# TODO`s in `columns_as_rowtype` and describing more than `SELECT` would be a start, though its types would still be DuckDB's through sqlglot.
- Or LocalStack becoming available to the project, through a free open-source licence or a decision by the owner to pay, after its fidelity to the describe-only answers is checked against a real account, since it is built on PostgreSQL.  Its token would be a CI secret, unavailable to pull requests from forks.
- Or a decision by the owner that a service with no version is tested by replay and a scheduled recording, with an account paid for.

Any of these also needs a user asking for Snowflake, the trigger of [D-0001](../../deferred/D-0001-dialects-not-delivered.md), and its dialect.

## Record and replay is a lower level of testing

The describers already record what they ask and are answered: a [`DescribeCapture`](../../../src/SqlSource.Tool/Describing/Capture/DescribeCapture.cs) written through `CapturingExchange` and answered again through `ReplayingExchange`, as [capture and replay](../../architecture/postgres-describer.md#capture-and-replay) describes, and the same files serve [bundles and `replay`](../../architecture/bundles.md).  Both services speak REST, so a describer of either could record against a real account and replay with no engine, deterministically, on Linux and macOS, with no Docker.  It falls short of the gate:

- **Recording needs a real account, every time a case is added or changed.**  For BigQuery a GCP project with `bigquery.jobs.create` and seeded datasets; for Snowflake a trial, which expires with its credits and which the owner has not approved, or a paid account, and credits for each describe.
- **There is no version to pin.**  A recording is of the service on the day it was recorded.  A change in its answers stays invisible until someone records again, and rule 5 of [`AGENTS.md`](../../../AGENTS.md), with its floor, default and nightly images, has no counterpart.
- **Live runs need secrets.**  Pull requests from forks get none, runs depend on the network and on quotas, and Snowflake's nightly runs would cost credits.
- **Replay proves only the describer's reading of frozen answers.**  It cannot catch a wrong assumption about what the service answers for a query that was never recorded, which is what the live database tests exist to catch.

## Sources

BigQuery:

- https://docs.cloud.google.com/bigquery/docs/reference/rest/v2/Job
- https://docs.cloud.google.com/bigquery/docs/running-queries#dry-run
- https://www.github.com/googleapis/java-bigquery/issues/3166
- https://gist.github.com/mastoj/a51750b7910489eb3b720fc6f1ee6a29
- https://github.com/googleapis/google-cloud-java/pull/14400
- https://github.com/sean-conkie/BigQuerySQLFormatter-extension/issues/433
- https://docs.cloud.google.com/sdk/gcloud/reference/beta/emulators
- https://github.com/goccy/bigquery-emulator
- https://github.com/vantaboard/bigquery-emulator
- https://github.com/permutive-engineering/bigquery-emulator
- https://github.com/jjviscomi/bqemulator
- https://github.com/testcontainers/testcontainers-dotnet
- https://www.nuget.org/packages/Google.Cloud.BigQuery.V2

Snowflake:

- https://hub.docker.com/r/localstack/snowflake
- https://www.localstack.cloud/pricing
- https://docs.localstack.cloud/snowflake/getting-started/
- https://docs.localstack.cloud/snowflake/changelog/
- https://blog.localstack.cloud/the-road-ahead-for-localstack/
- https://blog.localstack.cloud/2026-upcoming-pricing-changes/
- https://pypi.org/project/fakesnow/
- https://github.com/tekumara/fakesnow
- https://github.com/nnnkkk7/snowflake-emulator
- https://github.com/snowflakedb/snowflake-connector-net (at commit 62e56fea)
- https://github.com/snowflakedb/snowflake-jdbc (at commit 7315feeb)
- https://docs.snowflake.com/en/developer-guide/sql-api/reference
- https://docs.snowflake.com/en/developer-guide/snowpark/python/testing-locally
- https://docs.snowflake.com/en/sql-reference/functions/current_timestamp
- https://docs.snowflake.com/en/sql-reference/functions/object_construct
- https://docs.snowflake.com/en/sql-reference/functions/sum
- https://www.nuget.org/packages/Snowflake.Data

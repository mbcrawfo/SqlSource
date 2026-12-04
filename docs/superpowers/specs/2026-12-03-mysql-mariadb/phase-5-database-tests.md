# Phase 5 - database tests at parity

Part of the [MySQL and MariaDB epic](../2026-12-03-mysql-mariadb-epic-design.md).  Read the outline first, then `tests/README.md`, `tests/DatabaseTests/README.md` and `tests/DatabaseTests/AGENTS.md`.  The [audit](audit.md)'s last table counts what PostgreSQL and SQL Server have.

Phases 2 to 4 tested each capability as they built it.  This phase builds the suites the other engines have as wholes: the describer suite, the end-to-end suites, the realistic corpus with hand-written truth, the driver-floor project, and the nightly projects.

**What parity means here.**  For each folder of `tests/DatabaseTests/Postgres` and `tests/DatabaseTests/SqlServer`, each family project has the folder with tests of the same behaviours, or the pull request says why a behaviour does not apply.  It is not a count to match: the test-quality review's rule holds, that each test earns its place, and a test that only repeats a unit test is not written.

**How the units are cut.**  The family's C# tests are shared: a test under `tests/DatabaseTests/MySqlFamily/` is compiled into both projects (1-3b) and bound to each project's generated code (1-6).  So a linked test added for one engine breaks the other's build until that engine's queries and sidecars exist.  **Every unit that adds linked tests therefore does both engines**, and the units are cut by area, as phases 2 and 3 are.  Only the realistic corpora, which are data, and each engine's own tests are cut by engine.

**Rules of every sub-phase here.**

- A sub-phase starts by listing the other engines' tests of its area by behaviour, and marks each "same", "differs" (and how) or "does not apply".  The list goes in the pull request.
- C# that both engines can share is in `tests/DatabaseTests/MySqlFamily/` and linked; `.sql` files, schemas, seeds, sidecars and `case.json` truth are each engine's own, written in that engine's idiom.
- Sidecars are written by `tools/describe-end-to-end.sh`, never by hand.
- Tests run on default and floor in CI.  A sub-phase gives each family job's time as 0-6 defines the measure (the mean and worst of the last ten green runs of `main` before, against at least five after); a database job whose mean passes 12 minutes goes to the owner before merge.
- A unit that adds a project, a test folder or a source folder updates the lists `SkillDataTests` holds, under `.claude/skills/reviewing-test-quality/`: `projects.txt` or `excluded.txt`, `scopes.txt`, `broad-tests.txt`.
- The sizes below are the other engines' on 2026-12-03.  The owner cuts a unit further when its spec is written, if its area proves larger than a session.

## 5-1 The describer suite: what both engines share

**Goal.**  `Describer/` tests the describer against the live server as the other engines' do (PostgreSQL 36 files, 9,587 lines, 335 tests; SQL Server 15 files, 4,692 lines, 136 tests).

- Phase 2's units wrote live tests for what each built.  This unit does not write those again: it compares them, area by area, with the other engines' suites, and writes what is missing for origins, types, statement checks, parameter types by each source, both gates, the proofs and errors.
- The fixtures those areas recorded are recorded again in one pass, so that the replayed and the live answers come from the same commit.
- Version differences the findings showed (`UUID()` and `NOW()` on MariaDB by version, MySQL's `DATETIME` parameter facets) are tests that name the versions, so that a moved image fails clearly.

**Needs.**  2-4, 2-6, 2-8, 2-9, 2-12: the whole of phase 2.

## 5-2 The describer suite: each engine's own

**Goal.**  Each project tests what only its engine has.

- MariaDB's: `RETURNING`, the `ROLLUP` gate, an alias as an origin, `UUID`, `INET4`, `INET6`, sequences, `/*M! */`.
- MySQL's: `LATERAL`, `->>`, `TABLE t`, `VALUES ROW(...)`, `GROUPING()`, parameter types the server infers.
- These are tests of one project, not linked, so the two halves may be written side by side.

**Needs.**  5-1.

## 5-3 End to end: method shapes, models and repositories

**Goal.**  `EndToEnd/` in both projects has the `app` and `billing` schemas of the other engines, in each engine's idiom, and the linked tests of every method shape, output kind, model and repository.

- The other engines' `EndToEnd/` root holds most of their end-to-end weight: 47 files, 7,715 lines and 345 tests on PostgreSQL; 55 files, 10,743 lines and 462 tests on SQL Server.  5-3 to 5-5 divide it by what a test is about; the owner's spec for each names the files of the other engines it mirrors.
- This unit creates the schemas, the seeds and the shared helpers that 5-4 to 5-6 build on.
- The `-- param:` declarations that phases 1 and 3 gave MariaDB's queries are removed wherever 2-6 now infers the type, so that the suite tests what a user would write.

**Needs.**  3-9, and 2-6, 2-8 and 2-12: the suites' sidecars are recorded once the describer's answers are final.

## 5-4 End to end: parameters, lists, collection methods and transactions

**Goal.**  The linked tests of every parameter form, list parameters, collection methods and their failures, transactions and isolation levels, synchronous and asynchronous.

**Needs.**  5-3.

## 5-5 End to end: types, overrides, error paths and reporting

**Goal.**  Every type read and written, nulls included; type overrides at each level and `columnTypes`; the decisions of 3-8; `ErrorPaths`, the scratch project that must fail to build with the right diagnostic; `Reporting`, the reports the tool prints.

**Needs.**  5-3.  **Merges after** 5-4: both add queries to the same projects, and the second records the sidecars again.

## 5-6 End to end: libraries

**Goal.**  `EndToEnd/Json`, `NodaTime` and `NetTopologySuite` as the other engines' have: each library type read, written and used as a parameter; a model with library-typed properties; the diagnostics for a missing package.

- NetTopologySuite needs no image of its own: both engines have spatial types built in.

**Needs.**  5-3, 3-7.  **Merges after** 5-5.

## 5-7a and 5-7b MySQL realistic corpus, and 5-8a and 5-8b MariaDB realistic corpus

**Goal.**  `Realistic/` holds about sixty cases, each a query a real application would write against a realistic schema, with a `case.json` of hand-written truth for every column's type and nullability.

**Two sub-phases per engine.**  The **a** sub-phase writes the schema, the seed and the first thirty or so cases: joins, aggregates, DML, parameters of every source.  The **b** sub-phase writes the rest: the engine's own syntax, and the outer joins through views, derived tables and CTEs.  5-7a also writes the harness both corpora use, so 5-8a needs it.

- The truth is written by reading the schema and the query, not by copying the describer's answer.  Where the describer's answer is over-nullable, the case says so and names the tech-debt item, as the other corpora do.
- The cases are written in the engine's idiom.  MySQL's use `LATERAL`, `->>`, `JSON_TABLE`, window functions, `ON DUPLICATE KEY UPDATE`; MariaDB's use `RETURNING`, sequences, system-versioned tables, `INSERT ... ON DUPLICATE KEY UPDATE`.  Both cover outer joins through views, derived tables and CTEs, which is where the family's server is wrong.
- A case where the truth and the answer differ in the unsafe direction is a bug to fix in this pull request or, if large, to bring to the owner.  It is never recorded as tech debt.
- **The b sub-phase adds `Renaming/RealisticRenamingTests.cs`**, as the other engines have it: every realistic case is described, written as a bundle and searched for the schema's names.  The renaming of 4-2 first meets `LATERAL`, `JSON_TABLE`, sequences and system-versioned tables here, and a leak found here is fixed here.

**Needs.**  5-7a: 3-9, 2-6, 2-8, 2-12.  5-8a: the same, and 5-7a.  Each **b**: its engine's **a**, and 4-3.

## 5-9 The driver-floor projects

**Goal.**  Generated code is tested on the oldest `MySqlConnector` the generator supports.

- `tests/DatabaseTests/MySql.MySqlConnector<floor>` and `MariaDb.MySqlConnector<floor>`, named for the floor version as `Postgres.Npgsql8` and `SqlServer.SqlClient61` are, each on its engine's default image only, holding what those projects hold: the method shapes, the types whose reading differs by driver version, the diagnostics of an old driver.
- They share their C# by linking; each has its `project` line in `tools/test-scopes.txt`, its `RunningProjectTests`, its lines in the skill's lists, and rides in its engine's CI job as the other driver-floor projects do.

**Needs.**  5-5, 3-5.

## 5-10a The sync-and-async projects

**Goal.**  `tests/DatabaseTests/MySql.SyncAsync` and `MariaDb.SyncAsync`, on the shared `SyncAsync/` core of the harness, in the engines' nightly jobs.

- The existing projects are 2,750 lines (PostgreSQL) and 4,042 (SQL Server).
- This unit creates MySQL's nightly job, the ninth: MySQL has no in-between image, so the nightly run has had no job for it until now.  Nightly jobs take the timeouts 0-6 gives nightly jobs, which are longer than those of `build.yml`: SQL Server's sync-and-async job has 60.
- `CiTestProjectsTests`' list of nightly-only projects gains them, and `SkillDataTests`' marked lines in `projects.txt`.

**Needs.**  5-4.

## 5-10b The allocation tests

**Goal.**  A namespace for each engine in `tests/DatabaseTests/QueryMethodAllocation`, with its filter in the engine's nightly job.

- The existing baselines are hand-written ADO.NET, 2,245 lines (PostgreSQL) and 3,313 (SQL Server).
- **The dark switch.**  1-3b turns the switch on by project name, for the family's projects only.  This project holds every engine, so this unit extends the condition to it; with the switch on, PostgreSQL's and SQL Server's files build as before only because no arm of the family is a stub any more: that project's PostgreSQL files carry `typeOverrides`, whose keys every engine reads.  3-9 left no stub, and this unit needs it through 5-4.
- `AllocationSqlTests` switches on the folders `Postgres` and `SqlServer`; it gains the family's.
- TD-0120 (database tests do not run on Windows) gains the two engines.

**Needs.**  5-4.  **Merges after** 5-10a, which creates the nightly job this unit adds a filter to.

## 5-11 The parity review

**Goal.**  One read of all four engines' tests confirms the family is at parity, and CI is within its limits.

- Compare, folder by folder and behaviour by behaviour, the four database projects, the four fixture folders, the four golden corpora and the bundle fixtures.  Each gap is closed in this pull request, or, if large, becomes a sub-phase the owner adds.
- Give the times of the pull-request jobs and of the nightly jobs by 0-6's measure, with the nightly run by hand on the branch.  Confirm at most ten jobs start together in each, and a pull-request run under 20 minutes.
- Run the floor and in-between images locally for both engines, as `tests/DatabaseTests/README.md` describes.
- Check that every sub-phase's `docs/tech-debt` and `docs/deferred` items exist and are indexed, and that the outline's "Stubbed arms" ledger is empty.

**Done when.**  The pull request holds the comparison, the times and the list of items, and the outline's units table shows phases 0 to 5 done.

**Needs.**  4-3 and every other sub-phase of this phase, which between them need all of phases 2 and 3.

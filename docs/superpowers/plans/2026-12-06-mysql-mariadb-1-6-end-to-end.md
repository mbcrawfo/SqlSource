# 1-6: end to end, describe, build, run — implementation plan

> **For agentic workers:** the spec is [the 1-6 design](../specs/2026-12-03-mysql-mariadb-1-6-end-to-end-slice-design.md).  Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** in `tests/DatabaseTests/MySql` and `tests/DatabaseTests/MariaDb`, two `.sql` files are described by the tool against the default image, their sidecars are committed, the generator emits a method for each query with the dark switch on, and linked tests call each method against the container on the default and the floor image; `describe --check` finds the sidecars true on both.

**Architecture:** each project gets SQL Server's end-to-end shape: `sqlsource.json` at its root, `EndToEnd/app/{schema,seed}.sql`, `EndToEnd/Queries/{Accounts,Integers}.sql` and their sidecars, and the claims `AccountQueries` and `IntegerQueries` in its own namespace `SqlSource.DatabaseTests.<Project>.EndToEnd`.  The tests are written once, in `tests/DatabaseTests/MySqlFamily/EndToEnd/`, and reach each project's generated code through a `global using` of that namespace in its `FamilyAliases.cs`.  `tools/describe-end-to-end.sh` gains one helper, `describe_family`, called by `describe_mysql` and `describe_mariadb`.

## What merged differs from the spec

- **The fixture's static members.**  1-5b added `EngineName`, `Fixtures`, `SessionVersionOf` and others to both fixtures; `CheckTests` reads `FamilyDatabases.Dialect` for the summary's dialect word, through `SqlDialectName`'s canonical name, and the project file through a new static `Project` on each fixture (the spec leaves "how `CheckTests` finds its project file" to the plan).
- **The fixtures' `app`.**  `DatabasesOf` returns `fixtures` first (the default database), then `app` from `EndToEndFiles.SchemaAndSeed(Files, "app")` through the fixture's `EndToEndEngine` row.

## Choices left to the plan

- **Seed.**  `accounts`: (1, `alice`, `alice@example.com`, `ALICE001`, `first`), (2, `bob`, `bob@example.com`, `BOB00002`, `second`), (3, `carol`, NULL, `CAROL003`, NULL).  `integer_values`: row 1 the largest value of each type and sign, row 2 `NULL` in every column but `id`.
- **The script's root password** is `describe-end-to-end`, given to both engines.
- **`CheckTests` finds the project file** through a static member of each fixture, `Project`, the path of its `.csproj` under `RepositoryRoot`, as SQL Server's `RepositoryPaths.EndToEndProject` is.
- **Test names**: `<Query>_<Case>_<Result>`, as the SQL Server project's.

## Tasks

### Task 1: the `app` database, the settings and the queries

**Files:** create in each of `tests/DatabaseTests/{MySql,MariaDb}`: `sqlsource.json`, `.sqlfluff`, `EndToEnd/app/schema.sql`, `EndToEnd/app/seed.sql`, `EndToEnd/Queries/Accounts.sql`, `EndToEnd/Queries/Integers.sql` (MySQL also `GetAccountInferred`), `EndToEnd/AccountQueries.cs`, `EndToEnd/IntegerQueries.cs`.  Modify `{MySql,MariaDb}Databases.cs` (`app`, `Project`), `FamilyAliases.cs` (the `global using`).

- [ ] Write the schema and seed (no `DELIMITER`) and the fixtures' `app`.
- [ ] Write the queries, `./format.sh sql`, and the two claims.
- [ ] `tools/sqlfluff.sh --check` passes on the new files.

### Task 2: the script, and the sidecars

**Files:** `tools/describe-end-to-end.sh`.

- [ ] `describe_family` and the two parts, by the spec's eight steps; `ENGINES=(postgres mssql mysql mariadb)`; the head comment.
- [ ] `tools/describe-end-to-end.sh mysql mariadb` writes the four sidecars; no other sidecar changes.
- [ ] Both projects build: the first build of family `Methods` through the generator.  A stubbed arm reached here goes to the manager before the unit grows.

### Task 3: the linked tests

**Files:** create `tests/DatabaseTests/MySqlFamily/EndToEnd/{EndToEndSources,AccountQueryTests,IntegerQueryTests,CheckTests}.cs`, `tests/DatabaseTests/MySql/EndToEnd/InferredParameterTests.cs`.

- [ ] One test per query of the spec's table but the last, asserting the rows' values, `NULL`s included; `TouchAccount` asserts the count and that the seed is unchanged.
- [ ] `CheckTests`: `describe --check` through `CliRun.Real` with `ReleasedDescribers`, expecting `app (<dialect>): <n> same, 0 differ, 0 failed` with `<n>` from `CommittedEntries.Count`.
- [ ] Run both projects on the default and floor images, and MariaDB on 11.4 and 11.8.

### Task 4: the templater

**Files:** `src/sqlfluff-templater-sqlsource/tests/test_examples_parse.py`, the corpus.

- [ ] `NATURAL_DIALECTS` gains `mysql` and `mariadb`.
- [ ] `SQLSOURCE_UPDATE_TEMPLATER_CORPUS=1` run of `TemplatingCorpusTests`; it then passes without the variable; the templater's `pytest` passes.

### Task 5: `docs/architecture/mysql-describer.md`

- [ ] The page, with the spec's twelve sections, from the code of `src/SqlSource.Tool/Describing/MySql/`; its line in `docs/architecture/README.md`; the row of `docs/architecture/AGENTS.md`; `tool.md`'s family paragraph becomes a link; `src/SqlSource.Tool/Describing/MySql/AGENTS.md` links the sections.

### Task 6: documents

- [ ] `tests/DatabaseTests/{MySql,MariaDb}/README.md`: "The end-to-end project", "Writing the sidecars".  `tests/DatabaseTests/MySqlFamily/AGENTS.md`: the `global using` rule and the rule against `DELIMITER`.
- [ ] `tests/DatabaseTests/README.md`, `tools/README.md` ("Recording scripts", "sqlfluff"), `tests/README.md` ("The templater's corpus"), `tools/test-scopes.txt` if a new path needs a line.
- [ ] The outline: 1-6's row is `done`.

### Task 7: validation, review, the projection

- [ ] `./format.sh`, `./pre-commit-validation.sh --full`.
- [ ] `/branch-review:review` until clean.
- [ ] After the PR's green run: the two jobs' times and the projection (fixed costs, seconds per test on default and floor, describer and end-to-end apart, time at 748 and 684 tests) in the PR description and to the manager.

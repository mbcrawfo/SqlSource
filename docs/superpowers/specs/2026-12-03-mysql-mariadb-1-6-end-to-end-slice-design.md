# 1-6 - End to end: describe, build, run

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 1.  **Needs:** 1-5b, and through it 1-2, 1-3b, 1-4 and 1-5a.  **Closes:** nothing; it ends phase 1.

## Goal

In `tests/DatabaseTests/MySql` and in `tests/DatabaseTests/MariaDb`, a `.sql` file is described by the tool against the default image, its sidecar is committed, the generator emits a method for each query in a real build with the dark switch on, and a test calls each method against the container, on the default and the floor image in CI.  `describe --check` finds the committed sidecars true on both images.

It is the first time the switch, the manifest, the describer, the sidecar type, the map, the binder and the driver meet in one build.  A fault of the pipeline shows here and not in phase 5.

## Today

- **After 1-3b** each project has a project file shaped as `Postgres.csproj`, with the generator wired and no `.sql` file, a fixture with the database `fixtures`, its collection, and `FamilyAliases.cs`, through whose two global aliases a file linked from `tests/DatabaseTests/MySqlFamily/` names its project.  `EndToEndEngine.MySql` and `.MariaDb` give each project's `EndToEnd` folder and run a script whole as one command.  `tests/DatabaseTests/Directory.Build.props` turns the switch on.
- **SQL Server's end-to-end project** is the model: `sqlsource.json` at the project's root, `EndToEnd/app/schema.sql` and `seed.sql`, `EndToEnd/Queries/*.sql` with a `.sql.json` beside each, a claim such as `AccountQueries` for each file, `EndToEndSources` for connections, tests that call the generated extension methods, and `CheckTests`, which runs `describe --check` on the real project through `CliRun.Real` with `ReleasedDescribers` and compares the summary with `CommittedEntries.Count`.
- **`tools/describe-end-to-end.sh`** has a function for each engine, which starts a container with `run_docker`, waits for the server, creates each database through the image's client, deletes the sidecars and runs `dotnet run --project src/SqlSource.Tool -- describe --force <project> --connection <database>=<value>`, and a trap that removes the containers.  It runs the tool from source because a project does not build while a sidecar is missing.  0-5 makes it loop over the engines, and 0-7a gives it the default image from the registry.
- **The templater.**  A folder of one SqlSource dialect has a `.sqlfluff` that names sqlfluff's dialect, and a `.sql` file that none covers fails `tools/sqlfluff.sh`.  `test_examples_parse.py` lints the corpus's cases under `repo/examples/` by `NATURAL_DIALECTS`, which holds `postgres` and `mssql`.  Every `.sql` file of the repository is a case of the corpus, which `TemplatingCorpusTests` writes again under `SQLSOURCE_UPDATE_TEMPLATER_CORPUS=1`.
- **Documents.**  `docs/architecture/AGENTS.md` maps each folder of `src/` to its page, and `README.md` beside it has the reading guide.  No `.env` is committed anywhere under `tests/`: the root `.gitignore` leaves one out, and the scripts and tests name each connection with `--connection`.

## Design

### The `app` database

Each project gets `EndToEnd/app/schema.sql` and `seed.sql`, its own files with the same text as the other's.

- `accounts`: `id INT NOT NULL AUTO_INCREMENT PRIMARY KEY`, `name VARCHAR(100) NOT NULL`, `email VARCHAR(320) NULL`, `code CHAR(8) NOT NULL`, `notes TEXT NULL`.  Three rows; the third has no email and no notes.
- `integer_values`: `id INT NOT NULL PRIMARY KEY` and a nullable column of each of `TINYINT`, `SMALLINT`, `MEDIUMINT`, `INT` and `BIGINT`, signed and unsigned.  Row 1 holds each type's largest value, row 2 `NULL` in every column but `id`.
- A file uses no `DELIMITER`, which is the client's and not the server's: the harness runs it through the driver and the script through the client, and it must mean the same in both.

The fixture builds `app` from them with `EndToEndFiles.SchemaAndSeed`, beside `fixtures`.

### Settings and the switch

`sqlsource.json` at each project's root holds `"dialect": "mysql"` or `"mariadb"`, `"database": "app"` and `"output": "Methods"`, each with its comment, and nothing else: every other setting is at its default, so the slice tests the defaults.

Nothing here turns the switch on.  The property of `tests/DatabaseTests/Directory.Build.props` reaches the generator as the compiler-visible property of 1-1a, and reaches the tool in the project's manifest, for the script's run and for `CheckTests` alike.  The environment variable is for a command with no project and is not set.

### The queries

`EndToEnd/Queries/Accounts.sql` and `Integers.sql`, claimed by `AccountQueries` and `IntegerQueries` in each project's `EndToEnd/`.  A parameter is written in camelCase.

| Query | Proves |
|----|----|
| `ListAccounts` | Many rows with no parameter: a `VARCHAR` that is not null and one that is nullable, a `CHAR`, a nullable `TEXT`, and the seed's `NULL`s as nulls |
| `GetAccount -> one` | A declared `int` parameter, and the read of one row |
| `FindAccountsByName` | A declared `varchar(100)` parameter, bound by value |
| `ListIntegerValues` | Each integer type, signed and unsigned, read at its C# type at its largest value, and a row of nulls |
| `TouchAccount -> none` | A statement without rows: `UPDATE accounts SET name = name WHERE id = @accountId`, which leaves the seed as it was |
| `GetAccountInferred -> one`, MySQL only | No declaration: the server's `bigint` reaches the method as a `long` |

MariaDB's file declares every parameter, since its server types none; 2-6 removes the need.  No query uses `SELECT *`, since a table's model needs the table match of 2-1.

### The tests

- **Linked, in `tests/DatabaseTests/MySqlFamily/EndToEnd/`**: `EndToEndSources`, which gives a `MySqlConnection` to `app`; `AccountQueryTests` and `IntegerQueryTests`, one test for each query above but the last, each asserting the values of the rows it reads; and `CheckTests`.  Each project's `FamilyAliases.cs` gains a `global using` of the project's own `EndToEnd` namespace, so a linked test calls `connection.ListAccounts(...)` and names `GetAccountArgs`, and the compiler binds them to that project's generated code.  Two copies of each test were rejected: phase 5 builds some hundreds of tests on this pattern, and the slice is where it is proven.
- **MySQL's own**: `InferredParameterTests`, for `GetAccountInferred`.
- **`CheckTests`** runs `describe --check` on its project with a connection for `app`, as SQL Server's does, and expects `app (<dialect>): <n> same, 0 differ, 0 failed`, with the name of the fixture's dialect member of 1-3b and the count of the committed entries.  It passes on the floor image because no entry of the slice differs between an engine's images; one that did would get a `-- param:` declaration.

### `tools/describe-end-to-end.sh`

`describe_mysql` and `describe_mariadb` each call one helper, `describe_family`, with what differs: the engine, the project, the variable that sets the root password (`MYSQL_ROOT_PASSWORD`, `MARIADB_ROOT_PASSWORD`), the server options the harness's container gives (1-3a), and the image's client and admin programs (`mysql` and `mysqladmin`; `mariadb` and `mariadb-admin`).  The helper:

1. Reads the engine's default image from the registry of 0-7a.
2. Starts it with `run_docker run -d`, the password, `-p 127.0.0.1::3306` and the server options, and keeps the container in the variable the trap removes.
3. Waits, for at most 120 seconds, until the admin program's `ping` answers over TCP on `127.0.0.1`: the image's first server listens on its socket alone.
4. Reads the port with `run_docker port`.
5. Creates the database `app` through the client, then pipes `EndToEnd/app/schema.sql` and `seed.sql` into the client on that database, with `--default-character-set=utf8mb4`; the client stops at the first error.
6. Deletes every `*.sql.json` under the project's `EndToEnd/Queries`.
7. Runs `dotnet run --project src/SqlSource.Tool -- describe --force <project file> --connection "app=Server=127.0.0.1;Port=<port>;User ID=root;Password=<password>;Database=app"`.
8. Removes the container and empties the variable.

The two functions join the loop of 0-5 under the engines `mysql` and `mariadb`, and the head comment gains their part.

### The templater

- `tests/DatabaseTests/MySql/.sqlfluff` sets `dialect = mysql`, and `MariaDb/.sqlfluff` `dialect = mariadb`.  `tools/sqlfluff.sh --check`, which CI runs, then lints the new files through the templater: its first run of those two dialects on files of the repository.  The queries are formatted with `./format.sh sql` before they are described.
- `NATURAL_DIALECTS` gains `"mysql": "mysql"` and `"mariadb": "mariadb"`.  The test reads `repo/examples/` alone, which gets the family's files in 6-1, so the entries wait for them.
- The corpus is written again, and gains a case for each new `.sql` file.  No existing case changes, and the templater's code does not: its dialect pairs already hold both.

### `docs/architecture/mysql-describer.md`

A new page, in the manner of `sqlserver-describer.md`, that says what the code does and names no later unit.  Its sections:

1. An opening paragraph: the one describer of two dialects, what it gives of a query, where it is registered, and that the contract is the PostgreSQL describer's page.
2. **The files**: the table of `Describing/MySql/` and its folders.
3. **The flavour**: the record, its members, and the rule that nothing else asks which engine it is.
4. **The connection**: the forced `IgnorePrepare`, the secrets and the rewrite, the one connection, the reset.
5. **Opening a session**: the text of `open`, how the engine is recognised, the wrong server, the floor.
6. **The calls and their records**: `open` and `prepare`, with a definition's fields.
7. **One describe, step by step**.
8. **Reflection into MySqlConnector**: the members read, `WrittenFor`, the tests that pin it, and what a failure is.
9. **Types**, **Parameters** and **Columns**: the wire's table, the declared grammar, the server's types, the flag.
10. **Errors**: the table at `open`, a later call's error, the diagnostics a describe gives.
11. **What reaches the server**: the rules of 1-5a's table that the code holds.
12. **Fixtures**.

## Tests

- The linked and own tests above, in CI's `test (mysql)` and `test (mariadb)`, on default and floor.
- `TemplatingCorpusTests` passes without the variable, and the templater's `pytest` passes.
- `tools/sqlfluff.sh --check` passes on the new files.
- The golden files, the fixtures and every sidecar of PostgreSQL and SQL Server are unchanged.
- The pull request gives the times of the two jobs and of the run from its one green run.  Means are read from `main` afterwards by the implementation manager, as 0-6 has it.

**Before it asks to push**, the unit runs its database tests on MariaDB's two in-between images, 11.4 and 11.8, locally, by the commands of `tests/DatabaseTests/README.md`, and says so in its pull request: CI runs the default and the floor, and the nightly run comes after the merge.  That is part of "done when".

"Done when": the end-to-end tests are the first item; `describe --check` is `CheckTests`; the outline's table is under Documents.

### The projection

"Done when" gains one thing that this unit alone owns, so that the owner can rule before phase 2 on whether a family job will pass the outline's 12 minutes.  For each of `test (mysql)` and `test (mariadb)`, from the green run and the tests that exist at this unit:

1. The job's fixed costs, the build, the pull and the container's start, as 1-3b gave them, with the seconds the schemas now add, on the default and on the floor.
2. The seconds per test on the default image and on the floor image, from the test report's own durations of the tests that exist at this unit, the describer's and the end-to-end ones apart, since a describe and a generated call cost differently.
3. The job's time at parity: the first figure, plus the second times the count of the project it will match, 748 tests for PostgreSQL's and 684 for SQL Server's, on default and floor.

The pull request gives the three for each job, and says that a few dozen tests are a thin base for the second.  A projection past 12 minutes goes to the owner with the pull request; it does not hold the merge.

## Documents

- `docs/architecture/mysql-describer.md`, new; its line in the reading guide of `docs/architecture/README.md`; the row of `docs/architecture/AGENTS.md`, which now names the page; the paragraph of `tool.md` that 1-4, 1-5a and 1-5b wrote becomes a link.  The rules of `src/SqlSource.Tool/Describing/MySql/AGENTS.md` link the page's sections.
- `tests/DatabaseTests/MySql/README.md` and `MariaDb/README.md`: "The end-to-end project" and "Writing the sidecars".  `tests/DatabaseTests/MySqlFamily/AGENTS.md`: the `global using` rule, and the rule against `DELIMITER`.
- `tests/DatabaseTests/README.md`, `tools/README.md` ("Recording scripts" and "sqlfluff"), `tests/README.md` ("The templater's corpus", where it names the dialects of `test_examples_parse.py`).
- The outline: phase 1's rows are done.

## Out of scope

- Every other query, type and shape of the end-to-end suites, Dapper, repositories, transactions and error paths: 5-3 to 5-5.  The realistic corpus: 5-7 and 5-8.
- Example projects and their part of the script: 6-1.  Anything under `site/`: phase 6.
- A table-named model and `SELECT *`: 2-1 and 3-8.

## Left to the plan

- The seed's values, the names of the tests, and the root password the script gives the container.
- How `CheckTests` finds its project file from the fixture.

## Risks and checks first

- **The first whole build.**  A stubbed arm of 1-1b that a `Methods` file of the family reaches, and that 1-2's corpus did not, fails this build first.  It is filled by its own unit's rule if that is the slice's, and otherwise goes to the owner before this unit grows.
- **The images' client programs.**  Their names and options are from the images' documentation, and the script is run on both default images as part of the work.
- **sqlfluff's `mariadb` dialect** has not parsed a file of the repository.  A query it refuses is rewritten, not ignored: the slice's queries are plain.
- **The linked tests** need both projects' generated names to be equal, which holds while the two `.sql` files name the same queries; the compiler says so when they do not.
- **Time.**  Each new job stays under the outline's 12 minutes now; the projection says whether it will at parity.

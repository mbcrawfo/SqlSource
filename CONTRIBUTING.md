# Contributing to SqlSource

This repository holds SqlSource, a C# source generator that turns the `.sql` files of a project into typed code, and `sqlsource`, the command that describes those queries against a database.  [`docs/architecture/README.md`](docs/architecture/README.md) explains how their code works.  This page is how to set up, build, test, check and pack them.  Each area has a readme with its procedures: [`tests/README.md`](tests/README.md), [`tools/README.md`](tools/README.md) and [`.github/workflows/README.md`](.github/workflows/README.md).  Versioning and releasing are covered in [docs/publishing.md](docs/publishing.md).

## Required tools

| Tool | Version | Notes |
|----|----|----|
| [.NET SDK](https://dotnet.microsoft.com/download) | 10.0.401 or a later 10.x release | Pinned in `global.json` |
| [Docker](https://docs.docker.com/get-started/get-docker/) | Any current release | Runs the pinned lint images used by the scripts in `tools/`, the PostgreSQL that `tests/DatabaseTests/Postgres` and `tests/DatabaseTests/Postgres.Npgsql8` run against, the SQL Server that `tests/DatabaseTests/SqlServer` and `tests/DatabaseTests/SqlServer.SqlClient61` run against, and the MySQL and MariaDB that `tests/DatabaseTests/MySql` and `tests/DatabaseTests/MariaDb` run against |
| [uv](https://docs.astral.sh/uv/) | Any current release | Runs the checks of `src/sqlfluff-templater-sqlsource`, and installs the Python 3.14.7 of its `.python-version` and its virtual environment on the first run |
| `unzip` | Any, on Linux and macOS | `tools/check-package.sh` lists the contents of the packages with it.  Present on macOS and most Linux distributions.  On Windows the script uses Windows' own `tar.exe` instead. |

On Windows, run the scripts and the commands below in Git Bash, which Git for Windows installs, and use Docker Desktop with Linux containers.  [`tools/README.md`](tools/README.md#windows) says what the scripts do there.

CSharpier, ReportGenerator, docfx and Stryker.NET are local .NET tools pinned in `dotnet-tools.json`.  Restore them once after cloning:

```bash
dotnet tool restore
```

## Projects

The two projects that ship are:

- `src/SqlSource` is the source generator, and the package `SqlSource`.  [`docs/architecture/generator.md`](docs/architecture/generator.md) explains how it works.
- `src/SqlSource.Tool` is the `sqlsource` command, a console application that references the generator's project and shares its code, and the package `SqlSource.Tool`.  [`docs/architecture/tool.md`](docs/architecture/tool.md) explains how it works.

The thirteen test projects, the four libraries they share and a stand-in of the tool, which [`tests/README.md`](tests/README.md) describes:

- `tests/SqlSource.Tests` runs every test of the generator.
- `tests/SqlSource.Tests.RoslynFloor` compiles the generator driver tests a second time, on the oldest supported Roslyn.
- `tests/SqlSource.Repository.Tests` runs the checks of the repository's own files: the user docs, the `AGENTS.md` files, the test scopes, the lists of the test review's skill and the library that finds the repository and guards what a test project reads of it, and the tests of `tools/MutationReport`.
- `tests/SqlSource.Tool.Tests` runs the tests of the tool.
- `tests/DatabaseTests/Postgres` runs the PostgreSQL describer against a real server and is the end-to-end project, which builds models and methods from its own queries and runs every described query through its method, and needs Docker.
- `tests/DatabaseTests/Postgres.Npgsql8` writes and reads every mapped type, every NodaTime type, NetTopologySuite's and the JSON types and classes through the generated methods, reads the mapped types through Dapper, and breaks out of a streaming method, on Npgsql 8, the oldest supported driver, and needs Docker.
- `tests/DatabaseTests/SqlServer` runs the tests of SQL Server against a real server and is SQL Server's end-to-end project, which builds models and query methods from its own queries, runs each query through its method, writes and reads every mapped type through the methods, and reads rows through Dapper for the manual's [Dapper guide](site/guides/dapper.md#models-through-dapper), and needs Docker.
- `tests/DatabaseTests/SqlServer.SqlClient61` reads every mapped type through Dapper, writes and reads it, every NodaTime type, NetTopologySuite's and the JSON types and classes through the generated methods, and breaks out of a streaming method, on Microsoft.Data.SqlClient 6.1, the oldest supported driver, and needs Docker.
- `tests/DatabaseTests/MySql` starts a MySQL on its pinned image and runs the tests of both MySQL and MariaDB, which it compiles from `tests/DatabaseTests/MySqlFamily/`, and needs Docker.
- `tests/DatabaseTests/MariaDb` does the same on MariaDB, and needs Docker.
- `tests/DatabaseTests/QueryMethodAllocation` runs the allocation tests of the generated methods of both engines against hand-written ADO.NET, needs Docker, and is run by the nightly alone.
- `tests/DatabaseTests/Postgres.SyncAsync` runs each synchronous query method of the PostgreSQL end-to-end project beside its asynchronous twin and compares what the two do, needs Docker, and is run by the nightly alone.
- `tests/DatabaseTests/SqlServer.SyncAsync` does the same for SQL Server's end-to-end project, needs Docker, and is run by the nightly alone.
- `tests/SqlSource.Repository`, `tests/SqlSource.Testing`, `tests/DatabaseTests/TestHarness` and `tests/SqlSource.Tool.Testing` are the libraries of test helpers, which hold no tests.
- `tests/DatabaseTests/SqlServer.ClrType` is a CLR type of a user's own assembly, built for .NET Framework 4.8, which `tests/DatabaseTests/SqlServer` loads into a server, and for .NET 10, which SqlClient reads the type through; it holds no tests.
- `tests/SqlSource.Tool.StandIn` is a stand-in of the `sqlsource` tool, which the tests of the online build in `tests/SqlSource.Tool.Tests` give a real build as its command.

`tools/MutationReport` is a console program that compares the reports of two mutation runs, which [`tools/mutation-test.sh`](tools/README.md#mutation-testing) runs, and prepares [the evidence of a test review](tools/README.md#the-test-reviews-commands); it builds with the solution and is never packed.

`src/sqlfluff-templater-sqlsource` is the sqlfluff templater, a Python project that is published to PyPI and is not part of the solution.  Run its checks in its folder; the first `uv run` creates its virtual environment:

```bash
uv run --locked --directory src/sqlfluff-templater-sqlsource ruff check
uv run --locked --directory src/sqlfluff-templater-sqlsource ruff format --check
uv run --locked --directory src/sqlfluff-templater-sqlsource pytest
```

CI also tests it on the lowest sqlfluff it allows and on the newest, which a run of the script does not; the command of the lowest is in [its `AGENTS.md`](src/sqlfluff-templater-sqlsource/AGENTS.md).  Its corpus is written by a test of the solution, and [`tests/README.md`](tests/README.md#the-templaters-corpus) has the command that writes it.

`site/` is the user manual, which docfx builds into the site published at `https://mbcrawfo.github.io/SqlSource/`: the landing page, `site/index.md`, the errors, `site/diagnostics.md`, and three folders, `site/start/`, `site/guides/` and `site/reference/`, each with the `toc.yml` that is its sidebar.  `tools/build-site.sh` builds it into `artifacts/site`, and docfx serves it at `http://localhost:8080` to read it before a pull request:

```bash
dotnet docfx site/docfx.json --serve
```

`examples/PostgresExamples` shows a user SqlSource with PostgreSQL and Dapper, and `examples/SqlServerExamples` with SQL Server and Dapper; they build with the solution and hold no tests.

## Build, test and run

```bash
dotnet build SqlSource.slnx
dotnet test --solution SqlSource.slnx
```

This runs every test project but the three that the nightly alone runs, the two PostgreSQL projects on the default PostgreSQL image, the two SQL Server projects on the default SQL Server image and the MySQL and MariaDB projects on theirs.  The first run of the PostgreSQL projects on a PostgreSQL image also builds [their PostGIS image](tests/DatabaseTests/Postgres/README.md#the-postgis-image) on it, which takes a minute or two and needs to reach PostgreSQL's package sources, `apt.postgresql.org` and `apt-archive.postgresql.org`.  CI also runs `tests/DatabaseTests/Postgres` on PostgreSQL 14, the oldest supported:

```bash
SQLSOURCE_TESTS_POSTGRES_IMAGE=postgres:14.24 dotnet test --project tests/DatabaseTests/Postgres
```

and `tests/DatabaseTests/SqlServer` on SQL Server 2017, the oldest supported, through the variable `SQLSOURCE_TESTS_SQLSERVER_IMAGE`:

```bash
SQLSOURCE_TESTS_SQLSERVER_IMAGE=mcr.microsoft.com/mssql/server:2017-CU31-GDR19-ubuntu-18.04 dotnet test --project tests/DatabaseTests/SqlServer
```

and `tests/DatabaseTests/MySql` on MySQL 8.4 and `tests/DatabaseTests/MariaDb` on MariaDB 10.11, the oldest supported, through `SQLSOURCE_TESTS_MYSQL_IMAGE` and `SQLSOURCE_TESTS_MARIADB_IMAGE`:

```bash
SQLSOURCE_TESTS_MYSQL_IMAGE=mysql:8.4.13.1 dotnet test --project tests/DatabaseTests/MySql
```

```bash
SQLSOURCE_TESTS_MARIADB_IMAGE=mariadb:10.11.20 dotnet test --project tests/DatabaseTests/MariaDb
```

The default SQL Server image is `mcr.microsoft.com/mssql/server:2025-CU9-GDR1-ubuntu-24.04`.  The nightly run, `.github/workflows/nightly.yml`, runs `tests/DatabaseTests/Postgres`, `tests/DatabaseTests/SqlServer` and `tests/DatabaseTests/MariaDb` on every supported line between the oldest and the default, PostgreSQL 15 to 17, SQL Server 2019 and 2022 and MariaDB 11.4 and 11.8, with the images it names in the same variables; MySQL has no line between its two.  SQL Server's images are built for x64 alone, and on Apple silicon Docker runs them under emulation: the first run takes minutes while each image is pulled.  The SQL Server tests' readme has [the images and how a tag is moved](tests/DatabaseTests/SqlServer/README.md#the-images).

The PostgreSQL tests' readme has the procedures of that project: [moving to a new image minor](tests/DatabaseTests/Postgres/README.md#the-image), [re-recording the describer's fixtures](tests/DatabaseTests/Postgres/README.md#the-describers-fixtures) with `tools/record-fixtures.sh postgres`, [adding a realistic case](tests/DatabaseTests/Postgres/README.md#the-realistic-corpus), writing its sidecar with `tools/describe-end-to-end.sh`, and [writing the sidecars of the end-to-end project, the realistic cases and the examples again](tests/DatabaseTests/Postgres/README.md#writing-the-sidecars) with `tools/describe-end-to-end.sh`.  The SQL Server tests' readme has [adding a realistic case](tests/DatabaseTests/SqlServer/README.md#adding-a-case), [re-recording the describer's fixtures](tests/DatabaseTests/SqlServer/README.md#the-describers-fixtures) with `tools/record-fixtures.sh mssql`, whose run with no engine records every engine's, and [writing the sidecars of its end-to-end project, its realistic cases and its examples again](tests/DatabaseTests/SqlServer/README.md#writing-the-sidecars) with `tools/describe-end-to-end.sh mssql`; a run of it with no engine writes every engine's sidecars.  The MySQL and MariaDB tests' readmes have [writing the sidecars of MySQL's end-to-end project](tests/DatabaseTests/MySql/README.md#writing-the-sidecars) with `tools/describe-end-to-end.sh mysql`, and [MariaDB's](tests/DatabaseTests/MariaDb/README.md#writing-the-sidecars) with `tools/describe-end-to-end.sh mariadb`.  To [add a fixture project](tests/README.md#fixture-projects), see `tests/README.md`.

To run the tool from its source:

```bash
dotnet run --project src/SqlSource.Tool -- describe
```

To collect coverage and build its report:

```bash
dotnet test --solution SqlSource.slnx --results-directory artifacts/test-results --coverage --coverage-output-format cobertura
dotnet reportgenerator '-reports:artifacts/test-results/*.cobertura.xml' -targetdir:artifacts/coverage -reporttypes:Html '-assemblyfilters:+SqlSource;+SqlSource.Tool'
```

Each test project writes its own Cobertura file, and the report merges them.  It is `artifacts/coverage/index.html`.  The allocation tests of `tests/DatabaseTests/QueryMethodAllocation` skip under coverage and run only in the nightly; its readme has the command.  The comparisons of `tests/DatabaseTests/Postgres.SyncAsync` and `tests/DatabaseTests/SqlServer.SyncAsync` run only in the nightly too, and their readmes have the commands.

To see which changes to a folder's code its tests would not notice, run a mutation test of it with the tests of that folder, which takes minutes and is no check:

```bash
tools/mutation-test.sh generator --tests 'FullyQualifiedName~SqlSource.Tests.Parsing.' 'Parsing/**/*.cs'
```

[`tools/README.md`](tools/README.md#mutation-testing) says what the report holds, how two reports are compared and what the results cannot be trusted for.

A change to what the generator writes updates the golden corpus, as [`tests/README.md`](tests/README.md#the-golden-corpus-of-query-methods) says.

## Pack

```bash
dotnet pack SqlSource.slnx --output artifacts/packages
```

This builds in `Release` and writes two packages with one version, `artifacts/packages/SqlSource.<version>-dev.nupkg` and `artifacts/packages/SqlSource.Tool.<version>-dev.nupkg`.  Three scripts then check them, each with the folder as its argument, and [`tools/README.md`](tools/README.md#package-checks) says what each proves:

- `tools/check-package.sh` checks what the two packages hold.
- [`tools/check-package-install.sh`](tools/README.md#check-package-installsh) installs the generator's package into a consumer project, builds it and runs it, publishes a web project that references it, builds a project of two target frameworks with a stand-in for the tool, and installs the packed tool into a project of one query and builds it under each value of `SqlSourceOnline`.
- `tools/check-tool-install.sh` installs the tool the way a user does and runs it.

## Checks

Run the checks before committing.  CI runs all of them on every pull request but RoslynFloor's tests, and `--full` runs them all locally:

```bash
./pre-commit-validation.sh
./pre-commit-validation.sh --full
```

It verifies formatting, runs the [linters](tools/README.md#linters), checks the templater's Python, builds the manual's site, builds the solution, runs the tests, checks the two packages, installs the generator's into a project and installs the tool.  It never rewrites files, runs every step even when one fails (the tests and the three package checks are skipped if the build fails), and ends with a summary of what passed, failed and was skipped.

A plain run checks only what the uncommitted change (staged, unstaged and untracked) can affect:

- Formatting is limited to the changed `.cs` files, and skipped when none changed; a change to `format.sh` or to a file that configures the formatters checks everything.
- editorconfig-checker always runs.  shellcheck and shfmt run when a shell script or `.editorconfig` changed, actionlint when a workflow or `tools/actionlint.sh` changed, the site's build when a file under `site/`, `dotnet-tools.json` or `tools/build-site.sh` changed, the templater's three checks when a file under `src/sqlfluff-templater-sqlsource/` changed, sqlfluff when a `.sql` file, a `.sqlfluff`, `.sqlfluffignore`, a `sqlsource.json`, `tools/sqlfluff.*` or a file under the templater's folder changed, and the three package checks when a change can alter what is packed or how the packages are checked.  A path under the templater's folder, its corpus included, never sets off the package checks.
- The build and the tests that need no container always run.  An engine's container test projects, such as PostgreSQL's or SQL Server's, run only when the change can reach them.  [`tools/test-scopes.txt`](tools/README.md#test-scopes) decides which engines a path can reach: its scope is `none`, `all` or a list of engines.
- A clean tree, a change to `pre-commit-validation.sh` or to `tools/platform.sh`, which it sources, a path of a kind the script does not know and a failing `git` command each make the run full.

`--full` runs everything; no push needs it, but it finds a failure before CI does.  A partial run says so at its end.  `--plan [path ...]` prints what a run would do and why, for the uncommitted change or for the paths given, and runs nothing.

`format.sh` rewrites C# and project files with `dotnet format style`, `dotnet format analyzers` and CSharpier, the templater's Python with ruff, and the `.sql` files with sqlfluff, and `format.sh --check` reports what it would change and rewrites nothing.  Either takes part names, `style`, `analyzers`, `csharpier`, `ruff` or `sql`, to run only those parts, and `-- file ...` after them to limit the run to those files; CI runs `style` with `csharpier`, and `analyzers`, as two steps of one job.  [`tools/README.md`](tools/README.md#formatting) has the form.  Format a `.sql` file before you describe it, since formatting changes its hash: `./format.sh sql` formats them all, and [`tools/sqlfluff.sh`](tools/README.md#sqlfluff) one file or folder.

Both `pre-commit-validation.sh` and `format.sh --check` restore packages in locked mode, as CI does, so a `packages.lock.json` that no longer matches its project fails the check.  After changing a package reference or version, update the lock files and commit them:

```bash
dotnet restore SqlSource.slnx
```

## Continuous integration

CI runs the same checks as `pre-commit-validation.sh --full` on Linux, in at most ten parallel jobs, but the tests of `tests/SqlSource.Tests.RoslynFloor`, which only the nightly runs: each group of test projects has a runner of its own, and one job merges their coverage.  Each engine's job pulls its test images in a step of its own, with `tools/pull-test-images.sh`, runs the engine's projects on the default image, and then its first project again on the oldest supported image: `tests/DatabaseTests/Postgres` on PostgreSQL 14, `tests/DatabaseTests/SqlServer` on SQL Server 2017, `tests/DatabaseTests/MySql` on MySQL 8.4 and `tests/DatabaseTests/MariaDb` on MariaDB 10.11.  The `ci` job is the one required check on `main` and `integration/*` branches.  `nightly.yml` runs the tests that need no container, the three package checks and the templater's tests on Windows and macOS every night, and `tests/DatabaseTests/Postgres` on PostgreSQL 15 to 17, `tests/DatabaseTests/SqlServer` on SQL Server 2019 and 2022 and `tests/DatabaseTests/MariaDb` on MariaDB 11.4 and 11.8 on Linux, RoslynFloor's tests on Linux, and the allocation tests and the comparison of each synchronous method with its asynchronous twin on each engine's default image, and by hand on a branch:

```bash
gh workflow run nightly.yml --ref <branch>
```

[`.github/workflows/README.md`](.github/workflows/README.md) has each workflow, its artifacts and [the nightly run](.github/workflows/README.md#nightly).

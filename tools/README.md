# Tools

This folder holds the scripts that `pre-commit-validation.sh` and `.github/workflows/build.yml` run, the consumer project that one of them installs the package into, the file that says which database tests a change can skip, a script that builds the manual's site, a script that pulls the test images, the script that gives the templater its version, two recording scripts and the script and program of mutation testing and of the test review, none of which is a check.  [`CONTRIBUTING.md`](../CONTRIBUTING.md) says when to run them; [`AGENTS.md`](AGENTS.md) holds the traps of changing them.

## Windows

Every script runs under Git Bash on Windows as well, through the conversions of `tools/platform.sh`, which each script that needs them sources and which do nothing on Linux and macOS.  Git Bash rewrites an argument that looks like a Unix path into a Windows path before it starts a Windows program, so `docker` would get `C:/Program Files/Git/mnt` for a container's `/mnt`: `run_docker` runs `docker` with that rewriting off.  It never rewrites a path written into a file, such as a `nuget.config`, and inside an argument's value it rewrites some and not others: `-p:Name=/tmp/x`, but not a path after a `;`, as in `-flp:v=diag;logfile=/tmp/x`, or inside `%22`.  So every such path goes through `native_path`, which gives the spelling a Windows program reads, `C:/Users/...`; `windows_path` gives the one such a program prints, for comparing with what it wrote.  `on_windows` tells the systems apart.  `ScriptPortabilityTests` of `tests/SqlSource.Repository.Tests/Validation/` fails, on any system, on a script that calls `docker` or hands over such a path without them.

A script that runs `dotnet` in a home of its own calls `use_dotnet_home` of `tools/platform.sh` with the folder, on any system.  The first run of `dotnet` in a home adds the home's tools folder to the user's `Path` on Windows, where it stays after the folder is deleted, and creates the HTTPS development certificate of a user who has none.  The function sets `DOTNET_ADD_GLOBAL_TOOLS_TO_PATH` and `DOTNET_GENERATE_ASPNET_CERTIFICATE` to `0` before `DOTNET_CLI_HOME`.  `DotnetHomesTests` of `tests/SqlSource.Repository.Tests/Validation/` fails when its lines are not those three, and on any other script that names `DOTNET_CLI_HOME` or `USERPROFILE` outside a comment line, even one that only reads it.

## Linters

Each linter script runs its tool from a pinned Docker image, so they need Docker:

| Script | Checks |
|----|----|
| `tools/editorconfig-checker.sh` | Every file against `.editorconfig` |
| `tools/shellcheck.sh` | Shell scripts, with ShellCheck |
| `tools/shfmt.sh --check` | Shell script formatting; without `--check` it rewrites the files |
| `tools/actionlint.sh` | GitHub Actions workflows |
| `tools/sqlfluff.sh --check` | The `.sql` files, with sqlfluff and the templater; without `--check` it fixes them, as [sqlfluff](#sqlfluff) says |

## The site

`tools/build-site.sh` builds the manual, `site/`, into `artifacts/site` with docfx, the local tool of `dotnet-tools.json`, so it needs `dotnet tool restore` first.  Any docfx warning fails it: a link to a page or an anchor that is not there.  It also fails when the output holds a page built from an `AGENTS.md` or a `CLAUDE*.md`, which `site/docfx.json` excludes.  The step `Build the site` of the `checks` job of `.github/workflows/build.yml` runs it on every pull request, and `.github/workflows/docs.yml` before it publishes the site.

## Package checks

The three package checks look at what `dotnet pack SqlSource.slnx --output artifacts/packages` wrote.  Each takes that folder as its argument.

### `check-package.sh`

```bash
tools/check-package.sh artifacts/packages
```

This checks what the two packages hold.  `SqlSource`: the generator under `analyzers/`, `build/SqlSource.props`, `build/SqlSource.targets`, `build/SqlSource.AfterSdk.targets` and `buildMultiTargeting/SqlSource.targets`, the readme, and nothing under `lib/`.  `SqlSource.Tool`: the tool under `tools/net8.0/any/` with the generator's assembly, Roslyn, the library that reads a solution, Npgsql with `Npgsql.NetTopologySuite`, NetTopologySuite and `NetTopologySuite.IO.PostGis`, which its PostgreSQL describer registers to bind a PostGIS parameter, and Microsoft.Data.SqlClient beside it, SqlClient's copies for Unix and Windows and its native SNI for Windows under `runtimes/`, MySqlConnector, one managed assembly with nothing under `runtimes/`, `DotnetToolSettings.xml`, the readme, which is `src/SqlSource.Tool/README.md`, and no documentation file of an assembly.  It fails when the two have different versions.  Without an argument it packs both into a temporary folder first.

### `check-package-install.sh`

```bash
tools/check-package-install.sh artifacts/packages
```

This installs the package the way a consumer does, and runs the tool's package through the build.  It copies the project in `tools/package-install` to a temporary folder outside the repository, adds the package to it with `dotnet add package` from a feed that holds nothing else, builds and runs it, and compares what it prints with `tools/package-install/expected-output.txt`.

The project's files are these.  `Consumer.csproj` and `Directory.Build.targets` are its MSBuild files, `sqlsource.json` is its settings file, `Queries.cs` has the type that the generator fills from the `.sql` files of `Queries/`, and `Program.cs` prints one line for each thing it checks.  The project uses a constant, a method with tokens, the generator parameters and the dialect, each in the settings file and in a file header with the markers `-- generator:` and `-- dialect:`, and a dialect with an option, so it fails when the generator, either MSBuild file or the settings file does not reach a consumer.  The settings file sets `"root": true`, since the copy is outside the repository, `output` to `Sql`, so its queries need no sidecar, and `memberLocation` to `class`, so that their members are on the type `Queries`, which `Program.cs` reads.

Its `Directory.Build.targets` has a target that adds a `.sql` file while the build runs, whose header names its dialect.  The SDK imports that file after the targets of a package, so the project also fails when a file that a target adds does not reach the generator.

The script then asks the project what the `sqlsource` tool asks one.  `SqlSourceImported` must be `true`, which shows that NuGet imported the package's props.  The target `SqlSourceWriteManifest`, run by name, must write a manifest that starts with its version, lists a `.sql` file, holds a `Settings` line with the full path of the copy's `sqlsource.json`, and does not list `Queries/AddedByATarget.sql`, the file that `Directory.Build.targets` adds from a hook of the build.  A target that is run by name does not run that hook, which is [TD-0025](../docs/tech-debt/TD-0025-manifest-misses-a-file-that-a-build-hook-adds.md); the build of the consumer compiled the file, and `expected-output.txt` has its query.

It then deletes a `.sql` file the project uses and builds again, and fails unless that build reports the missing member: an incremental build must notice that a file is gone.

Then it writes a web project, of `Microsoft.NET.Sdk.Web`, that references the package and has a `.sql` file, its sidecar and a settings file, `sqlsource.json`, publishes it, and fails when any of them is in its `bin` folder or in what `dotnet publish` wrote.  The Web SDK copies a `.json` file to both unless the package says otherwise, and the consumer, of the plain SDK, copies none.  The project claims no file, so the sidecar can be empty, and the settings file sets nothing.  Two builds use a stand-in for the `sqlsource` tool, a shell script that logs its arguments, so the script clears `CI`, `TF_BUILD`, `TEAMCITY_VERSION`, `JENKINS_URL`, `GITHUB_ACTIONS`, `SQLSOURCE_LOG` and `SQLSOURCE_CONNECTION*` first, since CI sets the first of them and that turns the online build off.  The first rebuilds the consumer, which has no connection and does not set `SqlSourceOnline`, and fails when the tool ran or the build warned.  The script sets `DOTNET_CLI_UI_LANGUAGE` to `en` for every run of `dotnet`, since it reads MSBuild's own lines, which are in the language of the user's interface.

Then it writes a library of two target frameworks, `netstandard2.1;net10.0`, which share the SDK's reference assemblies so that the restore still needs no other feed (an SDK from Windows' installer has no reference pack of `netstandard2.1`, and there that one package comes from nuget.org, mapped so that nothing else does), and builds it with `SqlSourceOnline=true`.  NuGet imports `buildMultiTargeting/SqlSource.targets` only for a package reference, so this is the one test of that file.  The script fails unless the stand-in ran once, with the manifest of `netstandard2.1` and then that of `net10.0`, and the log of the build shows the outer build's `SqlSourceRunOnlineBeforeDispatch` finished before `DispatchToInnerBuilds` started, and both frameworks produced a DLL.  Without that file in the package an inner build still runs the tool once, so the order in the log is what fails.

Last, it runs the packed tool through the build, with no database.  The folder must hold `SqlSource.Tool.<version>.nupkg` of the generator's version beside it, and the script fails naming the file when it does not.  It writes a library of one query, `GetUser`, whose `Users.sql` and `Users.sql.json` it copies from `examples/PostgresExamples/Models/`, since `tools/describe-end-to-end.sh` keeps that entry current for the tool's describer revision, with a settings file of the dialect `postgres` and `TreatWarningsAsErrors`.  It installs the tool into it with `dotnet new tool-manifest` and `dotnet tool install` from the same feed, under a home of its own, which `use_dotnet_home` of `tools/platform.sh` sets ([what it turns off](#windows)), since dotnet caches where the local tool of a version is and would otherwise run a tool of the same version installed before.  Then, each failing with its own line:

- `dotnet sqlsource --version` prints the package's version.
- With a `.env` that holds no key the tool reads, which would start the tool under `auto`, a build with `SqlSourceOnline` `false` passes, and its detailed log holds no `describe --manifest`, so the tool did not run.
- With the same `.env` and `SqlSourceOnline` unset, so `auto`, the build passes and its detailed log holds the tool's `sqlsource: summary:` line, since a current entry needs no connection.
- The script changes the SQL of `GetUser`, so that its entry is stale.  `dotnet sqlsource describe` must exit with 1 and report `SQLSRC213` at `Users.sql`, and the build under `auto` must fail, show the tool's line `sqlsource: offline: no connection for postgres; the build uses the committed sidecars` and report the generator's `SQLSRC244` at `Queries/Users.sql`.
- Without the `.env`, a build with `SqlSourceOnline` `true` must fail with the tool's `SQLSRC213` at `Users.sql`, on one line that ends with its `see:` link, and no `MSB3073` of Exec.
- `dotnet sqlsource replay` of `tests/SqlSource.Tool.Tests/Fixtures/Bundles/postgres/select-left-join`, a committed folder of a bug-report bundle, exits with 0 and prints `sqlsource: reproduced: the pipeline gives this answer`.  A replay needs no database, project or MSBuild, so this shows that the packed tool carries what a replay needs.

Every check reads a line that only the real tool writes.  Without an argument the script packs both packages first.

### `check-tool-install.sh`

```bash
tools/check-tool-install.sh artifacts/packages
```

This installs the tool the way a user does: `dotnet tool install` into a temporary folder outside the repository, from a feed that holds nothing else.  It then runs `sqlsource --version` and compares it with the package's version, runs `sqlsource --help`, and runs `sqlsource describe` in an empty folder, which must exit with 1 and report `SQLSRC201`.  Then it writes a project of one `mssql` query beside SqlSource's MSBuild files, copied from `src/SqlSource/build/`, with a settings file that sets `"root": true`, the dialect `mssql` and the database `orders`, never restored, and describes it with a connection to the port 1 of the machine, which refuses: the run must exit with 1 and report `SQLSRC224` with the text that SqlClient could not reach the server, or on Windows that the connection timed out, since SqlClient retries a refused port there until the timeout ends, and on macOS and Linux either text, since SqlClient on macOS does one or the other from one run to the next and on Linux times out when the machine is too busy to end its last try in time, and no `SQLSRC200`.  SqlClient is loaded only to connect, and the copy outside `runtimes/` is a stub that throws on any use, which the tool reports as `SQLSRC224` with another text, so this shows that the copy for the platform loads.  A tool's package carries everything the tool loads, so this is what shows that all of it is there.

Last, it runs `sqlsource --version` again with `DOTNET_ROLL_FORWARD` set to `LatestMajor`, which starts the tool on the newest runtime the machine has.  The tool targets .NET 8 and rolls forward on a machine that has only a later one, and this proves it wherever the script runs.  Without an argument the script packs first.

## Formatting

`format.sh` is at the root of the repository, and `pre-commit-validation.sh` runs it as `format.sh --check style analyzers csharpier`.  It runs ruff itself, in the steps `templater lint`, `templater format` and `templater tests` (with `pytest`), when a file under `src/sqlfluff-templater-sqlsource/` changed, and sqlfluff, as `tools/sqlfluff.sh --check` in the step `sqlfluff`, when a `.sql` file, a `.sqlfluff`, `.sqlfluffignore`, a `sqlsource.json`, `tools/sqlfluff.*` or a file of the templater changed.

```bash
./format.sh [--check] [style|analyzers|csharpier|ruff|sql ...] [-- file ...]
```

Without `--check` it rewrites files in place.  The part names choose which of `dotnet format style`, `dotnet format analyzers`, CSharpier, `ruff` and `sql` run, always in that order, and all five run when none is given.  The `sql` part runs [`tools/sqlfluff.sh`](#sqlfluff), or with `--check` `tools/sqlfluff.sh --check`, on every `.sql` file that the sqlfluff settings reach, and ignores the files after `--`.  The `ruff` part runs `uv run --locked ruff check --fix` and `uv run --locked ruff format` in `src/sqlfluff-templater-sqlsource`, or with `--check` `ruff check` and `ruff format --check`, so it needs uv, and fails on a stale `uv.lock` instead of rewriting it.  Files after `--`, as paths from the repository root, limit the three C# parts to those files: the two `dotnet format` parts take them as `--include`, and CSharpier checks them in place of the tree; `ruff` ignores them.  That is how a pre-commit run checks only the `.cs` files that changed.  `--` with no file after it is a usage error.

## sqlfluff

`tools/sqlfluff.sh` formats and lints the repository's `.sql` files with sqlfluff and the `sqlsource` templater, so it needs Docker.  It builds an image with `tools/sqlfluff.Dockerfile` from the pinned sqlfluff image of the script, with the templater installed from `src/sqlfluff-templater-sqlsource`, so each run uses the templater of the checkout; Docker's cache builds it again only when the templater's package changes.

```bash
tools/sqlfluff.sh [--check] [-- argument ...]
```

Without arguments it runs `sqlfluff fix .`, which rewrites every file it can fix and reports what it cannot.  `--check` runs `sqlfluff lint .`, which fails on any finding.  The arguments after `--` replace both, so `tools/sqlfluff.sh -- fix examples/PostgresExamples/Models/Users.sql` formats one file and `tools/sqlfluff.sh -- lint examples` lints one folder.

sqlfluff runs from the root of the repository, so what it reads and how is set by files, as a hand run of `sqlfluff` would read them:

- `.sqlfluff` at the root sets the templater, the line length and the rules that the test SQL breaks on purpose.  It sets no dialect.
- A `.sqlfluff` in each folder of one SqlSource dialect sets the sqlfluff dialect that suits it, `postgres`, `tsql`, `mysql` or `mariadb`.  A `.sql` file in a folder that none covers fails the run with "No dialect was specified", so a folder of a new dialect adds its own.
- `examples/.sqlfluff` clears the root's list of rules, so the examples meet every rule.  What an example exists to show is marked with `-- noqa: <rule>` and the reason.
- `.sqlfluffignore` leaves out the worktrees under `.claude/`, build output, the templater's project, the fixtures whose text the tests depend on, and the files no sqlfluff dialect reads, each with its reason.

Formatting a query changes its hash, so a query is formatted before `tools/describe-end-to-end.sh` describes it, and a sidecar described before is stale.

## Test scopes

`tools/test-scopes.txt` says which database test projects a change to a path can affect.  `pre-commit-validation.sh` reads it to skip an engine's container test projects, such as PostgreSQL's (`tests/DatabaseTests/Postgres` and `tests/DatabaseTests/Postgres.Npgsql8`) SQL Server's (`tests/DatabaseTests/SqlServer` and `tests/DatabaseTests/SqlServer.SqlClient61`), MySQL's (`tests/DatabaseTests/MySql`) or MariaDB's (`tests/DatabaseTests/MariaDb`), when nothing in the uncommitted change reaches them, and the tests read it to check that a skip is safe.  `--full` ignores it, and so does CI.  Neither the script nor `TestScopes` names an engine, so an engine is added by its lines in the file alone.

Blank lines and lines that start with `#` are ignored.  Every other line is one of three, its words separated by spaces:

- `engine <name>` declares an engine.  The name is a lower-case letter, then lower-case letters and digits, since the script builds the names of its variables from it, and is none of `none`, `all`, `both`, `engine` and `project`.  A name is declared above its first use, so each reader goes through the file once.
- `project <engine> <path>` names a container project's `.csproj` and the one engine that runs it.  The container projects that the script runs are the only ones listed, and every other test project always runs.
- `<scope> <pattern>`: the scope is `none` (no engine's projects), `all` (every engine's, those declared later included), or declared engines joined by commas with no space, such as `postgres,sqlserver`.  The pattern is a path from the repository root, with `/` as the separator.  `*` matches any run of characters, `/` included, and every other character is literal.  A pattern with `?`, `[`, `]`, `\`, `(`, `)`, `!`, `+` or `@` in it is refused, since bash would read them as glob characters, as an escape or as an extended glob operator.

The first scope line whose pattern matches a path decides that path's scope, so an exception goes before the broad line it carves out of.  A path that no line matches is `all`.  The engines that run are the union over every changed path: a change to `tests/DatabaseTests/MySqlFamily/`, whose tests both MySQL's and MariaDB's projects compile, runs both.  A change to the file itself runs every engine.

A line whose scope is a list of engines names one of two things:

- A folder, as `<folder>/*` with no other `*`, when everything under it is the code of those engines alone, as `postgres src/SqlSource.Tool/Describing/Postgres/*`.
- One file, with no `*`, of a folder that other engines' code shares, such as `src/SqlSource/Generation/Types/Maps/` or `tests/DatabaseTests/TestHarness/`, and only after its callers are read: a use from another engine's path whose behaviour depends on the file leaves the line out.  A use that needs only that the file compiles does not, since the build always builds every project: SQL Server's `RealisticSamplesTests` builds a `PostgresType` only as a type of another engine, and `PostgresType.cs` keeps its `postgres` line.

It never names files of a shared folder by a part of their name, such as `Snapshot/Postgres*`, which would scope a file nobody has read, so a new file in a shared folder falls to `all` until it gets its line.  An `all` line records a file whose name says one engine and whose code does not, so that nobody narrows it by its name, as `all tests/DatabaseTests/TestHarness/SqlServerStart.cs`.  A wrong narrow line costs a failure found in CI, which runs every engine, never a test that did not run.

To change it, edit the file and run the tests; `tests/SqlSource.Repository.Tests/Validation/` checks:

- Every line parses, with the line's number in the message of one that does not (`TestScopesTests`).
- Every pattern matches at least one file of the repository, so a renamed folder or file cannot leave a dead line behind; every declared engine has a project, and every project's own `.csproj` has a scope that runs it; the project lines are exactly the test projects of the solution under `tests/DatabaseTests/` whose `.csproj` is not `none`; and a line of a list of engines names a folder as `<folder>/*` or one file (`TestScopesFileTests`).  That the folder is wholly those engines' code, and that the file's callers were read, stays with the reviewer.
- `pre-commit-validation.sh` names no declared engine outside its comments (`ValidationScriptTests`).
- Every file that a container project includes from outside its own folder, a linked file, a referenced project or an import, has a scope that runs that project (`ContainerProjectInputsTests`).  The check reads the project's `.csproj`, every `Directory.Build.props` and `Directory.Build.targets` from its folder up to the root, and every project under `tests/` that it references, directly or not, with the `Directory.Build` files above that project, and every file under `tests/` that an import of any of those names, `tests/Fixtures.props` among them.  A project that links a file whose scope does not run it fails there.
- In a container project, `RepositoryRoot.Path` throws when the path, or a file below it, has a scope that would let a change to it skip that project (`RepositoryRootTests`).  A read that bypasses `Path` is not caught, which is why [`tests/AGENTS.md`](../tests/AGENTS.md) forbids it.  [`tests/README.md`](../tests/README.md#reading-the-repository) says what to do when `Path` throws.

`pre-commit-validation.sh --plan <path> ...` prints what a run would do for those paths and runs nothing, which shows the effect of a line.

## The registry of images

`tools/pinned-images.sh` is the scripts' reading of `tests/DatabaseTests/TestHarness/pinned-images.txt`, the one registry of the images the tests run ([the images](../tests/DatabaseTests/README.md#the-images)), sourced from the repository's root by each script below that names an image or the PostGIS package, so that none reads one out of a `.cs` file.  `pinned_images <engine> <role>` prints the images of an engine, by its name in `tools/test-scopes.txt`, of a role, `default`, `floor` or `between`, one a line, and fails naming the file when an engine has no `default` or no `floor`; `postgis_package` prints the PostGIS package.  Both read the file with `awk`, as `PinnedImages` of `tests/SqlSource.Repository` reads it in C#, and drop a carriage return.  Its scope in `tools/test-scopes.txt` is `tools/platform.sh`'s, `postgres`, since `PostgisImageScriptTests` of `tests/DatabaseTests/Postgres` copies both.

## Pulling the test images

`tools/pull-test-images.sh [engine ...] [image ...]` is a step of the legs of the `test-database` matrix of `build.yml` and of the engine jobs of `nightly.yml`, `test-postgres`, `test-sqlserver` and `test-mariadb`, and no check, and `pre-commit-validation.sh` does not run it.  An argument that holds `:` or `/`, as every pinned image does, is an image; any other must be an engine that `tools/test-scopes.txt` declares, or the script prints its usage and exits 2 before it pulls.  It runs `docker pull` once for the default image of each engine named, or of every declared engine when none is named, which it reads from the registry with `pinned_images`, and fails for an engine with no default there before it pulls; then once for each image given, and prints `<image>: <n> s` for each.  Each of those jobs runs it after its build with its engine and its other images, the floor in `build.yml` and the images between the floor and the default in `nightly.yml`, under a limit of a few minutes, and goes on when the limit cuts it, since the tests pull what they lack ([the pull's limit](../.github/workflows/README.md#the-test-images)).  A person can run it to have every image before a first run of the tests, which on Apple silicon saves minutes of the first test.

## The templater's version

`tools/templater-version.sh` prints the version of the sqlfluff templater in PEP 440 form, from `VersionPrefix` in `Directory.Build.props` and the `VersionSuffix` environment variable that the workflows set for the packages: an empty suffix gives `X.Y.Z`, `beta.N` gives `X.Y.ZbN` and `pr-P.N` gives `X.Y.Z.devN`, and any other suffix is an error.  The `checks` job of `build.yml` sets the project's version to it, with `uv version --frozen`, before `uv build`; it is no check, and `pre-commit-validation.sh` does not run it.

## Building the PostGIS image

`tools/build-postgis-image.sh [--name | --id | --unchanged <id>] [postgres-image]` is called by each CI job that runs a PostGIS test, the PostgreSQL leg of the `test-database` matrix of `build.yml` and the `test-postgres` job of `nightly.yml`, once for each postgres image its tests run, through the action `.github/actions/postgis-image`, and is no check, and `pre-commit-validation.sh` does not run it.  It builds `tests/DatabaseTests/TestHarness/Postgis/Dockerfile` on the postgres image given, or on the default image, with the package, both read from the registry with `pinned_images` and `postgis_package`, under the name that `PostgisContainer` looks for: `sqlsource-postgis:<postgres tag>-<PostGIS version>-<hash>`, where the hash is the first twelve hex digits of the SHA-256 of the Dockerfile without its carriage returns.  It always builds, through Docker's cache, with `--progress=plain`, so that a failed build fails its step with Docker's whole output; the tests then find the image and build nothing.  The action calls it only when the Actions cache holds no image of its name, keyed on that name, or holds one that fails to load, or always in `nightly.yml`, which passes `use-cache: false`, and saves the image it built to the cache; after a load it builds nothing, since BuildKit's cache does not hold a loaded image.  `--name` prints the name and builds nothing, and `PostgisImageScriptTests` of `tests/DatabaseTests/Postgres` checks it against the harness's.  `--id` prints the image's ID, which the action gives as its output `image-id`, and `--unchanged <id>`, which the job runs on that output after the tests on that image, fails when the image's ID is no longer that one, as when the tests built the image again over it, which they do only if `PostgisContainer` no longer builds only a missing image; a name of the tests' own that differs from the script's leaves the script's image as it was, and is `PostgisImageScriptTests`' to catch; `PostgisImageCheckTests` tests both.  `tools/describe-end-to-end.sh` builds the image through it.

## Recording scripts

None of these is a check, and a person runs them.  `pre-commit-validation.sh` and `build.yml` run none of them.  Each reads the default image of the engine it records from the registry with `pinned_images`, by the engine's name there, `postgres`, `sqlserver`, `mysql` or `mariadb`, and fails when it finds none.

- `tools/record-fixtures.sh [postgres|mssql|mysql|mariadb]` records the cases of one describer's fixtures, or of every engine of its list `ENGINES` when it is given none, and prints that it has nothing to record, running no test, for an engine with no case; any other argument is a usage error, found before anything runs.  Its words are the dialects' names, `mssql` where the scopes say `sqlserver`, so it keeps a list of its own and does not read the declared engines.  It records on the default image of the engine, or on the image of `SQLSOURCE_TESTS_POSTGRES_IMAGE`, `SQLSOURCE_TESTS_SQLSERVER_IMAGE`, `SQLSOURCE_TESTS_MYSQL_IMAGE` or `SQLSOURCE_TESTS_MARIADB_IMAGE` when the variable is set.  MySQL's and MariaDB's rows run one class, `SqlSource.DatabaseTests.MySqlFamily.Describer.FixtureCasesTests`, which both projects compile, in their own project.  The procedures are [the PostgreSQL describer's fixtures](../tests/DatabaseTests/Postgres/README.md#the-describers-fixtures), [the SQL Server describer's](../tests/DatabaseTests/SqlServer/README.md#the-describers-fixtures), and [MySQL's](../tests/DatabaseTests/MySql/README.md#the-describers-fixtures) and [MariaDB's](../tests/DatabaseTests/MariaDb/README.md#the-describers-fixtures).
- `tools/describe-end-to-end.sh [postgres|mssql|mysql|mariadb ...]` writes, given no engine, every sidecar of the four end-to-end projects, of PostgreSQL's and SQL Server's realistic cases and of their example projects, `examples/PostgresExamples` and `examples/SqlServerExamples`, from nothing, on the default image of each engine alone; [PostgreSQL's end-to-end project](../tests/DatabaseTests/Postgres/README.md#writing-the-sidecars), [SQL Server's](../tests/DatabaseTests/SqlServer/README.md#writing-the-sidecars), [MySQL's](../tests/DatabaseTests/MySql/README.md#writing-the-sidecars) and [MariaDB's](../tests/DatabaseTests/MariaDb/README.md#writing-the-sidecars) have the procedure.  It runs no test, since a project does not build until its sidecars are current, and has a part for each engine, which starts a container of its own with `docker run` and removes it.  PostgreSQL's applies `Realistic/schema.sql` and `Realistic/seed.sql` of `tests/DatabaseTests/Postgres` to a database `realistic`, and the schemas and seeds of `app` and `billing`, with `psql`.  It also builds the PostGIS image of the tests with [`tools/build-postgis-image.sh`](#building-the-postgis-image) on the default image, keeps it, and starts a second container of it for the schema and seed of `gis`, which the end-to-end project's `EndToEnd/NetTopologySuite/` names, and for the examples' schema, which creates the extension `postgis`, on a database `examples`.  SQL Server's starts its image with `--platform linux/amd64`, which an arm64 host runs under emulation, and applies `Realistic/schema.sql` and `Realistic/seed.sql` of `tests/DatabaseTests/SqlServer` to a database `realistic`, then the schemas and seeds of `app` and `billing` of its `EndToEnd/`, with `new-types.sql` after the seed of `app`, for the queries of `EndToEnd/Queries/`, `EndToEnd/NodaTime/Queries/` and `EndToEnd/NetTopologySuite/Queries/`, then a database `user_clr`, for `EndToEnd/UserClr/Queries/`: it builds `tests/DatabaseTests/SqlServer.ClrType` for net48 with `dotnet build`, enables CLR on the server, trusts that assembly by its hash, creates it in `user_clr`, and applies the `schema.sql` and `seed.sql` of `EndToEnd/user_clr/`.  It applies the examples' schema to a database `examples`.  It runs every file with the image's `sqlcmd`, given `-I` so that `QUOTED_IDENTIFIER` is on, as SqlClient has it.  MySQL's and MariaDB's parts are one function, `describe_family`, given the engine's project, its image's variable of root's password, its client and admin programs, `mysql` and `mysqladmin` or `mariadb` and `mariadb-admin`, and the server options that the harness's container gives: it starts the image with them, waits at most 120 seconds for the admin program's `ping` over TCP, creates `app` and pipes the project's `EndToEnd/app/schema.sql` and `seed.sql` into the client as utf8mb4, with the password in `MYSQL_PWD`, which both clients read.  Each part then runs the tool from its source with `describe --force`.  Given engines, by the words of its list `ENGINES`, the dialects' names as `record-fixtures.sh` spells them, it runs only their parts, in the list's order and once each; a part deletes and writes only its own engine's sidecars, those of its test project, its realistic cases and its example project, so a run for one engine leaves the others' files alone.  Any other argument prints its usage and exits 2 before a container starts or a file is deleted.

## Mutation testing

`tools/mutation-test.sh` runs a mutation test of one of the two source projects with [Stryker.NET](https://stryker-mutator.io/docs/stryker-net/introduction/), the local tool `dotnet-stryker`: Stryker changes the project's code one small place at a time, each change a mutant, and runs the tests that reach it, so that a mutant no test fails on shows what the tests do not check.  It is no check: a person runs it on a folder of a project, which takes minutes, and neither `pre-commit-validation.sh` nor `build.yml` runs it.

```bash
tools/mutation-test.sh generator --tests 'FullyQualifiedName~SqlSource.Tests.Parsing.' 'Parsing/**/*.cs'
tools/mutation-test.sh tool --output artifacts/mutation/before --tests 'FullyQualifiedName~SqlSource.Tool.Tests.DotEnv.' 'DotEnv/*.cs'
tools/mutation-test.sh compare artifacts/mutation/before/reports/mutation-report.json artifacts/mutation/after/reports/mutation-report.json
```

`generator` is `src/SqlSource`, tested by `tests/SqlSource.Tests`, and `tool` is `src/SqlSource.Tool`, tested by `tests/SqlSource.Tool.Tests`.  Each glob names source files from the project's folder and is quoted, so that the shell does not expand it; with none every file is tested.  A folder's glob starts at the folder, `Parsing/**/*.cs`, and never with `**/`: Stryker matches a glob against a file's full path as well, so in a checkout under a folder named `Projects`, `**/Projects/**/*.cs` is every file of the project.  `--tests` is Stryker's `--test-case-filter`, which limits the tests that run: a run is given the folder of the source and the tests of that folder, [since a whole project does not fit in a night](#how-long-a-run-takes).  `--output` is the folder of the run, `artifacts/mutation/<generator|tool>` unless it is given.  The script runs from any folder and ends by printing the path of the report, `reports/mutation-report.json` in the output folder, beside `mutation-report.html`, the same report to read in a browser.  `stryker.log` in the output folder, and another in its `static/`, is what each of [the two runs of Stryker](#the-two-runs-of-a-run) printed.  It exits with Stryker's code, or with 1 when Stryker's is 0 and the report is not to be used: the run tested [a static mutant](#the-two-runs-of-a-run), or [its test host crashed](#when-the-test-host-crashes).  Since the script keeps what Stryker prints, Stryker shows no progress bar.

Stryker builds and runs in the working tree, so two runs cannot share a checkout: a run holds the folder `artifacts/mutation/.running` as its lock and a second one is refused.  Nothing else that builds, `pre-commit-validation.sh` included, runs in the checkout during a run.

### The two runs of a run

A run of the script is two runs of Stryker.  The first tests nothing: it finds the static mutants, those of a static initialiser or constructor, and writes it to `static/` of the output folder.  The second leaves them out, by the span of each in its file, which `static/exclusions.txt` lists.

This is not an optimisation.  Stryker's runner for the Microsoft Testing Platform tests each mutant in a process that it goes on using for the mutants after it, and a static mutant changes state that the process keeps: the tests that notice that state then fail under the mutants that follow, and Stryker reports those mutants killed, by those tests.  On `Parsing/SqlDialectName.cs`, two mutants that it reported killed pass every test when the change is made by hand, and two identical runs gave 48 and 46 kills.  With the static mutants left out the runs agree with each other, with a run of one worker and with the changes made by hand.  A run whose report still shows a static mutant tested fails, and its report is not to be used.

### When the test host crashes

The tests run in a process of their own, the test host, and a mutant that ends it is a `RuntimeError` in the report, which Stryker counts neither as detected nor as undetected.  A run that loses its host for another reason than its mutants therefore reports a score of 100% and exits 0 with almost nothing tested.  It happened to the scope `tool-describing-postgres`: Stryker compiles every mutant of a method into the method, which made the stack frame of `PlanNode.NodeOf` so large that a test of a hundred nested nodes overflowed the thread's stack, and 3,639 of 3,670 mutants were `RuntimeError`.

So the script runs Stryker with `DOTNET_Thread_DefaultStackSize` at `4000000`, which is hex for 64 MB, where a thread has by default 1.5 MB on Windows and, on Linux, what `ulimit -s` says, usually 8 MB.  `DOTNET_DefaultStackSize` is another name, and it has no effect on a release runtime.

A run can still lose its host, so the script runs `tools/MutationReport`'s `crashes <report.json> <log> ...` on the report and on what both runs of Stryker printed.  It names each `RuntimeError` mutant, and fails the run in either of two cases:

- **Stryker could not capture what a test covers**, which it logs as "Failed to capture per-test coverage".  Most likely the test host ended: no mutant is active then, so it was the code as it is, with every mutant compiled in, that ended it.  Stryker logs the same when the host does not start in time, as on a busy machine, and the exception under the line in `stryker.log` says which it was.  The text is Stryker's and an update may change it: the case is then no longer found, and the second one still is.
- **More than 6% of the tested mutants are `RuntimeError`.**  A tested mutant is `Killed`, `Survived`, `Timeout` or `RuntimeError`.  The share is between the reports there are: a crashed run of the whole scope had 99.2% (3,639 of 3,670), one of its file `PlanNode.cs` alone 57.5% (42 of 73), and a good run of the scope 0.06% (2 of 3,489).  It is not 0, since a mutant can end the host by itself: those two take away the bound of a recursion.  It is as high as 6% so that one such mutant passes in the smallest scope, `generator-diagnostics`, which tests 18; a run that tests fewer than 17 fails on one, which the list names.

`compare`, `condense` and `kills` refuse a report of the second case, whatever its run exited with: a report with hardly a kill has none to lose and would pass as the first of the two that `compare` is given, and its tests would seem to reach no mutant.  They are given no log, so they cannot see the first case ([TD-0130](../docs/tech-debt/TD-0130-report-commands-cannot-see-a-lost-coverage-capture.md)).

### How long a run takes

A run is given a folder of the source and the tests of that folder.  Measured on 2026-11-12 on an Apple M3 Max of 14 cores and 36 GB, with Stryker's seven workers, each time the two runs together:

| Run | Tests | Mutants tested | Killed | Survived | Timeout | Time |
|----|----|----|----|----|----|----|
| `generator`, `Parsing/**/*.cs`, the tests of `SqlSource.Tests.Parsing` | 2,284 | 2,260 | 1,968 | 209 | 83 | 38 min |
| `tool`, `Planning/**/*.cs`, the tests of `SqlSource.Tool.Tests.Planning` | 204 | 144 | 122 | 21 | 1 | 3 min |
| `generator`, `Parsing/SqlDialectName.cs`, the tests of `Parsing` and `Generator` | 4,368 | 35 | 30 | 3 | 2 | 18 min |
| `generator`, `Generation/Paths/**/*.cs`, the tests of `SqlSource.Tests.Generation.Paths` | 166 | 149 | 132 | 15 | 2 | 3 min |
| The same files, with the driver tests of `SqlSource.Tests.Generator` added | 2,250 | 149 | 132 | 11 | 6 | 34 min |
| `generator`, `*.cs`, its root files, with the driver tests and the root files' own | 2,213 | 235 | 208 | 13 | 14 | 67 min |
| `tool`, `Projects/**/*.cs`, the tests of `SqlSource.Tool.Tests.Projects` | 316 | 228 | 214 | 12 | 2 | 19 min |

The last four rows are of 2026-11-13.  The tests of `Projects`, some of which run MSBuild, cost about five seconds for each mutant.  The driver tests, which run the whole generator, cost about 17 seconds for each mutant where a folder's own tests cost about one: on `Generation/Paths` they took eleven times as long, killed one of the fifteen mutants that its own tests leave alive, and had three more reported as timeouts, [which may not be kills](#limits).  So a folder is run with its own tests, and the driver tests with the root files alone.

A whole project does not fit in a night, so it is not run.  The generator's one whole run, with every test and Stryker's default time allowance, took 11 hours 41 minutes for 10,782 mutants and reported no survivor, [since it reported each as a timeout](#limits); its report was 738 MB, which `compare` reads in two seconds.  Before a single mutant is tested, a run of every generator test takes eleven minutes to build, run the tests once and capture what each reaches, and the script does that twice.

The generator has 19,868 mutants, of which 4,572 do not compile and 1,687 are static; the tool has 15,207, of which 2,759 do not compile and 1,583 are static.

### What a report holds

`reports/mutation-report.json` is in the [mutation-testing report schema](https://github.com/stryker-mutator/mutation-testing-elements/tree/master/packages/report-schema).  For each source file it holds the mutants: where each is, what it changes, its status, `coveredBy`, the tests that reach it, and `killedBy`, the tests that fail on it.  `testFiles` gives each test's file, full name and line by the id those lists use.  A mutant is `Killed` or `Timeout` when a test notices it, `Survived` when the tests that reach it all pass, `NoCoverage` when none reaches it, `RuntimeError` when it ends the test host, `CompileError` when it does not compile, and `Ignored` when the run left it out.

### Comparing two reports

`tools/mutation-test.sh compare <before.json> <after.json>` is the guard of a change to the tests: it names every mutant that the first report has as `Killed` or `Timeout` and the second does not, and exits 0 only when there is none.  It prints one line for each, `LOST` for a mutant that now survives or that no test reaches, and `NOT COMPARABLE` for one the second run left out, could not compile or does not hold, then the counts; it exits 1 when a mutant is lost or not comparable and 2 when a report cannot be read or holds [too many mutants that crashed the test host](#when-the-test-host-crashes).  A mutant that was killed and now times out is not comparable, since [a timeout is not always a kill](#limits); one that timed out in both runs is kept.  The two runs have the same globs and no change to `src/` between them, since a mutant is matched by its file's path from the project folder, its place, what it changes and what it changes it to.  Reports of two checkouts compare.

`tools/MutationReport` is the program behind it, a console project of the solution that is never packed, whose tests are in `tests/SqlSource.Repository.Tests/MutationReport/`.  Its `static <report.json>` prints the exclusions of a report's static mutants and exits 1 when the report's run tested one, which is how the script finds them and checks its second run.  Its `crashes <report.json> <log> ...` is [the check for a crashed test host](#when-the-test-host-crashes), and exits 1 when the report is not to be used.

### Noise in a comparison

Two runs of one scope on one tree do not report the same kills, so `compare` lists mutants that nothing changed ([TD-0131](../docs/tech-debt/TD-0131-two-mutation-runs-of-one-tree-disagree.md)).  On 2026-12-02 two runs of `tool-describing-postgres`, one after the other on a machine that ran nothing else, differed in 1 of 3,493 tested mutants; a run of the day before, beside other runs, gave 9 `LOST` and 3 `NOT COMPARABLE` against the first of them.  The noise is of five kinds:

- **A kill by state that an earlier mutant left.**  Stryker tests a worker's mutants in one test host, and a type's static fields are built once in it, under whatever mutant is active when a test first reaches the type.  What a static initialiser builds, with the constructors and methods it calls, and what a `Lazy<T>` or a cache builds on first use, stays wrong for the host's life when that mutant changed it, and the tests that read it fail under every mutant tested there after it, which they are reported to kill.  The sign is a few tests that kill mutants of files they do not test: after `TotalFunctions.cs` 293:17 built the table of operators without the comparisons of one type, the four rows that it fails were reported killing seven other mutants, three of them in `NullabilityWalk`.
- **A survivor of code that runs once in a host.**  A mutant of that same code runs only when its own session builds the type, in a host just started, and otherwise survives whatever the tests check, and the tests said to cover it are the first of each host to reach the type.  Most mutants of `BuildOperators` in `TotalFunctions.cs` are such.
- **A mutant whose tests outlast their allowance**, such as one whose loop counts an `int` through its overflow, is `Killed` in one run and `Timeout` in another, as a failing test's result reaches Stryker before it ends the session or not; one that recurses without end is `Timeout` or `RuntimeError` ([limits](#limits)).  A move between `Killed` and `Timeout` or `RuntimeError` is `NOT COMPARABLE`, and one from `Timeout` to `Survived` is `LOST`, as `PlanExpression.cs` 675:37 was.
- **A kill by memory left unfilled**, by one test alone, of a mutant that reads past what was written of a buffer an `ArrayPool` hands back ([limits](#limits)).
- **The line coverage of `Cli.cs` 123**, the end of the `finally` of `Cli.Run`, on Windows: the one test that reaches it closes the console of a child process, and the system ends that process when the handler returns, which can be before the line runs.

A guard reads its `compare` so:

- A mutant `LOST` or `NOT COMPARABLE` that no test the change removed or changed killed, or had as a timeout, in the "before" report is noise, as `kills` on each such test shows, and the guard names it, by `.claude/skills/reviewing-test-quality/briefs.md`.
- One that such a test did kill is made by hand, the mutant's change in the source and undone after, on both trees.  On the "before" tree its killers there run: when they all pass, the kill was state, as for `OldAndNewNames.cs` 110:17, which twelve rows killed in one run and none by hand, and the mutant is noise.  Otherwise, on the "after" tree, the scope's tests run, by its filter, and not only those the report says cover it, which for code that runs once in a host are the first of each host: when one fails, it is not lost but such a survivor, as `TotalFunctions.cs` 293:17 is, and noise.  Only when the killers fail before and no test fails after did the change lose it.  Build in a checkout where no run is going, with `-p:RunAnalyzers=false -p:TreatWarningsAsErrors=false` since the analysers refuse most mutants, and run a class alone with `dotnet tests/<project>/bin/Debug/net10.0/<project>.dll -class '*.<class>'`.
- One that such a test had as a `Timeout` has no killer to run: on the "before" tree, made by hand, the scope's tests run, and when they all pass in about their unmutated time the timeout was not the mutant's, and it is noise; otherwise it goes to the "after" tree as a kill does.
- The "before" and "after" run alone on the machine, the same for both, since load changes how long the tests take and so which mutants run out of time.

### The test review's commands

`tools/MutationReport` has three more commands, which the skill in `.claude/skills/reviewing-test-quality/` runs to prepare what its reviewers read.  None of them runs a test or a mutation run: they read what a run of the skill measured into its run folder, `artifacts/test-review/<run>/`.

```bash
dotnet run --project tools/MutationReport -- slices . artifacts/test-review/<run>/slices --exclude-from <file> tests/SqlSource.Tests
dotnet run --project tools/MutationReport -- condense . artifacts/test-review/<run> --broad-from <file>
dotnet tools/MutationReport/bin/Debug/net10.0/SqlSource.MutationReport.dll kills <report.json> SqlLexerTests.Read_Quote_Ends
```

`slices <repository root> <output folder> [--limit <lines>] [--exclude-from <file>] <folder> ...` cuts the `.cs` files of the folders into slices of at most 5,000 lines, or the limit given, so that every file is in exactly one slice and none is split.  It leaves out `bin/`, `obj/` and the paths the exclusion file lists, one to a line with `#` starting a comment, and cuts each folder by itself, and each test project in it by itself, so no slice holds files of two folders or of two projects.  A slice follows folders: a folder that fits is one block, a larger one is its own files and then its sub-folders, each cut the same way, and neighbouring blocks of one folder are joined while they fit.  The files of one partial class stay together.  It writes `<name>.txt` for each slice, its files one to a line, and `index.txt`, a line `<name> <lines> <files>` for each, and refuses an output folder that holds anything, since a second cut would leave the first one's slices beside its own.  A slice is named for the deepest folder that holds all its files, as `SqlSource.Tests.Parsing-2`.

`condense <repository root> <run folder> [--broad-from <file>]` writes `evidence/<slice>.md` for each slice of the run folder, from what the folder holds:

| Path in the run folder | Holds |
|----|----|
| `slices/` | The slices, as `slices` writes them |
| `mutation/<scope>/reports/mutation-report.json` | The report of each mutation scope, and a file `failed` beside `reports/` when the scope's run failed |
| `tests/<project>/results.xunit.xml` | A test project's tests with their times, as `--report-xunit-xml` writes them; `<project>` is its folder from `tests/` |
| `tests/<project>/coverage.cobertura.xml` | The same run's line coverage |

An evidence file lists the slice's files, the mutation scopes that ran its tests, and each test method with its rows, its time, the mutants it kills, how many of those no other test kills, and the smallest set found of other tests that kill all it kills.  It then lists the mutants that survive under the slice's tests, the mutants whose tests ran out of time, the lines of the source its tests reach that no test covers or that no run can test, and each class's share of its project's time.  The rows of a theory are one method, since a report tells them apart only by id.  A broad test, one whose full name starts with a line of the file `--broad-from` names, is never another test's cover and never the other killer that stops a kill being a test's alone.  A slice that no scope ran says so, and does not say that its tests kill nothing.

It also writes `evidence/gaps.md`, the mutants of each source file by what became of them, and `evidence/database-only-lines.md`, the source lines that only the projects under `tests/DatabaseTests/` reach.  It exits 2, naming the scope, for a scope that failed, a report that cannot be read, one whose run tested a static mutant or one with [too many mutants that crashed the test host](#when-the-test-host-crashes), and when two scopes tested one mutant, whose kills would be counted twice.

`kills <report.json> <test name>` prints each mutant that a test method kills in one scope's report, with the other methods that kill it, and the mutants under it whose tests ran out of time (`TIMEOUT`) or that no test fails on (`SURVIVED`).  The name is a method's full name, or its end, as `SqlLexerTests.Read_Quote_Ends`.  It exits 1 when the report holds no such test and 2 when the report cannot be read or holds [too many mutants that crashed the test host](#when-the-test-host-crashes).

An agent runs the built program, the third form above, and never `dotnet run`: two builds of one project at once fail, and nothing builds in a checkout during a mutation run.

### Limits

- **Stryker's runner for the Microsoft Testing Platform is a preview**, and its other runner cannot run these projects.  Its one fault found is that it keeps a test host from one mutant to the next: the static mutants, which the script leaves out, and the code that a type's initialisation or first use runs, which it does not, leave state that later mutants are tested under, so a result that decides something is read by a person.  Stryker has an open request for a process for each mutant, [stryker-net#3742](https://github.com/stryker-mutator/stryker-net/issues/3742).
- **Two runs of one scope do not agree to the last mutant**, for the reasons and with the reading of [noise in a comparison](#noise-in-a-comparison).  Of the 2,275 mutants of `Parsing/`, three runs on one tree differed in five to seven that one run reports `Killed` and another `Timeout`, and in two that one run reports `Killed`, by one test alone, and two report `Survived`: both read memory that an `ArrayPool` hands back, so what the test sees depends on what the process did before.  A kill by one test alone of a mutant that leaves memory unfilled, or reads past what was filled, may not repeat.
- **A run has a larger thread stack than the tests otherwise have**, 64 MB, [since the code with every mutant compiled in needs it](#when-the-test-host-crashes).  A mutant that makes a recursion deeper, but not endless, can pass tests that would overflow the default stack.
- **A mutant that ends the test host is neither detected nor undetected.**  It is `RuntimeError`, `compare` has it as not comparable if it was detected before, and the script names each.  The scope `tool-describing-postgres` has two, `NullabilityWalk.Expressions.cs` 297:17 and 312:29.  A mutant of endless recursion is `Timeout` in one run and `RuntimeError` in another: on 2026-12-01 three runs of `tool-describing-sqlserver` had none, three and two, all of `ExpressionProofs.Operators.cs` lines 21 and 23, so `compare` can list such a mutant as not comparable though nothing changed.  No other scope of the tool had one.
- **The static mutants are never tested.**  They are mostly the texts of diagnostics and the tables of names.
- **A method with a mutant that does not compile loses all its mutants.**  Stryker removes them together, and the code's `out` and pattern variables make it common.
- **The rows of a theory share one name.**  Each row has its own id, so a report says how many rows kill a mutant and not which.
- **Only the tests of the run test its mutants.**  A mutant that only a test outside `--tests` fails on is reported as surviving, and so is a mutant of the generator that only a test of the tool or of a database project fails on, since each source project has one test project.
- **Stryker makes every mutant of the project on every run**, whatever the globs, and each run of the script pays for the build, the first run of the tests and the capture of what each test reaches twice.
- **A timeout is not always a kill.**  Stryker gives a mutant's tests the time they took unmutated and an allowance, `additional-timeout`, and reports a mutant whose tests outlast it as `Timeout`, which it counts as detected.  At its default of five seconds, every surviving mutant of a run with slow tests in scope was reported as a timeout, and tests that timed out while Stryker captured what each test reaches were then run against every mutant.  Both `stryker-config.json` files set the allowance to one minute: no test then times out in the capture, and a folder with its own tests gives what it gives at ten minutes, but for one mutant of 2,260, in a sixth of the time, since each mutant that truly hangs holds a worker for the whole allowance.  With the generator's driver tests in scope, two of five known survivors were still reported as timeouts at one minute and none at ten, so a run with slow tests in scope raises the allowance in the file for that run, and a `Timeout` in a report is read before it is believed.

### Where the configuration is

Stryker refuses the repository root: it finds `SqlSource.slnx` there, takes the run as a run of the solution and then rejects a named test project.  So each source project has its `stryker-config.json` beside it, where Stryker looks, with the runner, its one test project and the reports to write, and a bare `dotnet stryker` in that folder works, though it tests the static mutants, has neither the thread stack nor the check [for a crashed test host](#when-the-test-host-crashes) and writes to `StrykerOutput/` there.  Stryker finds the project it mutates among the test project's own references, which is why `tests/SqlSource.Tool.Tests` references `src/SqlSource.Tool` itself.

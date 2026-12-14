# tests/DatabaseTests/MariaDb

This project runs the tests of MariaDB against a real server, which Testcontainers starts in Docker.  It proves the container itself: that the image the run names is pinned to its patch and runs the version that is recorded for it; and the describer's session and its describe against it ([the fixtures](#the-fixtures)).  It compiles the tests of both MySQL and MariaDB from [`../MySqlFamily/`](../MySqlFamily/AGENTS.md), which `MySql` compiles too, and holds the tests of MariaDB alone.  It builds with the generator and the package's MSBuild files, with the switch on for the engines that are not yet released, and is the end-to-end project of MariaDB: in `EndToEnd/`, [the end-to-end project](#the-end-to-end-project), the generator writes query methods for the project's own queries from their committed sidecars, the tests call them against the server, and the tool's `--check` finds those sidecars current.

## Running

The project needs Docker running, and its first run pulls the image.  It starts one container for the run, for the tests of the collection `UsesMariaDb`, with two databases: `fixtures`, built from the describer's fixture schema, and `app`, the end-to-end database, built from the `schema.sql` and then the `seed.sql` of `EndToEnd/app/`.

```bash
dotnet test --project tests/DatabaseTests/MariaDb
```

`dotnet test --solution SqlSource.slnx`, and so `pre-commit-validation.sh --full`, runs it on the default image.  A plain `pre-commit-validation.sh` runs it only when the uncommitted change can reach it, which [`tools/test-scopes.txt`](../../../tools/README.md#test-scopes) decides.  MariaDB 10.11 is the oldest that is supported, which CI runs as well:

```bash
SQLSOURCE_TESTS_MARIADB_IMAGE=mariadb:10.11.20 dotnet test --project tests/DatabaseTests/MariaDb
```

CI runs these tests on both images; run the floor image locally to find a failure there before CI does.  The nightly run, `.github/workflows/nightly.yml`, runs them on the two supported lines between, which a change to a test whose answer depends on the version runs locally too:

```bash
SQLSOURCE_TESTS_MARIADB_IMAGE=mariadb:11.4.14 dotnet test --project tests/DatabaseTests/MariaDb
```

```bash
SQLSOURCE_TESTS_MARIADB_IMAGE=mariadb:11.8.10 dotnet test --project tests/DatabaseTests/MariaDb
```

## The fixtures

The fixture schema is `tests/SqlSource.Tool.Tests/Fixtures/Describers/mariadb/schema.sql`, whose text `mysql/schema.sql` holds too: `accounts`, with an `AUTO_INCREMENT` key, a `VARCHAR` not null and one nullable, a `CHAR` and a nullable `TEXT`; `integer_values`, with a nullable column of each of the five integer types, signed and unsigned; and `victim`, which a test that proves a text runs nothing looks for afterwards.  The fixture runs it whole on the database `fixtures`, as one command, so it holds no `DELIMITER`.  A change to it changes both files and records the cases of both engines again.

The tests of the describer's session are in `../MySqlFamily/Describer/`, which both projects compile: a session opens with the server's `VERSION()` and its three settings, a server of the other engine is refused, a connection string with `NoBackslashEscapes=true` is refused on the image's mode, which lacks `NO_BACKSLASH_ESCAPES`, and a wrong password, a missing database and a port where nothing listens are each a failure to open with the error's number and a fixed text.  Those of `PrepareTests` there prepare through the session: the definitions read of a real prepare, a prepared `INSERT` and `DROP TABLE` of `victim` that change nothing, a derived table's alias that would end a string arriving as a table's name and coming back unchanged as a value, no statement left open by the server's `Prepared_stmt_count`, and a text prepared again after a reset reaching the server again.  Those of `DescribeTests` there describe through the session: each column of `accounts` and `integer_values` with its type and nullability; a parameter with no declaration, which MariaDB types `NULL`, as it does every parameter, so that it is `SQLSRC226`, as the fixture's `TypesUndeclaredParameters` says; `SELECT id * @factor AS scaled FROM integer_values`, refused whatever the declaration, whose column the prepare types `DOUBLE`, as the fixture's `ScaledWireType` says and the tool's unit tests answer for the engine; the same parameter in a `WHERE`, described; and a text of two statements, `SQLSRC230`, after which `victim` still holds no row.  `SessionTests` also holds the registry's version of the run's image, as the fixture's `SessionVersionOf` cuts it, to the version a session reads, which `FixtureVersionTests` below rests on. `ErrorTests` there hold each error the describer's map reads against the server: the number, SQLSTATE and help of a syntax error, an unknown column, an unknown table and an ambiguous column; the fixed texts of an account that lacks a privilege on a table, a column and a function, and of a view whose definer was dropped, as the fixture's `DefinerGoneOf` gives the number of the image, with neither the account's name nor an `@` in the failure, the log or a capture.  `DescribeCommandTests` there run the whole `describe` command in process over the fixture cases and with `--log`, which holds the driver's events and no word of the connection, and a wrong password and a refused port under each key that names a password, whose secrets nothing printed or logged holds.

### The describer's fixtures

The describer's fixtures are in `tests/SqlSource.Tool.Tests/Fixtures/Describers/mariadb/`: a folder for each case with its `query.sql`, the `capture.json` of describing it and the `expected.json` of its sidecar, whose `toolVersion` is `fixture` so that a new version of the tool touches no case.  `tests/SqlSource.Tool.Tests` replays each from its capture with no database, and this project describes each against the container and compares the entry, so a describer that asks something else fails the first and one that answers something else fails the second.  `FixtureCasesTests` of `../MySqlFamily/Describer/`, which both projects compile, describes each case through `FixtureCaseRuns.ShouldDescribeOrRecordAsync` of `tests/SqlSource.Tool.Testing/Fixtures/`, which compares it with the case's `expected.json` or, when `SQLSOURCE_RECORD_FIXTURES` is set, as the script below sets it, records it.  Both the capture and the sidecar carry the version the session read, `VERSION()`, which the registry holds as it is, so `SessionVersionOf` gives it unchanged; `FixtureVersionTests` holds both, with no server, to that version of the default image.  `FixtureCasesTests` compares an entry whatever the version, so CI describes the cases on the floor image as well, where the answers are the same.  After a change to what the describer asks or answers, or to `schema.sql`, record them again and read the diff before it is committed:

```bash
tools/record-fixtures.sh mariadb
```

MariaDB is not released, so `DescriberRevisionGuardTests` asks no decision of a changed case: write its new `fingerprint`, which the failure of the test prints, in `revision.json` beside the cases, keep its reason `recorded while dark`, and leave the `revision` at 1.  [The describer revision](../../../docs/architecture/sidecar-format.md#describer-revision) says why.

To add a case, add its folder with a `query.sql`, add its name to the list of `Cases_OfMariaDb_AreTheListedCases` in `tests/SqlSource.Tool.Tests/Fixtures/DescriberFixtureTests.cs`, which fails on a case it does not list, and run the script.  A recorded file is never edited by hand, and nothing is recorded on the floor image.

## The images

The default image is `mariadb:12.3.4`, named for the tests and the scripts in one place, the `default` line of `mariadb` in the registry of images, `tests/DatabaseTests/TestHarness/pinned-images.txt`, which `EngineImage.MariaDb.Default` and `tools/pinned-images.sh` read.  The variable `SQLSOURCE_TESTS_MARIADB_IMAGE`, `EngineImage.MariaDb.Variable`, names another, which `EngineImage.MariaDb.Image` gives the tests, and the oldest that is supported is `mariadb:10.11.20`, the floor, whose tag is also in the registry, `.github/workflows/build.yml`, `CONTRIBUTING.md`, `tests/DatabaseTests/README.md` and this readme.  The nightly run runs the tests on each supported line between the two, `mariadb:11.4.14` and `mariadb:11.8.10`, whose tags are also in the registry, `.github/workflows/nightly.yml` and this readme.

Every MariaDB image the tests run names its patch, `mariadb:12.3.4`, with no OS suffix, never a bare major or minor, which move to each new patch without a word, so the tests would run a server the recordings never saw.  The registry's line of each image, the default, the floor and the two of the nightly run, records the version its server reports, `VERSION()`, `EngineImage.MariaDb.VersionSql`'s answer, whole with its OS suffix, `12.3.4-MariaDB-ubu2404`, recorded when the tag was chosen.  `FamilyDatabasesTests` fails, through `ImageProblems`, on a tag of another form, on an image that is not in the registry, on a server whose version differs from the registry's or whose major, minor or patch differs from the tag's, and on a MySQL server.

Docker Hub builds a tag again, for its base system's updates, and the version the server reports names the patch and the base system alone.  So the check sees a tag that moves to another base system, whose suffix changes, and not a build of the same patch again on the same one.

Moving a tag is a change of its own: change its line of the registry, with the version that the new image reports, and its tag in each place above, in the same pull request.  `PinnedImagesTests` of `tests/SqlSource.Repository.Tests` fails on a tag of those places that the registry does not hold, and on a workflow that does not name exactly the registry's floor and in-between images; [adding an engine](../README.md#the-images) says what a new engine's images take.  Moving the default image also records again, on the new image, everything that was recorded on it: [the describer's fixtures](#the-describers-fixtures), with `tools/record-fixtures.sh mariadb`, and the sidecars of the end-to-end project, with `tools/describe-end-to-end.sh mariadb`, as in [writing the sidecars](#writing-the-sidecars).  Nothing is recorded on the floor or on an image of the nightly run: moving one changes its line of the registry and its tag in the places above and runs the tests on it.

## The end-to-end project

`EndToEnd/` holds the project's own queries, which the generator turns into query methods when the project builds, as a user's build does, with the switch of unreleased engines on through `tests/DatabaseTests/Directory.Build.props` and no setting of its own.  The project's `sqlsource.json`, at its root, gives every query the dialect `mariadb`, the logical database `app` and the output `Methods`, and leaves every other setting at its default, so the input models are named `<Query>Params`.

### The database

`app` is built from `EndToEnd/app/schema.sql` and `seed.sql`, whose text `../MySql/EndToEnd/app/` holds too: `accounts`, with an `AUTO_INCREMENT` key, a `VARCHAR` not null and one nullable, a `CHAR` and a nullable `TEXT`, and three rows, the third with no email and no notes; and `integer_values`, with a nullable column of each of the five integer types, signed and unsigned, whose row 1 holds each type's largest value and row 2 `NULL` in every column but `id`.  The fixture runs each file whole, as one command of MySqlConnector, and the script below pipes it into the image's client, so neither holds a `DELIMITER`, which is the client's alone.

### The queries

`EndToEnd/Queries/Accounts.sql`, claimed by `EndToEnd/AccountQueries.cs`, and `EndToEnd/Queries/Integers.sql`, claimed by `EndToEnd/IntegerQueries.cs`, each with its sidecar beside it.  `ListAccounts` reads many rows with no parameter and the seed's `NULL`s; `GetAccount`, of the shape `one`, a declared `int`; `FindAccountsByName` a declared `varchar(100)`, bound by value; `TouchAccount`, of the shape `none`, an `UPDATE` that writes each name as it was, so the seed stays as it is; and `ListIntegerValues` each integer type at its C# type.  A parameter is written in camelCase, and every parameter of the queries both projects share declares its type, since MariaDB's server types none.  MySQL's file has one more query, `GetAccountInferred`, with no declaration, which MariaDB's server cannot type, since it gives every parameter the type `NULL`.  No query reads `SELECT *`.

### The tests

The tests are in `../MySqlFamily/EndToEnd/`, which both projects compile: `AccountQueryTests` and `IntegerQueryTests` call the generated methods and compare the rows they read with the seed, and `CheckTests` runs `describe --check` on the project, through `CliRun.Real` with the describers of the released tool and a connection to `app`, and expects `app (mariadb): <n> same, 0 differ, 0 failed`, where `<n>` is the count of the committed entries.  A linked test names a method and a model as the project's own, `connection.ListAccounts(...)` and `GetAccountParams`, through the `global using` of the project's `EndToEnd` namespace in `FamilyAliases.cs`, so the two projects' queries keep the same names, or a linked test does not compile.  CI runs the tests on the floor image too, so no entry may differ between the engine's images: a parameter that two images type differently declares its type with `-- param:`.

### Writing the sidecars

The project does not build while a claimed query has no sidecar, or a stale one, so its sidecars are written by a script that runs the tool from its source, never by hand:

```bash
tools/describe-end-to-end.sh mariadb
```

It starts a container of the default image, waits for the server over TCP, creates `app` and pipes `EndToEnd/app/schema.sql` and `seed.sql` into the image's client, deletes the sidecars under `EndToEnd/Queries/` and runs `describe --force` on the project with a connection to `app`.  Run it after a change to a query or to the schema or seed of `app`, after a change to what the describer asks or answers, and after a move of the default image, and read the diff before it is committed.  Format the queries first, with `./format.sh sql`, since formatting changes a query's hash, so a sidecar described before it is stale ([sqlfluff](../../../tools/README.md#sqlfluff)).  The folder's `.sqlfluff` sets sqlfluff's dialect `mariadb`.

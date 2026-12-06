# tests/DatabaseTests/MySql

This project runs the tests of MySQL against a real server, which Testcontainers starts in Docker.  It proves the container itself: that the image the run names is pinned to its patch and runs the version that is recorded for it; and the describer's session against it ([the fixtures](#the-fixtures)).  It compiles the tests of both MySQL and MariaDB from [`../MySqlFamily/`](../MySqlFamily/AGENTS.md), which `MariaDb` compiles too, and holds the tests of MySQL alone.  It builds with the generator and the package's MSBuild files, with the switch on for the engines that are not yet released, and lists no `.sql` file yet.

## Running

The project needs Docker running, and its first run pulls the image.  It starts one container for the run, for the tests of the collection `UsesMySql`, with one database, `fixtures`, built from the describer's fixture schema.

```bash
dotnet test --project tests/DatabaseTests/MySql
```

`dotnet test --solution SqlSource.slnx`, and so `pre-commit-validation.sh --full`, runs it on the default image.  A plain `pre-commit-validation.sh` runs it only when the uncommitted change can reach it, which [`tools/test-scopes.txt`](../../../tools/README.md#test-scopes) decides.  MySQL 8.4 is the oldest that is supported, which CI runs as well:

```bash
SQLSOURCE_TESTS_MYSQL_IMAGE=mysql:8.4.13.1 dotnet test --project tests/DatabaseTests/MySql
```

CI runs these tests on both images; run the floor image locally to find a failure there before CI does.

## The fixtures

The fixture schema is `tests/SqlSource.Tool.Tests/Fixtures/Describers/mysql/schema.sql`, whose text `mariadb/schema.sql` holds too: `accounts`, with an `AUTO_INCREMENT` key, a `VARCHAR` not null and one nullable, a `CHAR` and a nullable `TEXT`; `integer_values`, with a nullable column of each of the five integer types, signed and unsigned; and `victim`, which a test that proves a text runs nothing looks for afterwards.  The fixture runs it whole on the database `fixtures`, as one command, so it holds no `DELIMITER`.  A change to it changes both files and records the cases of both engines again.

The tests of the describer's session are in `../MySqlFamily/Describer/`, which both projects compile: a session opens with the server's `VERSION()` and its three settings, a server of the other engine is refused, a connection string with `NoBackslashEscapes=true` is refused on the image's mode, which lacks `NO_BACKSLASH_ESCAPES`, and a wrong password, a missing database and a port where nothing listens are each a failure to open with the error's number and a fixed text.  Those of `PrepareTests` there prepare through the session: the definitions read of a real prepare, a prepared `INSERT` and `DROP TABLE` of `victim` that change nothing, a derived table's alias that would end a string arriving as a table's name and coming back unchanged as a value, no statement left open by the server's `Prepared_stmt_count`, and a text prepared again after a reset reaching the server again.

The describer's fixture cases go in the folders beside the schema, with `revision.json`, which holds no case yet.  They are recorded with `tools/record-fixtures.sh mysql`, which prints that it has nothing to record while there is no case, on the default image, or the image of `SQLSOURCE_TESTS_MYSQL_IMAGE`.  A recorded file is never edited by hand, and nothing is recorded on the floor image.

## The images

The default image is `mysql:9.7.4.1`, named for the tests and the scripts in one place, the `default` line of `mysql` in the registry of images, `tests/DatabaseTests/TestHarness/pinned-images.txt`, which `EngineImage.MySql.Default` and `tools/pinned-images.sh` read.  The variable `SQLSOURCE_TESTS_MYSQL_IMAGE`, `EngineImage.MySql.Variable`, names another, which `EngineImage.MySql.Image` gives the tests, and the oldest that is supported is `mysql:8.4.13.1`, the floor, whose tag is also in the registry, `.github/workflows/build.yml`, `CONTRIBUTING.md`, `tests/DatabaseTests/README.md` and this readme.  MySQL has no supported line between the two, so the nightly run has no MySQL job.

Every MySQL image the tests run names its patch, and its hotfix part where the build has one, `mysql:9.7.4.1`, never a bare major, minor or patch: Docker Hub moves the tag of a patch, as `9.7.4` of the default, to each of its hotfixes without a word, so the tests would run a server the recordings never saw.  The registry's line of each image records the version its server reports, `@@version_with_update`, `EngineImage.MySql.VersionSql`'s answer, which names the hotfix as the tag does, `9.7.4.1`, recorded when the tag was chosen.  `FamilyDatabasesTests` fails, through `ImageProblems`, on a tag of another form, on an image that is not in the registry, on a server whose version differs from the registry's or whose major, minor or patch differs from the tag's, and on a MariaDB server.

`VERSION()` and the handshake leave the hotfix part out, `9.7.4` on `mysql:9.7.4.1`, as on the next hotfix of that patch; `@@version_with_update` gives it.  So the check reads that one and holds the server to its hotfix, and moving to a new hotfix records the new image's `@@version_with_update` in the registry.

Moving a tag is a change of its own: change its line of the registry, with the version that the new image reports, and its tag in each place above, in the same pull request.  `PinnedImagesTests` of `tests/SqlSource.Repository.Tests` fails on a tag of those places that the registry does not hold, and on a workflow that does not name exactly the registry's floor; [adding an engine](../README.md#the-images) says what a new engine's images take.  Moving the default image also records again, on the new image, everything that was recorded on it.  Nothing is recorded on the floor: moving it changes its line of the registry and its tag in the places above and runs the tests on it.

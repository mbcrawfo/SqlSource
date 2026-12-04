# 0-7a - One registry of pinned images

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 0.  **Needs:** 0-5, 0-6.  **Closes:** no audit id; the audit's harness lines of "What names the two engines".

## Goal

Every pinned image is one line of one data file, by engine and role, which the harness, the scripts and the tests read, and a test fails on a tag written elsewhere that the file does not hold.  `EngineImage` holds what differs by engine as a row of data, so that 1-3a adds an engine by a checklist.  Root `AGENTS.md` rule 5 names the registry in place of its lists, which leaves the file 3,629 bytes under its cap.  Nothing a user sees changes.

## Today

- `DefaultImages` of `tests/DatabaseTests/TestHarness/` holds three constants, `Postgres`, `SqlServer` and `PostgresFloor`.  SQL Server's floor is written in `build.yml` and the in-between images in `nightly.yml` alone.  `SqlServerContainer.ImageBuilds` maps the four SQL Server images to the build each server reports.
- Four scripts under `tools/` (`pull-test-images.sh`, `record-fixtures.sh`, `describe-end-to-end.sh`, `build-postgis-image.sh`) read a default image with `sed` over `DefaultImages.cs`, and the last reads `PostgisContainer.Package` so too.
- `EngineImage` takes `product`, `variable`, `defaultImage`, `recordedMajors` (written out, `[14, 18]` and `[14, 17]`) and `retriesCrashAtStart`, on which `StartAsync` chooses `SqlServerStart.StartAsync`.  Each container reads the server's major with SQL of its own.
- `SupportedVersionsTests` has facts named for each engine, and reads `DefaultImages.cs` and `SqlServerContainer.cs` by pattern.
- Root `AGENTS.md` is 14,573 bytes, 3,498 of them rule 5.

## Design

### The registry

`tests/DatabaseTests/TestHarness/pinned-images.txt`, a line-based file like `tools/test-scopes.txt`, which bash and C# already read alike.  A grown C# type was rejected: the scripts would still read C# by pattern.  Its lines, after a comment that gives the grammar:

```
image postgres default postgres:18.6 18.6
image postgres floor postgres:14.24 14.24
image postgres between postgres:15.19 15.19
image postgres between postgres:16.15 16.15
image postgres between postgres:17.11 17.11
image sqlserver default mcr.microsoft.com/mssql/server:2025-CU9-GDR1-ubuntu-24.04 17.0.5015.4
image sqlserver floor mcr.microsoft.com/mssql/server:2017-CU31-GDR19-ubuntu-18.04 14.0.3560.2
image sqlserver between mcr.microsoft.com/mssql/server:2019-CU32-GDR12-ubuntu-20.04 15.0.4500.2
image sqlserver between mcr.microsoft.com/mssql/server:2022-CU27-GDR1-ubuntu-22.04 16.0.4305.5
postgis 3.6.4+dfsg-2.pgdg13+1
```

- `image <engine> <role> <image> <version>`.  The engine is the name its scope has in `tools/test-scopes.txt`, and the role `default`, `floor` or `between`.
- **The version is one word, exactly what the engine's `VersionSql` returns on that image**, with no cut.  For the two engines it is what the describer's fixtures record, the tag and the build, so the column takes in `ImageBuilds`.  It need not be a number or equal the tag: `Parse` asks only that it is not empty and holds no white space, which a line's fields are split at.
- `postgis <package>` is the PostGIS package.
- Blank lines and lines that start with `#` are skipped.  Any other line, a repeated image, an engine without exactly one `default` and one `floor`, or anything but one `postgis` line is an error.
- `.gitattributes` gives the file `text eol=lf`.  No line of `tools/test-scopes.txt` names it, so its scope is `all`.

### Its readers

- **C#**: `PinnedImages`, public, in `tests/SqlSource.Repository/` beside `TestScopes`, which the harness and `tests/SqlSource.Repository.Tests` both reference.  `static PinnedImages Repository` reads the file once through `RepositoryRoot.Path`; `static PinnedImages Parse(string text)` throws a `FormatException` that names the line; `Engines`, `Of(string engine)` and `PostgisPackage` give the rest.  A line is `record PinnedImage(string Engine, PinnedImageRole Role, string Image, string Version)`, with `enum PinnedImageRole { Default, Floor, Between }`.
- **bash**: `tools/pinned-images.sh`, sourced as `tools/platform.sh` is, with that file's scope, since `PostgisImageScriptTests` copies it.  `pinned_images <engine> <role>` prints the images of that role, one a line, and fails with a message when a `default` or `floor` is missing; `postgis_package` prints the package.  Both read fields with `awk`.
- `DefaultImages` and `SqlServerContainer.ImageBuilds` are deleted.  Their readers ask `EngineImage`, the second through `VersionOf`; a constant pattern in `VocabularyTests` and a `const` in `SqlServerStartTests` become a comparison and a `static readonly`.  `PostgisContainer.Package` is a static property over `PostgisPackage`.
- The four scripts call `pinned_images <engine> default`, and `build-postgis-image.sh` `postgis_package`; the row of `record-fixtures.sh` names the engine, not a constant.  The CRLF fact of `PostgisImageScriptTests` copies the registry and `tools/pinned-images.sh` in place of the two `.cs` files.
- The Dockerfiles, `docker-compose.yml`, the workflows and the documents keep literal tags, which `PinnedImagesTests` holds.

### `EngineImage`

| Row | `Engine` | `Product` | `Variable` | `VersionSql` | `Start` |
|----|----|----|----|----|----|
| `Postgres` | `postgres` | PostgreSQL | `SQLSOURCE_TESTS_POSTGRES_IMAGE` | `SELECT split_part(current_setting('server_version'), ' ', 1)` | `Once` |
| `SqlServer` | `sqlserver` | SQL Server | `SQLSOURCE_TESTS_SQLSERVER_IMAGE` | `SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128))` | `AgainAfterSqlServerCrash` |

- The constructor takes those five.  `Default`, `Floor` and `Between` come from the registry by `Engine`, and `All` lists the rows.
- **`RecordedMajors` is derived**: `MajorOf` of the floor's and the default's version, in that order, which gives today's `[14, 18]` and `[14, 17]`.
- **A version is read and compared one way.**  `Task<string> ReadVersionAsync(DbDataSource server, CancellationToken token)` runs `VersionSql` through `TestDatabases.ScalarAsync`; `string? VersionOf(string image)` is the registry's version of an image, or null; the two are compared whole, as text, ordinally; and `static int MajorOf(string version)` is the leading digits.  `VersionSql` must return one word, so PostgreSQL's takes the first word of `server_version`, which is what its fixtures record.  Each container keeps the text as a new `Version` and sets `Major` from it.  The row holds no parser: an engine that needs more of the word, a minor or a flavour, parses `Version` in a type of its own, as the family's harness does in 1-3a.
- **The start is a policy the row names**: `enum ContainerStartPolicy { Once, AgainAfterSqlServerCrash }`.  `StartAsync` switches over `Start` and throws for a member it does not name: `Once` is `StartOnceAsync`, and the other `SqlServerStart.StartAsync`, which does not change.  An enum, not an interface: there are two policies, and the switch flags a third.
- `Image`, `TagOf`, `SkipBelow`, `SkipUnlessRecordedMajor` and `StartOnceAsync` keep their shape and their messages.

### The tests that walk the registry

`PinnedImagesTests` in `tests/SqlSource.Repository.Tests/Validation/`, with `PinnedForms` beside it, the pinned form of each engine's tag: `postgres:<n>.<n>` and `mcr.microsoft.com/mssql/server:<year>-CU<n>[-GDR<n>]-ubuntu-<n>.<n>`.

- `Parse` on made-up text: the grammar and each refusal, a version of two words and an empty one among them, and a version such as `12.3.4-MariaDB-ubu2404` read whole.  Every engine of the registry has a form: this is the one fact that walks the registry's engines.
- **It walks the engines that `tools/test-scopes.txt` declares**, not the registry's: each has its lines, `build.yml` names exactly its floor, and `nightly.yml` exactly its in-between images, by the reading of 0-6 (a line `<key ending in image>: <literal tag>`).  Every image a workflow names is the registry's, of that role.  No fact asks that an engine of the registry is declared.  So the engines whose lines 1-3a adds, with their forms, are passed over by every fact but the one above until 1-3b declares them, and then their legs must exist.  That is the condition 1-3a's design states, and it needs no hold: CI never skips a dark engine.
- **A place holds no other tag.**  A theory over `CONTRIBUTING.md`, `tests/DatabaseTests/README.md`, `tests/DatabaseTests/Postgres/README.md`, `tests/DatabaseTests/SqlServer/README.md`, `docs/architecture/bundles.md`, `examples/SqlServerExamples/docker-compose.yml` and `examples/PostgresExamples/Postgis/Dockerfile`: every text of a pinned form in the file is an image of the registry, and the file holds at least one.  A fixed list, not a search: tests and old designs hold made-up and past tags.
- Both `image:` lines of `docker-compose.yml` are SQL Server's default, and `ARG PG=` of the harness's Dockerfile is the default's tag.

`SupportedVersionsTests` is the one class that ties the registry to the manual, whose table lists no dark engine.  This unit adds no hold and leaves the class so that one is a line:

- `private static IEnumerable<string> ListedEngines => PinnedImages.Repository.Engines;` is the only place it takes its engines from.  1-3a, which puts the family's lines in the registry, leaves them out there by a list of its own, and **1-3b replaces that with `.Where(engine => !DarkEngines.HoldsDialect(engine))`**; 1-1a makes `DarkEngines`, and 1-1c reads it in the other documentation tests, not in this one.  The family's registry names are its dialects' names.
- `Rows` gives each engine its row's name in the table and the number an image shows there: `postgres`, "PostgreSQL", the major of its version; `sqlserver`, "SQL Server", the year of its tag.  A listed engine with no row fails.
- `ServerTested_InTheTable_IsTheTestImagesOfEachEngine` replaces the two facts named for engines, and it, `LeastServerTested_OfEachDatabase_IsTheMinimumSupported` and the loop of `Reading_OfTheTableAndTheSources_FindsEveryCellAndImage` go through `ListedEngines`.  The facts over a describer's minimum and a driver's diagnostic stay named for their engine.

### Adding an engine

What 1-3a does, in this order:

1. **Registry lines**: one `default`, one `floor`, and a `between` for each supported line between them, under the name the engine's scope will have.  The version is the whole word of `VersionSql`, copied from the findings (0-1a) and never worked out from the tag.  For MySQL that is `VERSION()`, which lacks the hotfix that is the tag's fourth part; for MariaDB it is `VERSION()` whole, such as `12.3.4-MariaDB-ubu2404`.
2. **An `EngineImage` row**, in `All`: `Engine`, `Product`, `Variable` (`SQLSOURCE_TESTS_<ENGINE>_IMAGE`), `VersionSql` (one statement that returns that word) and `Start` (`Once`, or a new member with its arm).  The row supplies nothing else; a parser of the word, where the engine's tests need one, is the engine's own.
3. **The hold**: its names in a list that `SupportedVersionsTests.ListedEngines` leaves out, until 1-3b.
4. **Its form in `PinnedForms`**, which rule 5 states too.

What 1-3b does: the engine's `engine` line, at which `PinnedImagesTests` demands its floor in `build.yml` and its in-between images in `nightly.yml`; a fact in its project that the server reports the registry's version; its README in the theory's list and in rule 5's last bullet; and the `DarkEngines` line in `ListedEngines`.  Its row of `SupportedVersionsTests.Rows` comes at launch, when `DarkEngines` lets it go.

### Root `AGENTS.md`, rule 5

1,680 bytes in place of 3,498, which leaves the file at 12,755, 3,629 under 16,384 (measured at `4f58251a`).  Its longest rule has 52 words.

```markdown
5. **Pin every test database to its version.**  A PostgreSQL image the tests run names a major and a minor, `postgres:18.6` and never `postgres:18`.
   - A SQL Server image names its update, `<year>-CU<n>` with `-GDR<n>` when the build has one, then `-ubuntu-<version>`, and never `-latest`, a bare year or an on-demand hotfix.
   - **`tests/DatabaseTests/TestHarness/pinned-images.txt` is the one registry of the images**: each engine's default, floor and in-between images, each with the version its server reports, and the PostGIS package.  The harness and the scripts read it, and `PinnedImagesTests` of `tests/SqlSource.Repository.Tests` fails on a workflow, a readme or an example whose tag it does not hold.
   - Moving a default image records again, in the same PR, what was recorded on it: the describer's fixtures, written by `tools/record-fixtures.sh`, the sidecars of the end-to-end project, of the realistic cases and of the examples, written by `tools/describe-end-to-end.sh`, and the renaming's vocabulary.
   - Nothing is recorded on a floor image but its words in the renaming's vocabulary, and nothing on an in-between image: moving one changes its line of the registry and each place the test names, and runs the tests on it.
   - Moving PostGIS runs the PostGIS tests on each image CI and the nightly run on, and records again only the sidecars of `tests/DatabaseTests/Postgres/EndToEnd/NetTopologySuite/` and of `examples/PostgresExamples`, written by `tools/describe-end-to-end.sh`.
   - The image sections of `tests/DatabaseTests/Postgres/README.md` and `tests/DatabaseTests/SqlServer/README.md` list each place a tag is written and the steps of each move.
```

Each list it loses is in an engine's README already, which names the registry where it named a constant or root `AGENTS.md`:

- Where a default tag is repeated, what is made on it, SQL Server's builds, each floor tag with its six files, and each in-between tag with its files: "The image" of `tests/DatabaseTests/Postgres/README.md` and "The images" of `tests/DatabaseTests/SqlServer/README.md`.  The theory's list is the checked copy.
- The PostGIS version and its three places: "The PostGIS image" of `tests/DatabaseTests/Postgres/README.md`.

## Tests

- `PinnedImagesTests` and the shape of `SupportedVersionsTests`, above.
- `EngineImageTests`: `Default_OfEachEngine_IsItsDefaultImage`, with twins for `Floor` and `Between`, compares with `PinnedImages.Repository`; `Start_OfEachEngine_IsItsPolicy` replaces `RetriesCrashAtStart_OfEachEngine_IsSqlServersAlone`; `RecordedMajors` is held as `[14, 18]` and `[14, 17]`, and `MajorOf` on `18.6`, `14.0.3560.2` and a text with no digit.  Its other facts and their messages do not change.
- `SqlServerDatabasesTests` and both `FixtureVersionTests` read the registry's version in place of `ImageBuilds` and the tag.  `PostgresDatabasesTests` gains the fact that the server reports the registry's version, skipped on an image the registry lacks.
- **Behaviour-neutral**: no file under `src/` changes.  The golden files, the fixtures under `tests/SqlSource.Tool.Tests/Fixtures/`, every sidecar and `postgres-vocabulary.txt` are byte-identical, and each script names the image it named before.
- **Done when**: no script under `tools/` reads an image or the PostGIS package out of a `.cs` file; `AgentsFileTests`, `SupportedVersionsTests` and `PinnedImagesTests` pass; root `AGENTS.md` is at or under 13,384 bytes.

## Documents

- Root `AGENTS.md`, rule 5.
- `tests/DatabaseTests/README.md`, its first paragraph and "The harness", and the image sections of the two engines' READMEs, which gain the checklist's place for a new engine.
- `tests/README.md`, where a project references the harness for `DefaultImages`.
- `tools/README.md`, `tools/AGENTS.md`, and the line of `tools/pinned-images.sh` in `tools/test-scopes.txt`.
- The comments of the workflows and the harness that name `DefaultImages` or `ImageBuilds`.
- Nothing under `examples/` changes: the two files there that cite rule 5 stay true.

## Out of scope

- The lines and rows of MySQL and MariaDB, by the checklist: 1-3a and 1-3b.  `DarkEngines`: 1-1a.  Its use in the other documentation tests: 1-1c.  The line that reads it here: 1-3b.
- `EndToEndEngine` and `DescriberFixtures`, the harness's other pairs by engine: 1-3a.
- The workflows' layout: 0-6.  The scopes' grammar: 0-5.  The room of the other `AGENTS.md` files: 0-7b.

## Left to the plan

- The wording of the registry's head comment, and the names of the facts not given here.

## Risks and checks first

- **Root's size moves.**  Other units may change root `AGENTS.md` first.  Measure again: it must end at or under 13,384 bytes with no rule over 80 words.
- **0-5.**  This uses `postgres` and `sqlserver` and `TestScopes.Engines`, as 0-5's design gives them; the registry follows what merged.  Its fact `Of_RealPath_IsDecidedAsIntended` holds `DefaultImages.cs` as `all`, a row that becomes the registry's.
- **A static read.**  `EngineImage` now reads a file when its type loads, in `tests/SqlSource.Tests` and `tests/SqlSource.Tool.Tests` too.  Confirm that `RepositoryRoot.Path` allows it for every project that references the harness.
- **PostgreSQL's version text.**  Confirm on the floor and the default that `VersionSql` gives the tag.

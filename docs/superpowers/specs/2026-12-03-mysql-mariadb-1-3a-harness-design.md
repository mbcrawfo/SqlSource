# 1-3a - The harness of the family's database tests

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 1.  **Needs:** 0-1a, 0-7a.  **Closes:** nothing.

## Goal

The harness can start a MySQL or a MariaDB server from a pinned image and say whether the server is the one the image's tag names.  The registry holds the family's six images, `EngineImage` has a row for each engine, and the two Testcontainers modules are pinned.  No project uses any of it yet: 1-3b adds the two projects, their scopes and their CI legs.  The unit is cut here so that what rests on measurements (the pins, the modules, the server's settings) lands before the plumbing that needs it.

## Today

- **Harness** (`tests/DatabaseTests/TestHarness/`).  `PostgresContainer` and `SqlServerContainer` are public abstract classes with the same members, alike by copy and with no base.  Each starts through `EngineImage.<Engine>.StartAsync` and builds its databases with `TestDatabases.BuildAsync` and an `EndToEndEngine`, which is a folder and how a script splits into commands.
- **Images.**  `DefaultImages` holds three constants and `EngineImage` two instances.  0-7a will have replaced the constants with the registry, `pinned-images.txt`, whose lines are `image <engine> <role> <image> <version>`, read by `PinnedImages` of `tests/SqlSource.Repository`.  Its `EngineImage` row is `Engine`, `Product`, `Variable`, `VersionSql` and `Start`; `ReadVersionAsync` runs `VersionSql`, `MajorOf` takes a version's leading digits, `VersionOf(image)` is the registry's version of an image, and `RecordedMajors` is derived from the floor and the default.  Each container will keep the server's text as `Version` and set `Major` from it.
- **The tests that walk the registry**, as 0-7a designs them.  `PinnedImagesTests` asks for a tag form in `PinnedForms` for every engine of the registry.  Its facts about scopes and workflows walk the engines that `tools/test-scopes.txt` declares, so they pass over an engine that has lines and no scope.  `SupportedVersionsTests` takes its engines in one place, `ListedEngines`, from the registry, and fails for one with no row in the manual's table.
- **Packages.**  `TestHarness.csproj` references `Testcontainers.MsSql` and `Testcontainers.PostgreSql`, both 4.16.0, and no driver; `TestLayoutTests.TestHarness_References_BringNoDriverAndNothingOfTheTool` lists them.  Eleven `packages.lock.json` files hold them through the harness: its own, the seven projects of the folder, `tests/SqlSource.Tests`, `tests/SqlSource.Tool.Testing` and `tests/SqlSource.Tool.Tests`.
- **Unit tests** of the harness are in `tests/SqlSource.Tests/TestHarness/` and need no Docker.

## Design

### Packages

`Directory.Packages.props` gains `Testcontainers.MySql` and `Testcontainers.MariaDb` at the version of the findings (0-1a), and moves the two existing modules to it if the findings say they must.  A new test, `TestLayoutTests.TestcontainersModules_OfThePackagePins_ShareOneVersion`, holds the coupling, so the file gains no comment.  The harness references the two modules.  The eleven lock files are written again by a restore.  `MySqlConnector` is not pinned here: the harness brings no driver, and 1-3b pins it with its first reference.

### The registry rows

Six lines of `pinned-images.txt`.  The tags and the versions are the findings', which record `VERSION()` for each pin; the planner copies both and chooses none.

```text
image mysql default mysql:9.7.<patch>[.<hotfix>] 9.7.<patch>
image mysql floor mysql:8.4.<patch>[.<hotfix>] 8.4.<patch>
image mariadb default mariadb:12.3.<patch> 12.3.<patch>-MariaDB-<os>
image mariadb floor mariadb:10.11.<patch> 10.11.<patch>-MariaDB-<os>
image mariadb between mariadb:11.4.<patch> 11.4.<patch>-MariaDB-<os>
image mariadb between mariadb:11.8.<patch> 11.8.<patch>-MariaDB-<os>
```

The version is one word, exactly what the engine's `VersionSql` returns on that image, with no cut: `12.3.4-MariaDB-ubu2404` whole.  It is never the handshake's text, which starts `5.5.5-` before MariaDB 11.0.

### `EngineImage`

| Row | `Engine` | `Product` | `Variable` | `VersionSql` | `Start` |
|----|----|----|----|----|----|
| `MySql` | `mysql` | MySQL | `SQLSOURCE_TESTS_MYSQL_IMAGE` | `SELECT VERSION()` | `Once` |
| `MariaDb` | `mariadb` | MariaDB | `SQLSOURCE_TESTS_MARIADB_IMAGE` | `SELECT VERSION()` | `Once` |

Both join `All`.  `VersionSql` cuts nothing, and the server's text is compared with the registry's whole and ordinally, as the other engines' are.  `RecordedMajors` comes out as `[8, 9]` and `[10, 12]`, since `MajorOf` reads the leading digits of either text.  The family's parser is `MySqlFamilyVersion.Parse`, below; where 0-7a's row takes an engine's own parser, both rows give it that one.

### Containers

- **`MySqlFamilyContainer(DbProviderFactory factory, string image) : IAsyncLifetime`**, public and abstract, holds all the two engines share, which is all that `PostgresContainer` holds.  What differs is five abstract members, `internal` or `private protected`: `Engine` (an `EngineImage`), `Files` (an `EndToEndEngine`), `PinnedTag`, `ServesMariaDb`, and `Build(string image)`, which returns Testcontainers' `IDatabaseContainer`.  A base, where the existing containers copy, because these two share a driver and a protocol.  The existing containers are untouched.
- **`MySqlContainer`** and **`MariaDbContainer`**, public abstract subclasses, give the five, and reach Testcontainers' types of the same names by a `using` alias.
- **Version.**  `Version` is the text `Engine.ReadVersionAsync` gives, and `Major` its `MajorOf`, as 0-7a's containers have them.  The family adds `Minor`, `DatabasesOf(int major, int minor)` and `SkipBelow(int major, int minor, string reason)`, since MariaDB's lines differ within a major (11.4, 11.8).  `Minor` comes from the parser below.
- **`EndToEndEngine.MySql`** and **`.MariaDb`**: the project's `EndToEnd` folder, and a script run whole as one command.  No script runs before 1-4.
- **`Build`.**  MySQL: `MySqlBuilder(image)`, user `root`, and the command `--log-bin-trust-function-creators=1`.  MariaDB: `MariaDbBuilder(image)`, user `root`.  `root`, because a fixture creates databases and later tests create users.  The option, because MySQL's images run with the binary log on and `CREATE FUNCTION` fails without it (to be confirmed by this unit's measurements); as a server option and not `SET GLOBAL`, so that the scripts of 1-4 and 1-6 give `docker run` the same text.  Character set, collation, `sql_mode` and TLS stay the image's.
- **Readiness** is the module's own wait, a query over TCP from inside the container, which the image's first, network-less start cannot answer.
- **Connection strings.**  `ConnectionStringOf(database)` is `TestDatabases.ConnectionStringOf` over the container's string, with no key added, so a test meets the driver's defaults.  The server's source uses the module's default database, so each database of a fixture is made by `CREATE DATABASE`.

### The image check

`MySqlFamilyVersion`, an internal `readonly record struct (int Major, int Minor, int Patch, bool IsMariaDb)`, independent of the describer's reading in 1-4, since the harness cannot reference the tool:

- **`Parse(string serverText)`**: if the text starts with `5.5.5-` and a digit follows, drop those six characters.  Read `^(\d+)\.(\d+)\.(\d+)`; no match throws `FormatException`.  `IsMariaDb` is whether the rest contains `MariaDB`, ordinal; the rest, such as `-ubu2404`, is otherwise ignored.
- **`OfTag(string tag)`**: the first three numbers of `EngineImage.TagOf(image)`; a fourth is ignored.
- **`ProblemsOf(EngineImage engine, string image, string serverText, string pinnedTag, bool servesMariaDb)`** returns one line for each of: the tag does not match `pinnedTag`; `engine.VersionOf(image)` is null; `serverText` is not that version; `Parse(serverText)` differs from `OfTag` in a part; `IsMariaDb` is not `servesMariaDb`.
- **`PinnedTag`**: MySQL `^\d+\.\d+\.\d+(\.\d+)?$`, MariaDB `^\d+\.\d+\.\d+$`.

The container exposes `ImageProblems`, `ProblemsOf` over its own image and `Version`, for the one live test of 1-3b.  A function with a list, not assertions in a test, so that every refusal is tested here with no server.  No string of the server shows MySQL's hotfix part, so the registry line alone holds it.

### The tests that walk the registry

Until 1-3b, the registry has two engines with no scope, no workflow leg and no row in the manual.

- **`PinnedForms`** gains `mysql:<n>.<n>.<n>[.<n>]` and `mariadb:<n>.<n>.<n>`.
- **`PinnedImagesTests`** needs no hold, on one condition that this unit states and checks: every fact of it that asks for a scope, a floor in `build.yml` or an in-between image in `nightly.yml` walks the declared engines.  A fact that, as merged, walks the registry's engines for any of those is changed here to walk the declared ones.  Declaring the engines here instead would fail 0-5's fact that every declared engine has a project.
- **`SupportedVersionsTests.ListedEngines`** leaves out the names of a new private list, `AwaitingProjects`, of `mysql` and `mariadb`.  That covers exactly the three facts that go through it: `ServerTested_InTheTable_IsTheTestImagesOfEachEngine`, `LeastServerTested_OfEachDatabase_IsTheMinimumSupported` and the loop of `Reading_OfTheTableAndTheSources_FindsEveryCellAndImage`.  1-3b replaces the list with `DarkEngines`, which this unit cannot use, since it does not need 1-1a.

## Tests

- **New**, in `tests/SqlSource.Tests/TestHarness/`: `MySqlFamilyVersionTests`.  `Parse` on the `VERSION()` and handshake texts of the six pins and on a text with no version; `OfTag` on tags of three and four parts; `ProblemsOf`, one fact for each line it can return and one with none.  For each family line of the registry, `Parse` of its version equals `OfTag` of its tag, its tag matches the engine's `PinnedTag`, and `IsMariaDb` is its engine's.
- **New**: `TestLayoutTests.TestcontainersModules_OfThePackagePins_ShareOneVersion`.
- **Changed**: `EngineImageTests` gains the two rows in each fact, with `[8, 9]`, `[10, 12]`, `Once`, and `MajorOf` on a MariaDB text.  `TestLayoutTests`' list of the harness's packages gains the two modules.  `PinnedForms` and `SupportedVersionsTests.ListedEngines` as above.
- **Unchanged**: every file under `src/`, every golden file, fixture and sidecar, and every file of the existing projects but the lock files.
- **Done when.**  The tests above pass.  `./pre-commit-validation.sh --full` passes, which starts the four existing container projects on the moved Testcontainers.  The findings hold the measurements below.

## Documents

- The findings, `docs/superpowers/specs/2026-12-03-mysql-mariadb/verified-findings.md`: a section of what this unit measured.
- `tests/DatabaseTests/README.md`, "The harness": the family's containers and what they set.
- `tests/README.md`: the harness's row.
- Root `AGENTS.md` rule 5: one bullet, about 230 bytes, that a MySQL image names its patch and its hotfix part where one exists, and a MariaDB image its patch.
- The head comment of `pinned-images.txt`, and the comments of `TestHarness.csproj` and `TestDatabases` that say "both engines" or "two containers".
- The outline's units table: the row of 1-3a.

## Out of scope

- The two projects, `tests/DatabaseTests/MySqlFamily/`, the dark switch, the `engine` and scope lines, the workflows, `MySqlConnector`'s pin and the two READMEs: 1-3b.  Until it merges, the harness's new files fall to `all`.
- `DescriberFixtures` and the fixtures' folders: 1-4.  The scripts' arms: 1-4 and 1-6.

## Left to the plan

- The wording of each line of `ProblemsOf` and of the skips.
- Whether the measurements run from a scratch test or a scratch program; neither is committed.

## Risks and checks first

- **Read what 0-7a merged**: the registry's grammar, the row of `EngineImage`, and which engines each fact of `PinnedImagesTests` and `SupportedVersionsTests` walks.  If the registry's parser or a script refuses a version with a `-` in it, that is a fault of 0-7a to mend here: the field is one word, not a dotted number.
- **Measure first, on the six pinned images, through the harness's own containers**, and add to the findings:
  - each module takes `root` and an image, and brings no driver into the harness's lock file;
  - each image is ready under the module's wait, with its start-up time;
  - `CREATE FUNCTION` with no characteristic fails on MySQL without the option, passes with it, and passes on MariaDB with none;
  - a `MySqlConnector` connection with the driver's defaults opens on each; if MySQL needs `AllowPublicKeyRetrieval`, the container's string gains it and the README says why;
  - `VERSION()` is the registry's text on each.
- **The pull request's title.**  This unit may merge before 1-1a, which creates the `unreleased-engines` label and `.github/release.yml`.  If it does, its title names neither engine, so that generated release notes do not; the label can be added later, since labels are read when the notes are made.  If 1-1a has merged, it carries the label.
- **Nothing in CI starts these containers until 1-3b.**  The measurements are the only live run, so the pull request gives their output.
- **A moved Testcontainers** may change how SQL Server's containers start (`SqlServerStart`, TD-0072); CI's run of the existing projects on both images is the check.

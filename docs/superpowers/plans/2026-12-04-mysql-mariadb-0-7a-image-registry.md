# 0-7a One registry of pinned images Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every pinned image is one line of `tests/DatabaseTests/TestHarness/pinned-images.txt`, read by the harness, the scripts and the tests; `EngineImage` holds what differs by engine as a row; root `AGENTS.md` rule 5 names the registry in place of its lists.

**Architecture:** A line-based file like `tools/test-scopes.txt`, parsed in C# by `PinnedImages` of `tests/SqlSource.Repository` and in bash by `tools/pinned-images.sh`.  `DefaultImages` and `SqlServerContainer.ImageBuilds` are deleted; `EngineImage` takes `Engine`, `Product`, `Variable`, `VersionSql` and `Start` and asks the registry for the rest.  `PinnedImagesTests` ties the workflows and a fixed list of documents to the registry; `SupportedVersionsTests` reads the registry through `ListedEngines`.

**Tech Stack:** C# (net10.0, xunit v3, Shouldly), bash, awk.

**Spec:** `docs/superpowers/specs/2026-12-03-mysql-mariadb-0-7a-image-registry-design.md`

## Where the code differs from the spec

- Root `AGENTS.md` is 14,808 bytes, not 14,573: 1-1a added "Pull requests" rule 3.  Rule 5 is 3,499 bytes; the new rule 5 of about 1,680 leaves the file near 12,990, under the 13,384 the spec asks.
- 0-6 merged: the workflows' literal image lines are `floor-image:` rows of `test-database` in `build.yml` and `<ENGINE>_<n>_IMAGE:` lines of the engine jobs' `env` in `nightly.yml`.
- PostgreSQL's `VersionSql` measured on `postgres:14.24` and `postgres:18.6`: `14.24` and `18.6`, the tags.

## Global Constraints

- Registry lines, exactly the spec's ten (`image <engine> <role> <image> <version>`, `postgis <package>`), engines `postgres` and `sqlserver`, roles `default`, `floor`, `between`.
- No file under `src/` changes.  Golden files, `tests/SqlSource.Tool.Tests/Fixtures/`, every sidecar and `postgres-vocabulary.txt` stay byte-identical; each script names the image it named before.
- No script under `tools/` reads an image or the PostGIS package out of a `.cs` file.
- Root `AGENTS.md` ends at or under 13,384 bytes, no rule over 80 words.
- Nothing under `site/`, `examples/` or the packed readmes changes.
- Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`; `./format.sh` before validating; `./pre-commit-validation.sh` before each commit.

## Review Focus

- A registry checked out with CRLF: `Parse` trims each line, and `pinned-images.sh` strips `\r` in awk (Task 1, Task 3 tests).
- A version holding `-` (`12.3.4-MariaDB-ubu2404`): read whole by `Parse` and by `pinned_images` (Task 1 test).
- An engine asked of the registry that it lacks: `EngineImage.Default` and `pinned_images <engine> default` fail naming the engine and the file (Task 2, Task 3).
- A workflow literal image of no pinned form, or of the wrong role: `PinnedImagesTests` fails naming it (Task 4).
- An image the registry lacks run through the variable: `VersionOf` is null, the version facts skip or fail with the image named (Task 2).

---

### Task 1: The registry and `PinnedImages`

**Files:**
- Create: `tests/DatabaseTests/TestHarness/pinned-images.txt`
- Create: `tests/SqlSource.Repository/PinnedImages.cs`
- Create: `tests/SqlSource.Repository.Tests/Validation/PinnedForms.cs`
- Create: `tests/SqlSource.Repository.Tests/Validation/PinnedImagesTests.cs` (its `Parse` facts here; Task 4 adds the rest)
- Modify: `.gitattributes` (`tests/DatabaseTests/TestHarness/pinned-images.txt text eol=lf`)

**Interfaces — Produces:**
- `public enum PinnedImageRole { Default, Floor, Between }`
- `public sealed record PinnedImage(string Engine, PinnedImageRole Role, string Image, string Version)`
- `public sealed class PinnedImages`: `static PinnedImages Repository` (lazy, read through `RepositoryRoot.Path("tests", "DatabaseTests", "TestHarness", "pinned-images.txt")`), `static PinnedImages Parse(string text)`, `IReadOnlyList<string> Engines` (order of first line), `IReadOnlyList<PinnedImage> All`, `IReadOnlyList<PinnedImage> Of(string engine)` (empty for an engine it lacks), `string PostgisPackage`.  Refusals throw `FormatException` starting `Pinned images line <n>: ` (or `Pinned images: ` for a whole-file refusal).
- `internal static class PinnedForms` (repository tests): `IReadOnlyDictionary<string, Regex> ByEngine` — `postgres` → `postgres:<n>.<n>`, `sqlserver` → `mcr.microsoft.com/mssql/server:<year>-CU<n>[-GDR<n>]-ubuntu-<n>.<n>`, each unanchored with look-arounds so it finds a tag in prose; `bool IsPinned(string engine, string image)` (whole match); `IEnumerable<string> Find(string text)` (every tag of any form).

- [ ] **Step 1: Write failing `Parse` facts** in `PinnedImagesTests`: the spec's grammar parsed (engines `[postgres, sqlserver]`, `Of("sqlserver")` holds the floor `…2017-CU31-GDR19-ubuntu-18.04` with version `14.0.3560.2`, `PostgisPackage` `3.6.4+dfsg-2.pgdg13+1`); `#` and blank lines skipped; CRLF text parsed alike; `image mariadb default mariadb:12.3.4 12.3.4-MariaDB-ubu2404` read whole; each refusal throws naming its line — unknown first word, an image line of four words (empty version) and of six (a version of two words), an unknown role, a repeated image, an engine with no floor, two defaults, no `postgis` line, two.  `Repository_EveryEngine_HasAForm`: each of `PinnedImages.Repository.Engines` is a key of `PinnedForms.ByEngine`.  `PinnedForms` made-up text facts: `IsPinned` true for the spec's tags, false for `postgres:18`, `…:2022-latest`; `Find` finds `postgres:14.24` at the end of a sentence and not inside `sqlsource-postgis:18.6-…`.
- [ ] **Step 2:** `dotnet test --project tests/SqlSource.Repository.Tests -- --filter-class "*PinnedImagesTests"` fails to compile.
- [ ] **Step 3:** Write the registry (head comment gives the grammar, then the spec's ten lines), `PinnedImages`, `PinnedForms`, the `.gitattributes` line.
- [ ] **Step 4:** The filter passes.
- [ ] **Step 5:** Commit `test: add the registry of pinned images and its reader`.

### Task 2: `EngineImage` reads the registry; `DefaultImages` and `ImageBuilds` go

**Files:**
- Modify: `tests/DatabaseTests/TestHarness/EngineImage.cs`, `PostgresContainer.cs`, `SqlServerContainer.cs`, `PostgisContainer.cs`
- Delete: `tests/DatabaseTests/TestHarness/DefaultImages.cs`
- Modify readers: `tests/SqlSource.Tests/TestHarness/EngineImageTests.cs`, `SqlServerStartTests.cs`, `PostgisContainerTests.cs`; `tests/DatabaseTests/Postgres/PostgresDatabasesTests.cs`, `PostgisImageScriptTests.cs` (`Default` only; Task 3 changes its copy), `Describer/FixtureVersionTests.cs`, `Renaming/VocabularyTests.cs`; `tests/DatabaseTests/SqlServer/SqlServerDatabasesTests.cs`, `Describer/FixtureVersionTests.cs`, `Describer/SessionTests.cs`; `tests/SqlSource.Repository.Tests/Validation/TestScopesFileTests.cs` (row `DefaultImages.cs` → `tests/DatabaseTests/TestHarness/pinned-images.txt`, `all`); the harness's comments naming `DefaultImages` (`*/AppContainer.cs`, `*App.cs`, `*Databases.cs`).

**Interfaces — Consumes:** Task 1's `PinnedImages`, `PinnedImageRole`.  **Produces:**
- `internal enum ContainerStartPolicy { Once, AgainAfterSqlServerCrash }`
- `EngineImage(string engine, string product, string variable, string versionSql, ContainerStartPolicy start)`, private; rows `Postgres` (`postgres`, `PostgreSQL`, `SQLSOURCE_TESTS_POSTGRES_IMAGE`, `SELECT split_part(current_setting('server_version'), ' ', 1)`, `Once`) and `SqlServer` (`sqlserver`, `SQL Server`, `SQLSOURCE_TESTS_SQLSERVER_IMAGE`, `SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128))`, `AgainAfterSqlServerCrash`); `static IReadOnlyList<EngineImage> All`.
- Members `Engine`, `Product`, `Variable`, `VersionSql`, `Start`; `string Default`, `string Floor`, `IReadOnlyList<string> Between` from the registry (an engine with no line throws `InvalidOperationException` naming the engine and the file); `IReadOnlyList<int> RecordedMajors` = `[MajorOf(floor version), MajorOf(default version)]`; `string? VersionOf(string image)`; `Task<string> ReadVersionAsync(DbDataSource server, CancellationToken token)` through `TestDatabases.ScalarAsync`; `static int MajorOf(string version)` (leading digits; `FormatException` naming the text when there are none).  `Image`, `TagOf`, `SkipBelow`, `SkipUnlessRecordedMajor`, `StartOnceAsync` unchanged.  `StartAsync` switches on `Start` and throws `InvalidOperationException` for another member.
- `PostgresContainer` and `SqlServerContainer` gain `public string Version { get; private set; }`, set from `ReadVersionAsync` on the server's own database, and `Major = EngineImage.MajorOf(Version)`.
- `PostgisContainer.Package` becomes `public static string Package => PinnedImages.Repository.PostgisPackage;`.

- [ ] **Step 1: Change `EngineImageTests` first**: `Default_OfEachEngine_IsItsDefaultImage`, `Floor_OfEachEngine_IsItsFloorImage`, `Between_OfEachEngine_IsItsInBetweenImages` compare with `PinnedImages.Repository.Of(engine.Engine)` by role; `Start_OfEachEngine_IsItsPolicy` (Postgres `Once`, SqlServer `AgainAfterSqlServerCrash`) replaces `RetriesCrashAtStart_…`; `RecordedMajors_OfEachEngine_IsItsFloorAndDefault` (`[14, 18]`, `[14, 17]`); `MajorOf` theory `18.6`→18, `14.0.3560.2`→14, `12.3.4-MariaDB-ubu2404`→12, and a `FormatException` for `beta`; `VersionOf_PinnedImage_IsTheRegistrysVersion` and `VersionOf_OtherImage_IsNull`.  `EngineImageNamed` looks up `All` by `Engine`.
- [ ] **Step 2:** `dotnet test --project tests/SqlSource.Tests -- --filter-class "SqlSource.Tests.TestHarness.EngineImageTests"` fails to compile.
- [ ] **Step 3:** Implement `EngineImage`, the containers' `Version`, `Package`; delete `DefaultImages.cs`; move every reader: `DefaultImages.X` → `EngineImage.<Engine>.Default`/`.Floor`; `ImageBuilds[image]` → `EngineImage.SqlServer.VersionOf(image)`; `VocabularyTests.SkipUnlessListed` becomes `image == Floor || image == Default`, its header keeps its words; `SqlServerStartTests.ImageName` a `static readonly`.  `SqlServerDatabasesTests`: `Image_OfTheRun_IsPinnedInTheRegistry` (`VersionOf` not null), `Server_OfTheImage_IsTheRegistrysVersion` (its own query against `VersionOf`), the major from `MajorOf(VersionOf(image))`, the pinned-tag fact over `[Default, Floor, .. Between]`.  `PostgresDatabasesTests` gains `Version_OfTheServer_IsTheRegistrysVersionOfTheImage`, skipped with the image named when `VersionOf` is null.
- [ ] **Step 4:** `dotnet build SqlSource.slnx` succeeds; `EngineImageTests`, `SqlServerStartTests`, `PostgisContainerTests` and `TestScopesFileTests` pass; the two describer projects' `*DatabasesTests`, `FixtureVersionTests` and `SessionTests` pass on Docker.
- [ ] **Step 5:** Commit `refactor: read the test images from the registry in the harness`.

### Task 3: The scripts read the registry

**Files:**
- Create: `tools/pinned-images.sh` (`# shellcheck shell=bash`, sourced from the repository root)
- Modify: `tools/pull-test-images.sh`, `tools/record-fixtures.sh`, `tools/describe-end-to-end.sh`, `tools/build-postgis-image.sh`, `tools/test-scopes.txt` (`postgres tools/pinned-images.sh`, beside `tools/platform.sh`), `tests/DatabaseTests/Postgres/PostgisImageScriptTests.cs`, `tests/SqlSource.Repository.Tests/Validation/TestScopesFileTests.cs` (row `tools/pinned-images.sh`, `postgres`).

**Interfaces — Produces:** `pinned_images <engine> <role>` prints the images of that role, one a line, and returns 1 with `<file> has no <role> image of <engine>.` on stderr when a `default` or `floor` is missing; `postgis_package` prints the package or fails likewise.  Both read with `awk`, stripping a `\r`.

- [ ] **Step 1:** Change the CRLF fact of `PostgisImageScriptTests` to copy `tests/DatabaseTests/TestHarness/pinned-images.txt` and `tools/pinned-images.sh` in place of the two `.cs` files, and add `Name_RegistryWithCrlf_IsTheHarnesss`, which writes the registry with CRLF into the copy.
- [ ] **Step 2:** The class fails (the script still reads `DefaultImages.cs`).
- [ ] **Step 3:** Write `pinned-images.sh`; each script sources it after its `cd` to the root and calls `pinned_images <engine> default`; `record-fixtures.sh`'s `engine_row` sets `image_engine` (`postgres`, `sqlserver`) in place of `image_constant`; `build-postgis-image.sh` calls `postgis_package`.  Check each script prints the image it printed before: `tools/pull-test-images.sh` names both defaults; `tools/build-postgis-image.sh --name` prints the harness's name.
- [ ] **Step 4:** `PostgisImageScriptTests` pass; `tools/shellcheck.sh` and `tools/shfmt.sh` pass; `grep -n '\.cs' tools/*.sh` shows no image read from a `.cs` file.
- [ ] **Step 5:** Commit `refactor: read the test images from the registry in the scripts`.

### Task 4: `PinnedImagesTests` walks the declared engines and the documents

**Files:** Modify `tests/SqlSource.Repository.Tests/Validation/PinnedImagesTests.cs`.

**Interfaces — Consumes:** `TestScopes.Repository.Engines`, `PinnedImages.Repository`, `PinnedForms`.

- [ ] **Step 1: Write the facts**:
  - `DeclaredEngine_OfTheScopes_HasItsImages`: each declared engine has lines.
  - Workflow reading: a line `<key ending in image, any case>: <literal tag>`, never `${{`; theory of made-up lines moved from `SupportedVersionsTests` (`floor-image: postgres:14.24`, `POSTGRES_15_IMAGE: postgres:15.19`, a commented line, `POSTGRES_IMAGE_ID:`, `${{ env.X }}`).
  - `BuildWorkflow_OfEachDeclaredEngine_NamesExactlyItsFloor` and `NightlyWorkflow_OfEachDeclaredEngine_NamesExactlyItsInBetweenImages`: the workflow images of the engine's form equal `{floor}` / the set of `between`.
  - `WorkflowImage_EachOne_IsOfTheRegistry`: every literal workflow image is of some engine's form and is a registry image of the workflow's role (build: floor, nightly: between).
  - Theory `Document_EveryPinnedTag_IsOfTheRegistry` over `CONTRIBUTING.md`, `tests/DatabaseTests/README.md`, `tests/DatabaseTests/Postgres/README.md`, `tests/DatabaseTests/SqlServer/README.md`, `docs/architecture/bundles.md`, `examples/SqlServerExamples/docker-compose.yml`, `examples/PostgresExamples/Postgis/Dockerfile`: `PinnedForms.Find` gives at least one tag, each in the registry.
  - `ExampleCompose_EachImage_IsSqlServersDefault`: both `image:` lines; `HarnessDockerfile_ArgPg_IsTheDefaultsTag`: `ARG PG=` is `TagOf(postgres default)`.
- [ ] **Step 2:** Run the class; the facts pass on today's files (they hold the registry's tags).  Break one tag in a scratch copy of a document or workflow line in a made-up-input fact to see each fails with the tag named.
- [ ] **Step 3:** Commit `test: tie the workflows and the documents to the registry`.

### Task 5: `SupportedVersionsTests` reads the registry

**Files:** Modify `tests/SqlSource.Repository.Tests/Documentation/SupportedVersionsTests.cs`.

- [ ] **Step 1:** `private static IEnumerable<string> ListedEngines => PinnedImages.Repository.Engines;` the one source of engines.  `Rows`: `postgres` → (`PostgreSQL`, major of the version's leading digits), `sqlserver` → (`SQL Server`, year of the tag); a listed engine with no row fails naming it.  `ServerTested_InTheTable_IsTheTestImagesOfEachEngine` replaces the two engine-named tested facts (table numbers against every registry image of the engine, distinct, ordered).  `LeastServerTested_OfEachDatabase_IsTheMinimumSupported` and the loop of `Reading_OfTheTableAndTheSources_FindsEveryCellAndImage` go through `ListedEngines`.  `SqlServerServerSupported_InTheTable_IsTheYearOfTheDescribersMinimumMajor` reads the registry's SQL Server lines in place of `ImageBuilds`.  Delete `SqlServerImageBuilds_OfTheContainer_AreTheTestImages`, the `DefaultImages.cs` and `SqlServerContainer.cs` patterns and readers, and the workflow pattern facts (moved to Task 4).  Driver and describer-minimum facts, `ServerMinimums`, the restatements and the table reader stay.
- [ ] **Step 2:** `SupportedVersionsTests` pass.
- [ ] **Step 3:** Commit `test: read the supported versions' images from the registry`.

### Task 6: Documents

**Files:** root `AGENTS.md` (rule 5 as the spec writes it), `tests/DatabaseTests/README.md` (first paragraph, "The harness", and a subsection "The images" with the checklist for a new engine: registry lines, `EngineImage` row, the `ListedEngines` hold, its form in `PinnedForms`; then 1-3b's part), `tests/DatabaseTests/Postgres/README.md` ("The image", "The PostGIS image"), `tests/DatabaseTests/SqlServer/README.md` ("The images"), `tests/DatabaseTests/Postgres/AGENTS.md`, `tests/DatabaseTests/SqlServer/AGENTS.md`, `tests/README.md` (lines naming `DefaultImages`), `tools/README.md`, `tools/AGENTS.md`, the comments of `.github/workflows/build.yml` and `nightly.yml` that name `ImageBuilds` or the default's reading, `.claude/agents-md-cleanup.md` (its keep of rule 5's lists becomes the registry's), the epic outline's units table (0-7a `done`).

- [ ] **Step 1:** Edit each; each engine README keeps the list of places a tag is written and the steps of each move, naming the registry where it named a constant or root `AGENTS.md`.
- [ ] **Step 2:** `wc -c AGENTS.md` ≤ 13,384; `AgentsFileTests`, `PinnedImagesTests`, `SupportedVersionsTests`, the link tests of `tests/SqlSource.Repository.Tests/Documentation/` pass.
- [ ] **Step 3:** `./format.sh`, then `./pre-commit-validation.sh --full`; commit `docs: name the registry of pinned images in rule 5 and the readmes`.
- [ ] **Step 4:** Write `0-7a-notes.md` in the shared notes folder: the API names 1-3a and 1-3b use.
